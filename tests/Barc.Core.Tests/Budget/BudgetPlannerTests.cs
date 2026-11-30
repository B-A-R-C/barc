using Barc.Core.Budget;
using Barc.Core.Domain;

namespace Barc.Core.Tests.Budget;

public sealed class BudgetPlannerTests
{
    private static readonly BudgetLimits Limits = new(Usd(2), Usd(8), Usd(10), Usd(120), TokensPerTask: 100_000, TokensPerRun: 400_000, ReserveFraction: 0.25m);

    private static Money Usd(decimal amount) => new(amount, "USD");

    private static BudgetContext Context(DateTimeOffset at, WorkClass work = WorkClass.Proactive) =>
        new("example-org/service", "run-1", "task-1", work, at);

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

    private Task<BudgetGateOutcome> Call(BudgetGate gate, WorkClass work, decimal cost, long tokens = 10, string task = "t1") =>
        gate.TryReserveAsync($"call-{Interlocked.Increment(ref _calls)}", new BudgetContext("org/repo", "run-1", task, work, Now), Limits, Usd(cost), tokens, TimeSpan.FromMinutes(30), Token);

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
    public async Task A_money_denial_reserves_no_tokens()
    {
        var (ledger, gate) = await Setup();
        var denied = await Call(gate, WorkClass.Reactive, 6m, tokens: 10);
        Assert.Equal("task:t1", denied.Denial!.Scope!.Value.Key);
        Assert.Equal(0m, (await ledger.GetBalanceAsync(new BudgetScope("tokens/task:t1"), Token)).Spent);
    }
}
