using System.Buffers;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Barc.Core.Domain;

namespace Barc.Core.Budget;

/// <summary>
/// The ledger engine: every accounting rule lives here, on top of an <see cref="ILedgerStorage"/> that only provides
/// serialized sessions, appends and queries. Each operation runs in one session (one database transaction), so a
/// check and the append it justifies can never be separated by another writer.
/// </summary>
/// <remarks>
/// <para>Rules (see docs/architecture/budget.md):</para>
/// <list type="bullet">
/// <item>Spent(scope) = committed actual costs + open reservations (including expired ones) + operator adjustments.</item>
/// <item>A reservation succeeds only if every scope has room for it, shares its currency and is not overrun-blocked.</item>
/// <item>An uninitialized ledger (new or lost state) denies every reservation.</item>
/// <item>Expired leases are recorded as <see cref="LedgerEntryKind.Expired"/> by the next successful operation that touches
/// the reservation's scopes, and keep counting as spent until committed or released by an operator.</item>
/// <item>Operation results are stored under their idempotency key; replays return them without appending anything.</item>
/// </list>
/// <para>Correctness does not depend on a monotonic clock: time only decides when a lease counts as expired, and an
/// expired lease still counts as spent.</para>
/// </remarks>
public sealed class BudgetLedger(ILedgerStorage storage, TimeProvider timeProvider) : IBudgetLedger
{
    /// <inheritdoc />
    public Task InitializeAsync(string idempotencyKey, Actor actor, string reason, CancellationToken cancellationToken = default)
    {
        RequireOperator(actor, reason);
        return RunAsync(idempotencyKey, Hash("initialize", w => w.WriteString("actor", actor.ToString())), async (session, now) =>
        {
            if (!await session.IsInitializedAsync(cancellationToken).ConfigureAwait(false))
            {
                await session.AppendAsync(new LedgerEntry { Kind = LedgerEntryKind.Initialized, Scopes = [], At = now, IdempotencyKey = idempotencyKey, Actor = actor, Reason = reason }, cancellationToken).ConfigureAwait(false);
            }

            return Done;
        }, _ => 0, cancellationToken);
    }

    /// <inheritdoc />
    public Task<ReservationOutcome> TryReserveAsync(ReservationRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateRequest(request);
        var hash = Hash("reserve", w =>
        {
            WriteMoney(w, "amount", request.Amount);
            w.WriteNumber("lease_ticks", request.Lease.Ticks);
            w.WriteString("run", request.RunId);
            w.WriteString("task", request.TaskId);
            w.WriteStartArray("scopes");
            foreach (var limit in request.Scopes)
            {
                w.WriteStringValue(limit.Scope.Key);
                w.WriteStringValue(limit.Limit.Amount.ToString(CultureInfo.InvariantCulture));
                w.WriteStringValue(limit.Limit.Currency);
            }

            w.WriteEndArray();
        });

        return RunAsync(idempotencyKey: request.IdempotencyKey, hash, async (session, now) =>
        {
            if (!await session.IsInitializedAsync(cancellationToken).ConfigureAwait(false))
            {
                return EncodeOutcome(new ReservationDenied(DenialReason.LedgerNotInitialized, null, null));
            }

            var currency = request.Amount.Currency;
            if (request.Scopes.FirstOrDefault(l => l.Limit.Currency != currency) is { } mismatchedLimit)
            {
                return EncodeOutcome(new ReservationDenied(DenialReason.CurrencyMismatch, mismatchedLimit.Scope, null));
            }

            var entries = await session.GetScopeEntriesAsync([.. request.Scopes.Select(s => s.Scope)], cancellationToken).ConfigureAwait(false);
            foreach (var limit in request.Scopes)
            {
                var balance = Project(limit.Scope, entries);
                if (balance.Currency is { } scopeCurrency && scopeCurrency != currency)
                {
                    return EncodeOutcome(new ReservationDenied(DenialReason.CurrencyMismatch, limit.Scope, null));
                }

                if (balance.OverrunBlocked)
                {
                    return EncodeOutcome(new ReservationDenied(DenialReason.ScopeOverrun, limit.Scope, null));
                }

                var remaining = limit.Limit.Amount - balance.Spent;
                if (request.Amount.Amount > remaining)
                {
                    return EncodeOutcome(new ReservationDenied(DenialReason.InsufficientBudget, limit.Scope, new Money(Math.Max(0m, remaining), currency)));
                }
            }

            await AppendExpiriesAsync(session, entries, now, request.IdempotencyKey, cancellationToken).ConfigureAwait(false);
            var reservation = new Reservation(
                new ReservationId(Guid.CreateVersion7(now)),
                request.Amount,
                [.. request.Scopes.Select(s => s.Scope)],
                now + request.Lease);
            await session.AppendAsync(new LedgerEntry
            {
                Kind = LedgerEntryKind.Reserved,
                ReservationId = reservation.Id,
                Scopes = reservation.Scopes,
                Amount = reservation.Amount,
                CostKind = CostKind.Estimated,
                ExpiresAt = reservation.ExpiresAt,
                RunId = request.RunId,
                TaskId = request.TaskId,
                At = now,
                IdempotencyKey = request.IdempotencyKey,
            }, cancellationToken).ConfigureAwait(false);
            return EncodeOutcome(reservation);
        }, DecodeOutcome, cancellationToken);
    }

    /// <inheritdoc />
    public Task<CommitResult> CommitAsync(string idempotencyKey, ReservationId reservationId, CostRecord actual, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(actual);
        if (actual.Kind == CostKind.Estimated)
        {
            throw new ArgumentException("Commits record actual cost: use a reported or billed cost record, never an estimate.", nameof(actual));
        }

        var hash = Hash("commit", w =>
        {
            w.WriteString("reservation", reservationId.Value.ToString("D"));
            WriteMoney(w, "actual", actual.Amount);
            w.WriteString("kind", actual.Kind.ToString());
        });
        return RunAsync(idempotencyKey, hash, async (session, now) =>
        {
            var (reserved, open, _) = await OpenReservationAsync(session, reservationId, now, cancellationToken).ConfigureAwait(false);
            if (actual.Amount.Currency != reserved.Amount!.Value.Currency)
            {
                throw new ArgumentException($"Actual cost is in {actual.Amount.Currency} but the reservation is in {reserved.Amount.Value.Currency}; currencies are never converted.", nameof(actual));
            }

            _ = open;
            var overrun = actual.Amount.Amount > reserved.Amount.Value.Amount;
            await AppendExpiriesAsync(session, await session.GetScopeEntriesAsync(reserved.Scopes.ToArray(), cancellationToken).ConfigureAwait(false), now, idempotencyKey, cancellationToken).ConfigureAwait(false);
            await session.AppendAsync(new LedgerEntry
            {
                Kind = LedgerEntryKind.Committed,
                ReservationId = reservationId,
                Scopes = reserved.Scopes,
                Amount = actual.Amount,
                CostKind = actual.Kind,
                Overrun = overrun,
                RunId = reserved.RunId,
                TaskId = reserved.TaskId,
                At = now,
                IdempotencyKey = idempotencyKey,
            }, cancellationToken).ConfigureAwait(false);
            return Json(w =>
            {
                w.WriteString("reservation", reservationId.Value.ToString("D"));
                WriteMoney(w, "reserved", reserved.Amount.Value);
                WriteMoney(w, "committed", actual.Amount);
                w.WriteBoolean("overrun", overrun);
            });
        }, outcome => Parse(outcome, e => new CommitResult(
            new ReservationId(Guid.Parse(e.GetProperty("reservation").GetString()!)),
            ReadMoney(e, "reserved"),
            ReadMoney(e, "committed"),
            e.GetProperty("overrun").GetBoolean())), cancellationToken);
    }

    /// <inheritdoc />
    public Task ReleaseAsync(string idempotencyKey, ReservationId reservationId, CancellationToken cancellationToken = default) =>
        RunAsync(idempotencyKey, Hash("release", w => w.WriteString("reservation", reservationId.Value.ToString("D"))), async (session, now) =>
        {
            var (reserved, _, expired) = await OpenReservationAsync(session, reservationId, now, cancellationToken).ConfigureAwait(false);
            if (expired)
            {
                throw new InvalidOperationException($"{reservationId} has expired and keeps counting as spent; an operator must release it with ReleaseExpiredAsync after confirming no cost was incurred.");
            }

            await session.AppendAsync(Closing(LedgerEntryKind.Released, reserved, now, idempotencyKey), cancellationToken).ConfigureAwait(false);
            return Done;
        }, _ => 0, cancellationToken);

    /// <inheritdoc />
    public Task ReleaseExpiredAsync(string idempotencyKey, ReservationId reservationId, Actor actor, string reason, CancellationToken cancellationToken = default)
    {
        RequireOperator(actor, reason);
        return RunAsync(idempotencyKey, Hash("release-expired", w => w.WriteString("reservation", reservationId.Value.ToString("D"))), async (session, now) =>
        {
            var (reserved, _, expired) = await OpenReservationAsync(session, reservationId, now, cancellationToken).ConfigureAwait(false);
            if (!expired)
            {
                throw new InvalidOperationException($"{reservationId} has not expired; release it normally.");
            }

            await AppendExpiriesAsync(session, await session.GetScopeEntriesAsync(reserved.Scopes.ToArray(), cancellationToken).ConfigureAwait(false), now, idempotencyKey, cancellationToken).ConfigureAwait(false);
            await session.AppendAsync(Closing(LedgerEntryKind.Released, reserved, now, idempotencyKey) with { Actor = actor, Reason = reason }, cancellationToken).ConfigureAwait(false);
            return Done;
        }, _ => 0, cancellationToken);
    }

    /// <inheritdoc />
    public Task AcknowledgeOverrunAsync(string idempotencyKey, BudgetScope scope, Actor actor, string reason, CancellationToken cancellationToken = default)
    {
        RequireOperator(actor, reason);
        return RunAsync(idempotencyKey, Hash("acknowledge-overrun", w => w.WriteString("scope", scope.Key)), async (session, now) =>
        {
            if (!Project(scope, await session.GetScopeEntriesAsync([scope], cancellationToken).ConfigureAwait(false)).OverrunBlocked)
            {
                throw new InvalidOperationException($"Scope '{scope}' has no unacknowledged overrun.");
            }

            await session.AppendAsync(new LedgerEntry { Kind = LedgerEntryKind.OverrunAcknowledged, Scopes = [scope], At = now, IdempotencyKey = idempotencyKey, Actor = actor, Reason = reason }, cancellationToken).ConfigureAwait(false);
            return Done;
        }, _ => 0, cancellationToken);
    }

    /// <inheritdoc />
    public Task AdjustAsync(string idempotencyKey, IReadOnlyList<BudgetScope> scopes, Money delta, Actor actor, string reason, CancellationToken cancellationToken = default)
    {
        RequireOperator(actor, reason);
        ArgumentNullException.ThrowIfNull(scopes);
        if (scopes.Count == 0 || scopes.Distinct().Count() != scopes.Count || scopes.Any(s => s.Key is null))
        {
            throw new ArgumentException("Adjustments need one or more distinct scopes.", nameof(scopes));
        }

        if (delta.Currency is null)
        {
            throw new ArgumentException("An amount with a currency is required.", nameof(delta));
        }

        return RunAsync(idempotencyKey, Hash("adjust", w =>
        {
            WriteMoney(w, "delta", delta);
            w.WriteStartArray("scopes");
            foreach (var scope in scopes)
            {
                w.WriteStringValue(scope.Key);
            }

            w.WriteEndArray();
        }), async (session, now) =>
        {
            var entries = await session.GetScopeEntriesAsync(scopes.ToArray(), cancellationToken).ConfigureAwait(false);
            foreach (var scope in scopes)
            {
                if (Project(scope, entries).Currency is { } currency && currency != delta.Currency)
                {
                    throw new ArgumentException($"Scope '{scope}' is kept in {currency}; currencies are never converted.", nameof(delta));
                }
            }

            await AppendExpiriesAsync(session, entries, now, idempotencyKey, cancellationToken).ConfigureAwait(false);
            await session.AppendAsync(new LedgerEntry { Kind = LedgerEntryKind.Adjusted, Scopes = [.. scopes], Amount = delta, At = now, IdempotencyKey = idempotencyKey, Actor = actor, Reason = reason }, cancellationToken).ConfigureAwait(false);
            return Done;
        }, _ => 0, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<ScopeBalance> GetBalanceAsync(BudgetScope scope, CancellationToken cancellationToken = default)
    {
        await using var session = await storage.BeginAsync(cancellationToken).ConfigureAwait(false);
        return Project(scope, await session.GetScopeEntriesAsync([scope], cancellationToken).ConfigureAwait(false));
    }

    /// <summary>Computes a scope's balance from the entries that affect it. Pure; shared by every storage.</summary>
    /// <param name="scope">The scope.</param>
    /// <param name="entries">Entries ordered by sequence (entries of other scopes are ignored).</param>
    public static ScopeBalance Project(BudgetScope scope, IEnumerable<LedgerEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        decimal committed = 0, adjusted = 0;
        string? currency = null;
        var open = new Dictionary<ReservationId, decimal>();
        long lastOverrun = 0, lastAcknowledged = 0;
        foreach (var entry in entries.Where(e => e.Scopes.Contains(scope)).OrderBy(e => e.Sequence))
        {
            currency ??= entry.Amount?.Currency;
            switch (entry.Kind)
            {
                case LedgerEntryKind.Reserved:
                    open[entry.ReservationId!.Value] = entry.Amount!.Value.Amount;
                    break;
                case LedgerEntryKind.Committed:
                    open.Remove(entry.ReservationId!.Value);
                    committed += entry.Amount!.Value.Amount;
                    if (entry.Overrun)
                    {
                        lastOverrun = entry.Sequence;
                    }

                    break;
                case LedgerEntryKind.Released:
                    open.Remove(entry.ReservationId!.Value);
                    break;
                case LedgerEntryKind.Adjusted:
                    adjusted += entry.Amount!.Value.Amount;
                    break;
                case LedgerEntryKind.OverrunAcknowledged:
                    lastAcknowledged = entry.Sequence;
                    break;
            }
        }

        return new ScopeBalance(scope, currency, committed, open.Values.Sum(), adjusted, lastOverrun > lastAcknowledged);
    }

    // ---- operation plumbing ------------------------------------------------------------------------------------

    private const string Done = "{}";

    private async Task<T> RunAsync<T>(string idempotencyKey, string requestHash, Func<ILedgerSession, DateTimeOffset, Task<string>> operation, Func<string, T> decode, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > 256)
        {
            throw new ArgumentException("An idempotency key of 1-256 characters is required.", nameof(idempotencyKey));
        }

        await using var session = await storage.BeginAsync(cancellationToken).ConfigureAwait(false);
        if (await session.GetOperationAsync(idempotencyKey, cancellationToken).ConfigureAwait(false) is { } previous)
        {
            return previous.RequestHash == requestHash
                ? decode(previous.Outcome)
                : throw new IdempotencyKeyReusedException($"Idempotency key '{idempotencyKey}' was already used for a different request.");
        }

        var outcome = await operation(session, timeProvider.GetUtcNow()).ConfigureAwait(false);
        await session.PutOperationAsync(new LedgerOperation(idempotencyKey, requestHash, outcome), cancellationToken).ConfigureAwait(false);
        await session.CommitAsync(cancellationToken).ConfigureAwait(false);
        return decode(outcome);
    }

    private static async Task<(LedgerEntry Reserved, bool Open, bool Expired)> OpenReservationAsync(ILedgerSession session, ReservationId id, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var entries = await session.GetReservationEntriesAsync(id, cancellationToken).ConfigureAwait(false);
        var reserved = entries.FirstOrDefault(e => e.Kind == LedgerEntryKind.Reserved)
            ?? throw new InvalidOperationException($"{id} does not exist.");
        if (entries.Any(e => e.Kind is LedgerEntryKind.Committed or LedgerEntryKind.Released))
        {
            throw new InvalidOperationException($"{id} is already closed (committed or released).");
        }

        var expired = entries.Any(e => e.Kind == LedgerEntryKind.Expired) || reserved.ExpiresAt <= now;
        return (reserved, true, expired);
    }

    private static async Task AppendExpiriesAsync(ILedgerSession session, IReadOnlyList<LedgerEntry> entries, DateTimeOffset now, string idempotencyKey, CancellationToken cancellationToken)
    {
        var closedOrExpired = entries
            .Where(e => e.ReservationId is not null && e.Kind is LedgerEntryKind.Committed or LedgerEntryKind.Released or LedgerEntryKind.Expired)
            .Select(e => e.ReservationId!.Value)
            .ToHashSet();
        foreach (var reserved in entries.Where(e => e.Kind == LedgerEntryKind.Reserved && e.ExpiresAt <= now && !closedOrExpired.Contains(e.ReservationId!.Value)))
        {
            await session.AppendAsync(Closing(LedgerEntryKind.Expired, reserved, now, idempotencyKey), cancellationToken).ConfigureAwait(false);
        }
    }

    private static LedgerEntry Closing(LedgerEntryKind kind, LedgerEntry reserved, DateTimeOffset now, string idempotencyKey) => new()
    {
        Kind = kind,
        ReservationId = reserved.ReservationId,
        Scopes = reserved.Scopes,
        Amount = reserved.Amount,
        CostKind = CostKind.Estimated,
        RunId = reserved.RunId,
        TaskId = reserved.TaskId,
        At = now,
        IdempotencyKey = idempotencyKey,
    };

    private static void ValidateRequest(ReservationRequest request)
    {
        if (request.Amount.Currency is null || request.Amount.Amount < 0)
        {
            throw new ArgumentException("The reserved amount must be a non-negative amount with a currency.", nameof(request));
        }

        if (request.Lease <= TimeSpan.Zero)
        {
            throw new ArgumentException("The lease must be positive.", nameof(request));
        }

        if (request.Scopes is null || request.Scopes.Count == 0 || request.Scopes.Any(s => s is null || s.Scope.Key is null || s.Limit.Currency is null))
        {
            throw new ArgumentException("At least one scope with a limit is required.", nameof(request));
        }

        if (request.Scopes.Select(s => s.Scope).Distinct().Count() != request.Scopes.Count)
        {
            throw new ArgumentException("Scopes must be distinct.", nameof(request));
        }
    }

    private static void RequireOperator(Actor actor, string reason)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        if (actor.Kind != ActorKind.Human)
        {
            throw new ArgumentException("This ledger operation requires a human operator.", nameof(actor));
        }
    }

    // ---- serialization -----------------------------------------------------------------------------------------

    private static string Hash(string operation, Action<Utf8JsonWriter> body) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Json(w =>
        {
            w.WriteString("operation", operation);
            body(w);
        }))));

    private static string Json(Action<Utf8JsonWriter> body)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            body(writer);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private static T Parse<T>(string json, Func<JsonElement, T> read)
    {
        using var document = JsonDocument.Parse(json);
        return read(document.RootElement);
    }

    private static void WriteMoney(Utf8JsonWriter w, string name, Money money)
    {
        w.WriteStartObject(name);
        w.WriteString("amount", money.Amount.ToString(CultureInfo.InvariantCulture));
        w.WriteString("currency", money.Currency);
        w.WriteEndObject();
    }

    private static Money ReadMoney(JsonElement e, string name)
    {
        var money = e.GetProperty(name);
        return new Money(decimal.Parse(money.GetProperty("amount").GetString()!, NumberStyles.Number, CultureInfo.InvariantCulture), money.GetProperty("currency").GetString()!);
    }

    private static string EncodeOutcome(ReservationOutcome outcome) => outcome switch
    {
        Reservation r => Json(w =>
        {
            w.WriteString("type", "reserved");
            w.WriteString("id", r.Id.Value.ToString("D"));
            WriteMoney(w, "amount", r.Amount);
            w.WriteString("expires_at", r.ExpiresAt.ToString("O", CultureInfo.InvariantCulture));
            w.WriteStartArray("scopes");
            foreach (var scope in r.Scopes)
            {
                w.WriteStringValue(scope.Key);
            }

            w.WriteEndArray();
        }),
        ReservationDenied d => Json(w =>
        {
            w.WriteString("type", "denied");
            w.WriteString("reason", d.Reason.ToString());
            w.WriteString("scope", d.Scope?.Key);
            if (d.Remaining is { } remaining)
            {
                WriteMoney(w, "remaining", remaining);
            }
        }),
        _ => throw new ArgumentOutOfRangeException(nameof(outcome)),
    };

    private static ReservationOutcome DecodeOutcome(string json) => Parse<ReservationOutcome>(json, e => e.GetProperty("type").GetString() switch
    {
        "reserved" => new Reservation(
            new ReservationId(Guid.Parse(e.GetProperty("id").GetString()!)),
            ReadMoney(e, "amount"),
            [.. e.GetProperty("scopes").EnumerateArray().Select(s => new BudgetScope(s.GetString()!))],
            DateTimeOffset.ParseExact(e.GetProperty("expires_at").GetString()!, "O", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)),
        _ => new ReservationDenied(
            Enum.Parse<DenialReason>(e.GetProperty("reason").GetString()!),
            e.GetProperty("scope").GetString() is { } scope ? new BudgetScope(scope) : null,
            e.TryGetProperty("remaining", out _) ? ReadMoney(e, "remaining") : null),
    });
}
