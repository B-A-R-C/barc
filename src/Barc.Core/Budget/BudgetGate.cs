namespace Barc.Core.Budget;

/// <summary>The outcome of <see cref="BudgetGate.TryReserveAsync"/>.</summary>
/// <param name="Money">The money reservation, or <see langword="null"/> if denied.</param>
/// <param name="Tokens">The token reservation, or <see langword="null"/> if denied or no token limits apply.</param>
/// <param name="Denial">Why the reservation was denied, naming the exact scope and remaining amount; <see langword="null"/> if granted.</param>
public sealed record BudgetGateOutcome(Reservation? Money, Reservation? Tokens, ReservationDenied? Denial)
{
    /// <summary>Gets a value indicating whether the call may proceed.</summary>
    public bool Granted => Denial is null;
}

/// <summary>
/// Reserves money and token budget for one provider call against every applicable scope. The call may proceed only if
/// both reservations succeed; if the token reservation is denied, the money reservation is released, so a denied
/// call holds nothing.
/// </summary>
/// <param name="ledger">The ledger.</param>
public sealed class BudgetGate(IBudgetLedger ledger)
{
    /// <summary>Reserves the worst-case cost and tokens of a call.</summary>
    /// <param name="idempotencyKey">Idempotency key of the call; suffixed per reservation.</param>
    /// <param name="context">Who spends, for what and when.</param>
    /// <param name="limits">The effective limits.</param>
    /// <param name="worstCaseCost">Worst-case money cost.</param>
    /// <param name="worstCaseTokens">Worst-case tokens (input plus maximum output).</param>
    /// <param name="lease">Reservation lease.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    public async Task<BudgetGateOutcome> TryReserveAsync(
        string idempotencyKey,
        BudgetContext context,
        BudgetLimits limits,
        Money worstCaseCost,
        long worstCaseTokens,
        TimeSpan lease,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(idempotencyKey);
        ArgumentOutOfRangeException.ThrowIfNegative(worstCaseTokens);
        var scopes = BudgetPlanner.ScopesFor(context, limits);

        var money = await ledger.TryReserveAsync(
            new ReservationRequest($"{idempotencyKey}/money", worstCaseCost, [.. scopes.Money.Select(s => s.Limit)], lease, context.RunId, context.TaskId),
            cancellationToken).ConfigureAwait(false);
        if (money is ReservationDenied moneyDenied)
        {
            return new BudgetGateOutcome(null, null, moneyDenied);
        }

        var moneyReservation = (Reservation)money;
        if (scopes.Tokens.Count == 0)
        {
            return new BudgetGateOutcome(moneyReservation, null, null);
        }

        var tokens = await ledger.TryReserveAsync(
            new ReservationRequest($"{idempotencyKey}/tokens", new Money(worstCaseTokens, BudgetPlanner.TokenUnit), [.. scopes.Tokens.Select(s => s.Limit)], lease, context.RunId, context.TaskId),
            cancellationToken).ConfigureAwait(false);
        if (tokens is ReservationDenied tokensDenied)
        {
            await ledger.ReleaseAsync($"{idempotencyKey}/money-release", moneyReservation.Id, cancellationToken).ConfigureAwait(false);
            return new BudgetGateOutcome(null, null, tokensDenied);
        }

        return new BudgetGateOutcome(moneyReservation, (Reservation)tokens, null);
    }
}
