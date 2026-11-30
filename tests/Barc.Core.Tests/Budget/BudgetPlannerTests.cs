using Barc.Core.Budget;
using Barc.Core.Domain;

namespace Barc.Core.Tests.Budget;

public sealed class BudgetPlannerTests
{
    private static readonly BudgetLimits Limits = new(Usd(2), Usd(8), Usd(10), Usd(120), TokensPerTask: 100_000, TokensPerRun: 400_000, ReserveFraction: 0.25m);

    private static Money Usd(decimal amount) => new(amount, "USD");

    private static BudgetContext Context(DateTimeOffset at, WorkClass work = WorkClass.Proactive) =>
        new("example-org/service", "anthropic", "run-1", "task-1", work, at);

    private static PlannedScope Scope(BudgetScopes scopes, BudgetScopeKind kind) => scopes.Money.Single(s => s.Kind == kind);

    [Fact]
    public void Every_call_is_bound_by_task_run_day_and_month_scopes()
    {
        var scopes = BudgetPlanner.ScopesFor(Context(new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero), WorkClass.Reactive), Limits);
        Assert.Equal(
            ["task:task-1", "run:run-1", "repository:example-org/service/day:2026-12-15", "repository:example-org/service/month:2026-12"],
            scopes.Money.Select(s => s.Limit.Scope.Key));
        Assert.Equal([Usd(2), Usd(8), Usd(10), Usd(120)], scopes.Money.Select(s => s.Limit.Limit));
    }

    [Fact]
    public void New_year_boundary_starts_new_day_and_month_scopes()
    {
        var before = BudgetPlanner.ScopesFor(Context(new DateTimeOffset(2026, 12, 31, 23, 59, 59, TimeSpan.Zero)), Limits);
        var after = BudgetPlanner.ScopesFor(Context(new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero)), Limits);
        Assert.NotEqual(Scope(before, BudgetScopeKind.Day).Limit.Scope, Scope(after, BudgetScopeKind.Day).Limit.Scope);
        Assert.NotEqual(Scope(before, BudgetScopeKind.Month).Limit.Scope, Scope(after, BudgetScopeKind.Month).Limit.Scope);
        Assert.Equal(new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero), Scope(before, BudgetScopeKind.Day).PeriodEnd);
        Assert.Equal(Scope(before, BudgetScopeKind.Day).PeriodEnd, Scope(after, BudgetScopeKind.Day).PeriodStart);
    }

    [Theory]
    [InlineData(2028, 2, 29, "2028-02-29", "2028-03-01T00:00:00+00:00")]   // leap day
    [InlineData(2027, 2, 28, "2027-02-28", "2027-03-01T00:00:00+00:00")]   // non-leap February
    [InlineData(2026, 4, 30, "2026-04-30", "2026-05-01T00:00:00+00:00")]   // 30-day month
    public void Month_lengths_and_leap_days_are_handled(int year, int month, int day, string dayKey, string monthEnd)
    {
        var scopes = BudgetPlanner.ScopesFor(Context(new DateTimeOffset(year, month, day, 12, 0, 0, TimeSpan.Zero)), Limits);
        Assert.EndsWith($"/day:{dayKey}", Scope(scopes, BudgetScopeKind.Day).Limit.Scope.Key, StringComparison.Ordinal);
        Assert.Equal(DateTimeOffset.Parse(monthEnd, System.Globalization.CultureInfo.InvariantCulture), Scope(scopes, BudgetScopeKind.Month).PeriodEnd);
    }

    [Fact]
    public void Periods_are_utc_whatever_the_local_offset()
    {
        // 23:30 at UTC-2 on 31 December is 01:30 UTC on 1 January.
        var scopes = BudgetPlanner.ScopesFor(Context(new DateTimeOffset(2026, 12, 31, 23, 30, 0, TimeSpan.FromHours(-2))), Limits);
        Assert.EndsWith("/day:2027-01-01", Scope(scopes, BudgetScopeKind.Day).Limit.Scope.Key, StringComparison.Ordinal);
        Assert.EndsWith("/month:2027-01", Scope(scopes, BudgetScopeKind.Month).Limit.Scope.Key, StringComparison.Ordinal);
        Assert.Equal(TimeSpan.Zero, Scope(scopes, BudgetScopeKind.Day).PeriodStart!.Value.Offset);
    }

    [Fact]
    public void Repositories_never_share_day_or_month_scopes()
    {
        var at = new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);
        var a = BudgetPlanner.ScopesFor(Context(at), Limits);
        var b = BudgetPlanner.ScopesFor(Context(at) with { RepositoryId = "example-org/other" }, Limits);
        Assert.NotEqual(Scope(a, BudgetScopeKind.Day).Limit.Scope, Scope(b, BudgetScopeKind.Day).Limit.Scope);
        Assert.NotEqual(Scope(a, BudgetScopeKind.Month).Limit.Scope, Scope(b, BudgetScopeKind.Month).Limit.Scope);
    }

    [Fact]
    public void Proactive_work_leaves_the_reserve_fraction_of_day_and_month_limits()
    {
        var at = new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);
        var proactive = BudgetPlanner.ScopesFor(Context(at, WorkClass.Proactive), Limits);
        var reactive = BudgetPlanner.ScopesFor(Context(at, WorkClass.Reactive), Limits);
        Assert.Equal(Usd(7.5m), Scope(proactive, BudgetScopeKind.Day).Limit.Limit);
        Assert.Equal(Usd(90m), Scope(proactive, BudgetScopeKind.Month).Limit.Limit);
        Assert.Equal(Usd(10m), Scope(reactive, BudgetScopeKind.Day).Limit.Limit);
        Assert.Equal(Scope(proactive, BudgetScopeKind.Task).Limit.Limit, Scope(reactive, BudgetScopeKind.Task).Limit.Limit);   // task and run are not reduced
    }

    [Fact]
    public void Token_scopes_exist_only_for_configured_token_limits()
    {
        var at = new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);
        var both = BudgetPlanner.ScopesFor(Context(at), Limits);
        Assert.Equal(["tokens/task:task-1", "tokens/run:run-1"], both.Tokens.Select(s => s.Limit.Scope.Key));
        Assert.All(both.Tokens, s => Assert.Equal(BudgetPlanner.TokenUnit, s.Limit.Limit.Currency));
        Assert.Empty(BudgetPlanner.ScopesFor(Context(at), Limits with { TokensPerTask = null, TokensPerRun = null }).Tokens);
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.0)]
    public void Invalid_reserve_fractions_are_rejected(double fraction) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => BudgetPlanner.ScopesFor(Context(DateTimeOffset.UnixEpoch), Limits with { ReserveFraction = (decimal)fraction }));

    [Fact]
    public void A_provider_id_is_required() =>
        Assert.Throws<ArgumentException>(() => BudgetPlanner.ScopesFor(Context(DateTimeOffset.UnixEpoch) with { ProviderId = " " }, Limits));

    // ---- provider and organization scopes ------------------------------------------------------------------------

    private static readonly BudgetLimits Shared = Limits with
    {
        Providers = new Dictionary<string, PeriodLimits>(StringComparer.Ordinal) { ["anthropic"] = new(Usd(40), Usd(400)), ["openai"] = new(null, Usd(100)) },
        Organization = new OrganizationLimits("example-org", new PeriodLimits(Usd(100), Usd(1000))),
    };

    [Fact]
    public void Provider_and_organization_scopes_are_planned_only_when_configured()
    {
        var at = new DateTimeOffset(2026, 12, 31, 23, 59, 59, TimeSpan.Zero);
        Assert.DoesNotContain(BudgetPlanner.ScopesFor(Context(at), Limits).Money, s => s.Kind is BudgetScopeKind.Provider or BudgetScopeKind.Organization);

        var scopes = BudgetPlanner.ScopesFor(Context(at, WorkClass.Reactive), Shared);
        Assert.Equal(
            [
                "task:task-1", "run:run-1", "repository:example-org/service/day:2026-12-31", "repository:example-org/service/month:2026-12",
                "provider:anthropic/day:2026-12-31", "provider:anthropic/month:2026-12",
                "organization:example-org/day:2026-12-31", "organization:example-org/month:2026-12",
            ],
            scopes.Money.Select(s => s.Limit.Scope.Key));
        Assert.Equal([Usd(40), Usd(400), Usd(100), Usd(1000)], scopes.Money.Skip(4).Select(s => s.Limit.Limit));
        Assert.Equal(
            [BudgetPeriod.None, BudgetPeriod.None, BudgetPeriod.Day, BudgetPeriod.Month, BudgetPeriod.Day, BudgetPeriod.Month, BudgetPeriod.Day, BudgetPeriod.Month],
            scopes.Money.Select(s => s.Period));
        Assert.Equal(new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero), scopes.Money.Single(s => s.Limit.Scope.Key == "organization:example-org/month:2026-12").PeriodEnd);
    }

    [Fact]
    public void Only_the_periods_a_shared_total_sets_are_planned()
    {
        var scopes = BudgetPlanner.ScopesFor(Context(new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero)) with { ProviderId = "openai" }, Shared with { Organization = new OrganizationLimits("example-org", new PeriodLimits(Usd(100), null)) });
        Assert.Equal(["provider:openai/month:2026-12"], scopes.Money.Where(s => s.Kind == BudgetScopeKind.Provider).Select(s => s.Limit.Scope.Key));
        Assert.Equal(["organization:example-org/day:2026-12-15"], scopes.Money.Where(s => s.Kind == BudgetScopeKind.Organization).Select(s => s.Limit.Scope.Key));
    }

    [Fact]
    public void A_provider_without_its_own_total_gets_no_provider_scope()
    {
        var scopes = BudgetPlanner.ScopesFor(Context(new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero)) with { ProviderId = "local-model" }, Shared);
        Assert.DoesNotContain(scopes.Money, s => s.Kind == BudgetScopeKind.Provider);
        Assert.Equal(2, scopes.Money.Count(s => s.Kind == BudgetScopeKind.Organization));
    }

    [Fact]
    public void Shared_scopes_do_not_depend_on_the_repository_and_keep_the_reserve()
    {
        var at = new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);
        var a = BudgetPlanner.ScopesFor(Context(at), Shared).Money.Where(s => s.Kind is BudgetScopeKind.Provider or BudgetScopeKind.Organization).ToList();
        var b = BudgetPlanner.ScopesFor(Context(at) with { RepositoryId = "example-org/other" }, Shared).Money.Where(s => s.Kind is BudgetScopeKind.Provider or BudgetScopeKind.Organization).ToList();
        Assert.Equal(a.Select(s => s.Limit), b.Select(s => s.Limit));
        Assert.Equal([Usd(30), Usd(300), Usd(75), Usd(750)], a.Select(s => s.Limit.Limit));   // proactive: × (1 − 0.25)
    }
}

public sealed class BudgetGateTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);
    private static readonly BudgetLimits Limits = new(Usd(5), Usd(50), Usd(10), Usd(100), TokensPerTask: 1000, TokensPerRun: null, ReserveFraction: 0.25m);
    private readonly InMemoryLedgerStorage _storage = new();
    private int _calls;

    public void Dispose() => _storage.Dispose();

    private static Money Usd(decimal amount) => new(amount, "USD");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private async Task<(BudgetLedger Ledger, BudgetGate Gate)> Setup()
    {
        var ledger = new BudgetLedger(_storage, TimeProvider.System);
        await ledger.InitializeAsync("init", new Actor(ActorKind.Human, "operator"), "test", Token);
        return (ledger, new BudgetGate(ledger));
    }

    private Task<BudgetGateOutcome> Call(BudgetGate gate, WorkClass work, decimal cost, long tokens = 10, string task = "t1", string repository = "org/repo", string provider = "anthropic", BudgetLimits? limits = null) =>
        gate.TryReserveAsync($"call-{Interlocked.Increment(ref _calls)}", new BudgetContext(repository, provider, "run-1", task, work, Now), limits ?? Limits, Usd(cost), tokens, TimeSpan.FromMinutes(30), Token);

    [Fact]
    public async Task Proactive_work_stops_at_the_reserve_while_reactive_work_continues()
    {
        var (_, gate) = await Setup();
        Assert.True((await Call(gate, WorkClass.Proactive, 4m, task: "a")).Granted);
        Assert.True((await Call(gate, WorkClass.Proactive, 3.5m, task: "b")).Granted);   // 7.5 = 10 × (1 − 0.25)

        var denied = await Call(gate, WorkClass.Proactive, 0.01m, task: "c");
        Assert.False(denied.Granted);
        Assert.EndsWith("/day:2026-12-15", denied.Denial!.Scope!.Value.Key, StringComparison.Ordinal);
        Assert.Equal(Usd(0m), denied.Denial.Remaining);

        Assert.True((await Call(gate, WorkClass.Reactive, 2.5m, task: "d")).Granted);    // reactive may use the reserve
        Assert.False((await Call(gate, WorkClass.Reactive, 0.01m, task: "e")).Granted);  // until the full limit is used
    }

    [Fact]
    public async Task Token_exhaustion_denies_independently_and_releases_the_money_reservation()
    {
        var (ledger, gate) = await Setup();
        Assert.True((await Call(gate, WorkClass.Reactive, 1m, tokens: 900)).Granted);

        var denied = await Call(gate, WorkClass.Reactive, 0.01m, tokens: 200);
        Assert.False(denied.Granted);
        Assert.Equal("tokens/task:t1", denied.Denial!.Scope!.Value.Key);
        Assert.Equal(new Money(100, BudgetPlanner.TokenUnit), denied.Denial.Remaining);
        Assert.Equal(1m, (await ledger.GetBalanceAsync(new BudgetScope("task:t1"), Token)).Spent);   // the denied call holds no money
    }

    [Fact]
    public async Task A_provider_total_limits_only_that_providers_calls()
    {
        var (_, gate) = await Setup();
        var limits = Limits with { Providers = new Dictionary<string, PeriodLimits>(StringComparer.Ordinal) { ["anthropic"] = new(null, Usd(3)) } };
        Assert.True((await Call(gate, WorkClass.Reactive, 3m, task: "a", limits: limits)).Granted);

        var denied = await Call(gate, WorkClass.Reactive, 0.01m, task: "b", limits: limits);
        Assert.False(denied.Granted);
        Assert.Equal(("provider:anthropic/month:2026-12", Usd(0m)), (denied.Denial!.Scope!.Value.Key, denied.Denial.Remaining));

        // Another provider in the same repository, run and month is not affected by the anthropic total.
        Assert.True((await Call(gate, WorkClass.Reactive, 4m, task: "c", provider: "openai", limits: limits)).Granted);
    }

    [Fact]
    public async Task Organization_totals_aggregate_across_repositories_sharing_a_ledger()
    {
        var (ledger, gate) = await Setup();
        var limits = Limits with { Organization = new OrganizationLimits("org", new PeriodLimits(Usd(12), null)) };
        Assert.True((await Call(gate, WorkClass.Reactive, 5m, task: "a", repository: "org/one", limits: limits)).Granted);
        Assert.True((await Call(gate, WorkClass.Reactive, 5m, task: "b", repository: "org/two", limits: limits)).Granted);

        // Each repository has 5 of its own 10 daily left, but the organization has only 2 left today.
        var denied = await Call(gate, WorkClass.Reactive, 3m, task: "c", repository: "org/three", limits: limits);
        Assert.False(denied.Granted);
        Assert.Equal(("organization:org/day:2026-12-15", Usd(2m)), (denied.Denial!.Scope!.Value.Key, denied.Denial.Remaining));
        Assert.Equal(10m, (await ledger.GetBalanceAsync(new BudgetScope("organization:org/day:2026-12-15"), Token)).Spent);
        Assert.True((await Call(gate, WorkClass.Reactive, 2m, task: "d", repository: "org/three", limits: limits)).Granted);
    }

    [Fact]
    public async Task A_money_denial_reserves_no_tokens()
    {
        var (ledger, gate) = await Setup();
        var denied = await Call(gate, WorkClass.Reactive, 6m, tokens: 10);
        Assert.Equal("task:t1", denied.Denial!.Scope!.Value.Key);
        Assert.Equal(0m, (await ledger.GetBalanceAsync(new BudgetScope("tokens/task:t1"), Token)).Spent);
    }
}
