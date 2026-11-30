namespace Barc.Core.Budget;

/// <summary>Whether work was initiated proactively (discovery, schedules) or reactively (event triggers).</summary>
public enum WorkClass
{
    /// <summary>Discovery and scheduled work; limited to <c>limit × (1 − reserve_fraction)</c> for day and month scopes.</summary>
    Proactive = 0,

    /// <summary>Work triggered by events (CI failure, advisory); may use the full limit.</summary>
    Reactive = 1,
}

/// <summary>The kind of a planned budget scope.</summary>
public enum BudgetScopeKind
{
    /// <summary>One task (all its attempts).</summary>
    Task = 0,

    /// <summary>One run.</summary>
    Run = 1,

    /// <summary>One UTC calendar day for one repository.</summary>
    Day = 2,

    /// <summary>One UTC calendar month for one repository.</summary>
    Month = 3,

    /// <summary>One UTC day or month for one provider, shared by every repository that uses the same ledger. Planned only
    /// when central policy sets <c>providers[].budget.limits</c> for that provider.</summary>
    Provider = 4,

    /// <summary>One UTC day or month for the whole organization, shared by every repository that uses the same ledger.
    /// Planned only when central policy sets <c>organization.budget.limits</c>.</summary>
    Organization = 5,
}

/// <summary>The accounting period of a planned scope.</summary>
public enum BudgetPeriod
{
    /// <summary>No period: the scope lives as long as its task or run.</summary>
    None = 0,

    /// <summary>One UTC calendar day, <c>[00:00, 24:00)</c>.</summary>
    Day = 1,

    /// <summary>One UTC calendar month.</summary>
    Month = 2,
}

/// <summary>Shared day and month totals (provider or organization); an unset limit plans no scope for that period.</summary>
/// <param name="Daily">Per-UTC-day total, or <see langword="null"/> for none.</param>
/// <param name="Monthly">Per-UTC-month total, or <see langword="null"/> for none.</param>
public sealed record PeriodLimits(Money? Daily, Money? Monthly)
{
    /// <summary>Gets limits that plan no scope.</summary>
    public static PeriodLimits None { get; } = new(null, null);

    /// <summary>Gets a value indicating whether at least one period has a limit.</summary>
    public bool IsSet => Daily is not null || Monthly is not null;
}

/// <summary>Organization-wide totals.</summary>
/// <param name="Id">The organization id (central policy <c>organization.id</c>); part of the scope key.</param>
/// <param name="Limits">The totals.</param>
public sealed record OrganizationLimits(string Id, PeriodLimits Limits);

/// <summary>The limits that apply to one repository, as computed by the effective policy (minimum of all layers).</summary>
/// <param name="PerTask">Per-task money limit (zero when no layer sets one).</param>
/// <param name="PerRun">Per-run money limit.</param>
/// <param name="Daily">Per-UTC-day money limit.</param>
/// <param name="Monthly">Per-UTC-month money limit.</param>
/// <param name="TokensPerTask">Per-task token limit, or <see langword="null"/> for none.</param>
/// <param name="TokensPerRun">Per-run token limit, or <see langword="null"/> for none.</param>
/// <param name="ReserveFraction">Fraction of day and month limits reserved for reactive work (0 ≤ f &lt; 1).</param>
public sealed record BudgetLimits(Money PerTask, Money PerRun, Money Daily, Money Monthly, long? TokensPerTask, long? TokensPerRun, decimal ReserveFraction)
{
    private static readonly IReadOnlyDictionary<string, PeriodLimits> NoProviders = new Dictionary<string, PeriodLimits>(StringComparer.Ordinal);

    /// <summary>Gets the shared per-provider totals, keyed by provider id. A provider without an entry has no provider scope.</summary>
    public IReadOnlyDictionary<string, PeriodLimits> Providers { get; init; } = NoProviders;

    /// <summary>Gets the organization-wide totals, or <see langword="null"/> when central policy defines none.</summary>
    public OrganizationLimits? Organization { get; init; }
}

/// <summary>Who is about to spend, for what and when.</summary>
/// <param name="RepositoryId">The repository identity (<c>owner/name</c>, supplied by the controller).</param>
/// <param name="ProviderId">The provider the call goes to (central policy <c>providers[].id</c>).</param>
/// <param name="RunId">The run.</param>
/// <param name="TaskId">The task.</param>
/// <param name="WorkClass">Proactive or reactive.</param>
/// <param name="At">When the call is made; periods are computed in UTC.</param>
public sealed record BudgetContext(string RepositoryId, string ProviderId, string RunId, string TaskId, WorkClass WorkClass, DateTimeOffset At);

/// <summary>A scope that applies to a call, with its effective limit and period.</summary>
/// <param name="Kind">The scope kind.</param>
/// <param name="Limit">The ledger scope and the limit to reserve against (after the reserve fraction).</param>
/// <param name="PeriodStart">Start of the UTC period (inclusive), for day and month scopes.</param>
/// <param name="PeriodEnd">End of the UTC period (exclusive), for day and month scopes.</param>
public sealed record PlannedScope(BudgetScopeKind Kind, ScopeLimit Limit, DateTimeOffset? PeriodStart, DateTimeOffset? PeriodEnd)
{
    /// <summary>Gets the accounting period: <see cref="BudgetPeriod.None"/> for task and run scopes.</summary>
    public BudgetPeriod Period => PeriodStart is not { } start || PeriodEnd is not { } end
        ? BudgetPeriod.None
        : end - start == TimeSpan.FromDays(1) ? BudgetPeriod.Day : BudgetPeriod.Month;
}

/// <summary>All scopes for one call: money scopes and, if token limits are set, token scopes.</summary>
/// <param name="Money">Money scopes: always task, run, day and month; then provider and organization scopes where configured.</param>
/// <param name="Tokens">Token scopes in <see cref="BudgetPlanner.TokenUnit"/>; empty when no token limits are set.</param>
public sealed record BudgetScopes(IReadOnlyList<PlannedScope> Money, IReadOnlyList<PlannedScope> Tokens);

/// <summary>
/// Derives the budget scopes and effective limits for a provider call. Pure: no clock, no I/O; the ledger
/// (<see cref="IBudgetLedger"/>) remains the only stateful part.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Periods are UTC: a day is <c>[00:00, 24:00)</c> UTC and a month is the calendar month in UTC. Local time zones
/// are never used, so daylight-saving transitions cannot create double or missing budgets.</item>
/// <item>Day and month scope keys include the repository identity, so repositories that share a state store never
/// share a daily or monthly budget.</item>
/// <item>Provider (<c>provider:&lt;id&gt;/…</c>) and organization (<c>organization:&lt;id&gt;/…</c>) day and month keys do
/// <em>not</em> include the repository, so every repository that shares a ledger draws from the same total. They are
/// planned only for periods central policy limits; there is no fail-closed zero for an unset shared total, because the
/// per-repository day and month scopes already are.</item>
/// <item>Proactive work may use only <c>limit × (1 − reserve_fraction)</c> of every day and month scope (repository,
/// provider, organization); reactive work may use the full limit. Task and run scopes are not reduced.</item>
/// <item>Token limits are enforced as separate scopes in <see cref="TokenUnit"/>, through the same ledger.</item>
/// </list>
/// </remarks>
public static class BudgetPlanner
{
    /// <summary>
    /// The ledger unit used for token scopes. The ledger never mixes or converts units, so token scopes behave exactly
    /// like money scopes. The code starts with X, the range ISO 4217 keeps for units that are not national currencies.
    /// </summary>
    public const string TokenUnit = "XTK";

    /// <summary>Returns every scope that applies to a call.</summary>
    /// <param name="context">The call context.</param>
    /// <param name="limits">The effective limits.</param>
    public static BudgetScopes ScopesFor(BudgetContext context, BudgetLimits limits)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(limits);
        ArgumentException.ThrowIfNullOrWhiteSpace(context.RepositoryId);
        ArgumentException.ThrowIfNullOrWhiteSpace(context.ProviderId);
        ArgumentException.ThrowIfNullOrWhiteSpace(context.RunId);
        ArgumentException.ThrowIfNullOrWhiteSpace(context.TaskId);
        if (limits.ReserveFraction is < 0m or >= 1m)
        {
            throw new ArgumentOutOfRangeException(nameof(limits), limits.ReserveFraction, "The reserve fraction must be in [0, 1).");
        }

        var (dayStart, dayEnd) = UtcDay(context.At);
        var (monthStart, monthEnd) = UtcMonth(context.At);
        var periodFactor = context.WorkClass == WorkClass.Proactive ? 1m - limits.ReserveFraction : 1m;
        var repository = $"repository:{context.RepositoryId}";

        List<PlannedScope> money =
        [
            new(BudgetScopeKind.Task, new ScopeLimit(new BudgetScope($"task:{context.TaskId}"), limits.PerTask), null, null),
            new(BudgetScopeKind.Run, new ScopeLimit(new BudgetScope($"run:{context.RunId}"), limits.PerRun), null, null),
            new(BudgetScopeKind.Day, new ScopeLimit(new BudgetScope($"{repository}/day:{dayStart:yyyy-MM-dd}"), Scale(limits.Daily, periodFactor)), dayStart, dayEnd),
            new(BudgetScopeKind.Month, new ScopeLimit(new BudgetScope($"{repository}/month:{monthStart:yyyy-MM}"), Scale(limits.Monthly, periodFactor)), monthStart, monthEnd),
        ];

        void Shared(BudgetScopeKind kind, string prefix, PeriodLimits shared)
        {
            if (shared.Daily is { } daily)
            {
                money.Add(new(kind, new ScopeLimit(new BudgetScope($"{prefix}/day:{dayStart:yyyy-MM-dd}"), Scale(daily, periodFactor)), dayStart, dayEnd));
            }

            if (shared.Monthly is { } monthly)
            {
                money.Add(new(kind, new ScopeLimit(new BudgetScope($"{prefix}/month:{monthStart:yyyy-MM}"), Scale(monthly, periodFactor)), monthStart, monthEnd));
            }
        }

        if (limits.Providers.TryGetValue(context.ProviderId, out var provider))
        {
            Shared(BudgetScopeKind.Provider, $"provider:{context.ProviderId}", provider);
        }

        if (limits.Organization is { } organization)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(organization.Id, nameof(limits));
            Shared(BudgetScopeKind.Organization, $"organization:{organization.Id}", organization.Limits);
        }

        var tokens = new List<PlannedScope>();
        if (limits.TokensPerTask is { } perTask)
        {
            tokens.Add(new(BudgetScopeKind.Task, new ScopeLimit(new BudgetScope($"tokens/task:{context.TaskId}"), new Money(perTask, TokenUnit)), null, null));
        }

        if (limits.TokensPerRun is { } perRun)
        {
            tokens.Add(new(BudgetScopeKind.Run, new ScopeLimit(new BudgetScope($"tokens/run:{context.RunId}"), new Money(perRun, TokenUnit)), null, null));
        }

        return new BudgetScopes(money, tokens);
    }

    /// <summary>Returns the UTC day containing <paramref name="at"/> as <c>[start, end)</c>.</summary>
    /// <param name="at">The instant.</param>
    public static (DateTimeOffset Start, DateTimeOffset End) UtcDay(DateTimeOffset at)
    {
        var utc = at.ToUniversalTime();
        var start = new DateTimeOffset(utc.Year, utc.Month, utc.Day, 0, 0, 0, TimeSpan.Zero);
        return (start, start.AddDays(1));
    }

    /// <summary>Returns the UTC calendar month containing <paramref name="at"/> as <c>[start, end)</c>.</summary>
    /// <param name="at">The instant.</param>
    public static (DateTimeOffset Start, DateTimeOffset End) UtcMonth(DateTimeOffset at)
    {
        var utc = at.ToUniversalTime();
        var start = new DateTimeOffset(utc.Year, utc.Month, 1, 0, 0, 0, TimeSpan.Zero);
        return (start, start.AddMonths(1));
    }

    /// <summary>Scales a limit, rounding down to the smallest unit of the amount's scale so the reserve is never undercut.</summary>
    private static Money Scale(Money limit, decimal factor) =>
        factor == 1m ? limit : new Money(decimal.Round(limit.Amount * factor, 6, MidpointRounding.ToZero), limit.Currency);
}
