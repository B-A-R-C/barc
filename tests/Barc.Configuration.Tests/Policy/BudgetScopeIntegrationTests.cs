using Barc.Configuration.Policy;
using Barc.Core.Budget;
using Barc.Core.Domain;
using Barc.Core.Paths;
using static Barc.Configuration.Tests.TestSupport;

namespace Barc.Configuration.Tests.Policy;

/// <summary>Effective policy → budget scopes → ledger, end to end.</summary>
public sealed class BudgetScopeIntegrationTests
{
    private static readonly PolicySource Source = new(PolicySourceKind.CommandLine, "/ops/barc-policy.yaml");
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);

    private static BudgetLimits Limits(string repoBudget, string centralBudget)
    {
        var repo = Load($"schema_version: 1\nproviders:\n  - {{ id: anthropic, kind: direct-api, billing: api-usage }}\nbudget: {repoBudget}\n");
        AssertValid(repo);
        var central = CentralPolicyLoader.LoadText($"schema_version: 1\nproviders:\n  - {{ id: anthropic, kind: direct-api, billing: api-usage }}\nbudget: {centralBudget}\n", Source, "/ops");
        Assert.True(central.IsValid);
        var effective = EffectivePolicyResolver.Resolve(BuiltInInvariants.Current, central.Policy!, repo.Configuration!, RepositoryPath.Create("org/repo"));
        Assert.True(effective.IsValid);
        return effective.Policy!.ToBudgetLimits();
    }

    [Theory]
    // repo only, central only, both (repo lower), both (central lower), neither (only the required per_task/monthly)
    [InlineData("{ limits: { per_task: 1, per_run: 4, monthly: 50 } }", "{ limits: {} }", 4)]
    [InlineData("{ limits: { per_task: 1, monthly: 50 } }", "{ limits: { per_run: 6 } }", 6)]
    [InlineData("{ limits: { per_task: 1, per_run: 4, monthly: 50 } }", "{ limits: { per_run: 6 } }", 4)]
    [InlineData("{ limits: { per_task: 1, per_run: 9, monthly: 50 } }", "{ limits: { per_run: 6 } }", 6)]
    [InlineData("{ limits: { per_task: 1, monthly: 50 } }", "{ limits: {} }", 0)]
    public void The_run_scope_limit_is_the_minimum_of_the_layers(string repo, string central, decimal expected)
    {
        var scopes = BudgetPlanner.ScopesFor(new BudgetContext("org/repo", "r", "t", WorkClass.Reactive, Now), Limits(repo, central));
        Assert.Equal(expected, scopes.Money.Single(s => s.Kind == BudgetScopeKind.Run).Limit.Limit.Amount);
    }

    [Fact]
    public async Task An_enabled_provider_without_a_per_run_limit_anywhere_cannot_spend()
    {
        var limits = Limits("{ limits: { per_task: 1, monthly: 50 } }", "{ limits: { daily: 10 } }");
        using var storage = new InMemoryLedgerStorage();
        var ledger = new BudgetLedger(storage, TimeProvider.System);
        await ledger.InitializeAsync("init", new Actor(ActorKind.Human, "operator"), "test", TestContext.Current.CancellationToken);

        var outcome = await new BudgetGate(ledger).TryReserveAsync(
            "call-1",
            new BudgetContext("org/repo", "run-1", "task-1", WorkClass.Reactive, Now),
            limits,
            new Money(0.01m, "USD"),
            100,
            TimeSpan.FromMinutes(5),
            TestContext.Current.CancellationToken);

        Assert.False(outcome.Granted);
        Assert.Equal(("run:run-1", DenialReason.InsufficientBudget), (outcome.Denial!.Scope!.Value.Key, outcome.Denial.Reason));
    }

    [Fact]
    public void Only_task_run_day_and_month_scopes_are_planned_in_schema_v1()
    {
        // Provider and organization scopes need policy keys that schema v1 does not have; none are invented.
        var scopes = BudgetPlanner.ScopesFor(new BudgetContext("org/repo", "r", "t", WorkClass.Reactive, Now), Limits("{ limits: { per_task: 1, monthly: 50 } }", "{ limits: { monthly: 300 } }"));
        Assert.Equal([BudgetScopeKind.Task, BudgetScopeKind.Run, BudgetScopeKind.Day, BudgetScopeKind.Month], scopes.Money.Select(s => s.Kind));
        Assert.DoesNotContain(scopes.Money, s => s.Limit.Scope.Key.StartsWith("organization", StringComparison.Ordinal));
    }
}
