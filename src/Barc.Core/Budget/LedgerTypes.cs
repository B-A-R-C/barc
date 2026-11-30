using Barc.Core.Domain;

namespace Barc.Core.Budget;

/// <summary>
/// A budget scope key, e.g. <c>task:&lt;id&gt;</c>, <c>run:&lt;id&gt;</c>, <c>day:2026-11-30</c>, <c>month:2026-11</c>,
/// <c>provider:anthropic</c>, <c>repository:owner/name</c>, <c>organization:acme</c>. Which scopes apply to a request and
/// their limits are decided by budget policy (BARC-044); the ledger only does atomic accounting per scope.
/// </summary>
public readonly record struct BudgetScope
{
    /// <summary>Initializes a scope.</summary>
    /// <param name="key">1-256 characters, no control characters.</param>
    public BudgetScope(string key)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length > 256 || key.Any(char.IsControl))
        {
            throw new ArgumentException("Budget scope keys must be 1-256 characters without control characters.", nameof(key));
        }

        Key = key;
    }

    /// <summary>Gets the scope key.</summary>
    public string Key { get; }

    /// <inheritdoc />
    public override string ToString() => Key ?? string.Empty;
}

/// <summary>A scope and the limit that applies to it for one request.</summary>
/// <param name="Scope">The scope.</param>
/// <param name="Limit">The scope's total limit; its currency must match the request.</param>
public sealed record ScopeLimit(BudgetScope Scope, Money Limit);

/// <summary>Opaque reservation identifier.</summary>
/// <param name="Value">The underlying identifier.</param>
public readonly record struct ReservationId(Guid Value)
{
    /// <inheritdoc />
    public override string ToString() => $"reservation-{Value:N}";
}

/// <summary>The kinds of append-only ledger entries.</summary>
public enum LedgerEntryKind
{
    /// <summary>An operator initialized (or re-initialized after loss) the ledger. Until then every reservation is denied.</summary>
    Initialized = 0,

    /// <summary>Worst-case cost reserved before a provider call.</summary>
    Reserved = 1,

    /// <summary>Actual (reported or billed) cost recorded for a reservation; closes it.</summary>
    Committed = 2,

    /// <summary>An unused reservation was returned; closes it.</summary>
    Released = 3,

    /// <summary>A reservation's lease passed without commit or release. It keeps counting as spent.</summary>
    Expired = 4,

    /// <summary>An operator correction of spend in one or more scopes (signed amount).</summary>
    Adjusted = 5,

    /// <summary>An operator acknowledged an overrun, unblocking the scope.</summary>
    OverrunAcknowledged = 6,
}

/// <summary>One immutable ledger entry. Entries are appended and never updated or deleted.</summary>
public sealed record LedgerEntry
{
    /// <summary>Gets the storage-assigned sequence number (0 before it is appended).</summary>
    public long Sequence { get; init; }

    /// <summary>Gets the entry kind.</summary>
    public required LedgerEntryKind Kind { get; init; }

    /// <summary>Gets the reservation this entry belongs to, if any.</summary>
    public ReservationId? ReservationId { get; init; }

    /// <summary>Gets the scopes the entry affects.</summary>
    public required IReadOnlyList<BudgetScope> Scopes { get; init; }

    /// <summary>Gets the amount (reserved, committed, released or adjusted), if the kind has one.</summary>
    public Money? Amount { get; init; }

    /// <summary>Gets the cost kind of <see cref="Amount"/>, if any.</summary>
    public CostKind? CostKind { get; init; }

    /// <summary>Gets when a reservation's lease expires (only for <see cref="LedgerEntryKind.Reserved"/>).</summary>
    public DateTimeOffset? ExpiresAt { get; init; }

    /// <summary>Gets a value indicating whether a commit exceeded its reservation.</summary>
    public bool Overrun { get; init; }

    /// <summary>Gets the run the entry belongs to, if any.</summary>
    public string? RunId { get; init; }

    /// <summary>Gets the task the entry belongs to, if any.</summary>
    public string? TaskId { get; init; }

    /// <summary>Gets when the entry was recorded.</summary>
    public required DateTimeOffset At { get; init; }

    /// <summary>Gets the idempotency key of the operation that appended the entry.</summary>
    public required string IdempotencyKey { get; init; }

    /// <summary>Gets the operator, for operator entries.</summary>
    public Actor? Actor { get; init; }

    /// <summary>Gets the operator's reason, for operator entries.</summary>
    public string? Reason { get; init; }
}

/// <summary>A request to reserve the worst-case cost of an operation in every listed scope at once.</summary>
/// <param name="IdempotencyKey">Unique per logical operation; replays return the original outcome.</param>
/// <param name="Amount">Worst-case cost (an estimate).</param>
/// <param name="Scopes">Every scope that must have room; the reservation succeeds only if all do.</param>
/// <param name="Lease">How long the reservation stays active before it expires (and keeps counting as spent).</param>
/// <param name="RunId">The run, if any.</param>
/// <param name="TaskId">The task, if any.</param>
public sealed record ReservationRequest(string IdempotencyKey, Money Amount, IReadOnlyList<ScopeLimit> Scopes, TimeSpan Lease, string? RunId = null, string? TaskId = null);

/// <summary>Why a reservation was denied.</summary>
public enum DenialReason
{
    /// <summary>A scope does not have enough room.</summary>
    InsufficientBudget = 0,

    /// <summary>A scope is blocked by an unacknowledged overrun.</summary>
    ScopeOverrun = 1,

    /// <summary>The request, a limit or existing scope entries use different currencies. Currencies are never converted.</summary>
    CurrencyMismatch = 2,

    /// <summary>The ledger has not been initialized (new or lost state); every scope is treated as exhausted.</summary>
    LedgerNotInitialized = 3,
}

/// <summary>The outcome of <see cref="IBudgetLedger.TryReserveAsync"/>.</summary>
public abstract record ReservationOutcome;

/// <summary>A granted reservation.</summary>
/// <param name="Id">The reservation id.</param>
/// <param name="Amount">The reserved amount.</param>
/// <param name="Scopes">The scopes it counts against.</param>
/// <param name="ExpiresAt">When the lease expires.</param>
public sealed record Reservation(ReservationId Id, Money Amount, IReadOnlyList<BudgetScope> Scopes, DateTimeOffset ExpiresAt) : ReservationOutcome
{
    /// <inheritdoc />
    public bool Equals(Reservation? other) =>
        other is not null && Id == other.Id && Amount == other.Amount && ExpiresAt == other.ExpiresAt && Scopes.SequenceEqual(other.Scopes);

    /// <inheritdoc />
    public override int GetHashCode() => Id.GetHashCode();
}

/// <summary>A denied reservation. Nothing was appended to the ledger.</summary>
/// <param name="Reason">Why.</param>
/// <param name="Scope">The scope that failed, if a specific one did.</param>
/// <param name="Remaining">The room left in that scope, if meaningful.</param>
public sealed record ReservationDenied(DenialReason Reason, BudgetScope? Scope, Money? Remaining) : ReservationOutcome;

/// <summary>The result of committing actual cost.</summary>
/// <param name="ReservationId">The reservation.</param>
/// <param name="Reserved">The reserved amount.</param>
/// <param name="Committed">The actual amount recorded.</param>
/// <param name="Overrun">Whether the actual cost exceeded the reservation (the scopes are now blocked).</param>
public sealed record CommitResult(ReservationId ReservationId, Money Reserved, Money Committed, bool Overrun);

/// <summary>The accounting state of one scope.</summary>
/// <param name="Scope">The scope.</param>
/// <param name="Currency">The scope's currency, or <see langword="null"/> if it has no entries.</param>
/// <param name="Committed">Sum of committed actual costs.</param>
/// <param name="Reserved">Sum of open reservations, including expired ones.</param>
/// <param name="Adjusted">Sum of operator adjustments.</param>
/// <param name="OverrunBlocked">Whether an unacknowledged overrun blocks the scope.</param>
public sealed record ScopeBalance(BudgetScope Scope, string? Currency, decimal Committed, decimal Reserved, decimal Adjusted, bool OverrunBlocked)
{
    /// <summary>Gets the amount counted as spent: committed + open reservations + adjustments.</summary>
    public decimal Spent => Committed + Reserved + Adjusted;
}

/// <summary>Thrown when an idempotency key is reused for a different request.</summary>
public sealed class IdempotencyKeyReusedException : InvalidOperationException
{
    /// <summary>Initializes a new instance of the <see cref="IdempotencyKeyReusedException"/> class.</summary>
    public IdempotencyKeyReusedException()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="IdempotencyKeyReusedException"/> class.</summary>
    /// <param name="message">The error message.</param>
    public IdempotencyKeyReusedException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="IdempotencyKeyReusedException"/> class.</summary>
    /// <param name="message">The error message.</param>
    /// <param name="innerException">The inner exception.</param>
    public IdempotencyKeyReusedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
