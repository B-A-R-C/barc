using Barc.Core.Domain;

namespace Barc.Core.Budget;

/// <summary>
/// The append-only budget ledger (ADR-0011): reserve the worst case before a provider call, commit actual cost after
/// it, release what was not used. Every mutating operation is atomic, idempotent (replays with the same key return
/// the original result and append nothing) and fail-closed.
/// </summary>
/// <remarks>Limit selection belongs to budget policy (BARC-044); limits arrive with each request.</remarks>
public interface IBudgetLedger
{
    /// <summary>Initializes the ledger. Until an operator does so (again after state loss), every reservation is denied.</summary>
    /// <param name="idempotencyKey">The idempotency key.</param>
    /// <param name="actor">A human operator.</param>
    /// <param name="reason">Why, e.g. "new installation" or "state restored from backup".</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    Task InitializeAsync(string idempotencyKey, Actor actor, string reason, CancellationToken cancellationToken = default);

    /// <summary>Reserves <see cref="ReservationRequest.Amount"/> in every requested scope, or none.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    Task<ReservationOutcome> TryReserveAsync(ReservationRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Records the actual cost of a reservation and closes it. If it exceeds the reservation, the full actual amount is
    /// recorded (reality wins) and every scope of the reservation is blocked until an operator acknowledges the overrun.
    /// Late commits of expired reservations are accepted (reconciliation with provider usage).
    /// </summary>
    /// <param name="idempotencyKey">The idempotency key.</param>
    /// <param name="reservationId">The reservation.</param>
    /// <param name="actual">The actual cost; must be <see cref="CostKind.Reported"/> or <see cref="CostKind.Billed"/> and in the reservation's currency.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    Task<CommitResult> CommitAsync(string idempotencyKey, ReservationId reservationId, CostRecord actual, CancellationToken cancellationToken = default);

    /// <summary>Returns an unused, unexpired reservation. Expired reservations need <see cref="ReleaseExpiredAsync"/>.</summary>
    /// <param name="idempotencyKey">The idempotency key.</param>
    /// <param name="reservationId">The reservation.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    Task ReleaseAsync(string idempotencyKey, ReservationId reservationId, CancellationToken cancellationToken = default);

    /// <summary>Releases an expired reservation after an operator established that the call did not incur cost.</summary>
    /// <param name="idempotencyKey">The idempotency key.</param>
    /// <param name="reservationId">The reservation.</param>
    /// <param name="actor">A human operator.</param>
    /// <param name="reason">Why it is safe to release.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    Task ReleaseExpiredAsync(string idempotencyKey, ReservationId reservationId, Actor actor, string reason, CancellationToken cancellationToken = default);

    /// <summary>Acknowledges an overrun, unblocking the scope.</summary>
    /// <param name="idempotencyKey">The idempotency key.</param>
    /// <param name="scope">The blocked scope.</param>
    /// <param name="actor">A human operator.</param>
    /// <param name="reason">Why.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    Task AcknowledgeOverrunAsync(string idempotencyKey, BudgetScope scope, Actor actor, string reason, CancellationToken cancellationToken = default);

    /// <summary>Records an operator correction of spend (positive or negative) in the given scopes.</summary>
    /// <param name="idempotencyKey">The idempotency key.</param>
    /// <param name="scopes">The scopes.</param>
    /// <param name="delta">The signed correction.</param>
    /// <param name="actor">A human operator.</param>
    /// <param name="reason">Why.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    Task AdjustAsync(string idempotencyKey, IReadOnlyList<BudgetScope> scopes, Money delta, Actor actor, string reason, CancellationToken cancellationToken = default);

    /// <summary>Returns the accounting state of a scope.</summary>
    /// <param name="scope">The scope.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    Task<ScopeBalance> GetBalanceAsync(BudgetScope scope, CancellationToken cancellationToken = default);
}

/// <summary>Storage primitives for <see cref="BudgetLedger"/>. Implementations provide atomic, serialized sessions.</summary>
public interface ILedgerStorage
{
    /// <summary>Starts an exclusive session. Concurrent sessions are serialized; disposing without commit discards appends.</summary>
    /// <param name="cancellationToken">A cancellation token.</param>
    Task<ILedgerSession> BeginAsync(CancellationToken cancellationToken = default);
}

/// <summary>A stored idempotent operation.</summary>
/// <param name="Key">The idempotency key.</param>
/// <param name="RequestHash">A hash of the request, to detect key reuse for a different request.</param>
/// <param name="Outcome">The serialized outcome returned on replay.</param>
public sealed record LedgerOperation(string Key, string RequestHash, string Outcome);

/// <summary>One exclusive, transactional ledger session.</summary>
public interface ILedgerSession : IAsyncDisposable
{
    /// <summary>Returns <see langword="true"/> if an <see cref="LedgerEntryKind.Initialized"/> entry exists.</summary>
    /// <param name="cancellationToken">A cancellation token.</param>
    Task<bool> IsInitializedAsync(CancellationToken cancellationToken = default);

    /// <summary>Returns every entry that affects any of <paramref name="scopes"/>, ordered by sequence, without duplicates.</summary>
    /// <param name="scopes">The scopes.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    Task<IReadOnlyList<LedgerEntry>> GetScopeEntriesAsync(IReadOnlyCollection<BudgetScope> scopes, CancellationToken cancellationToken = default);

    /// <summary>Returns every entry of a reservation, ordered by sequence.</summary>
    /// <param name="reservationId">The reservation.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    Task<IReadOnlyList<LedgerEntry>> GetReservationEntriesAsync(ReservationId reservationId, CancellationToken cancellationToken = default);

    /// <summary>Appends an entry; the storage assigns its sequence number.</summary>
    /// <param name="entry">The entry.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    Task AppendAsync(LedgerEntry entry, CancellationToken cancellationToken = default);

    /// <summary>Returns a stored operation by idempotency key.</summary>
    /// <param name="key">The key.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    Task<LedgerOperation?> GetOperationAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>Stores an operation's outcome under its idempotency key.</summary>
    /// <param name="operation">The operation.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    Task PutOperationAsync(LedgerOperation operation, CancellationToken cancellationToken = default);

    /// <summary>Commits the session.</summary>
    /// <param name="cancellationToken">A cancellation token.</param>
    Task CommitAsync(CancellationToken cancellationToken = default);
}
