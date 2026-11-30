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

    private static BudgetLimits Limits(string repoBudget, string centralBudget, string centralExtra = "") => Effective(repoBudget, centralBudget, centralExtra).ToBudgetLimits();

    private static EffectivePolicy Effective(string repoBudget, string centralBudget, string centralExtra = "", string identity = "org/repo")
    {
        var repo = Load($"schema_version: 1\nproviders:\n  - {{ id: anthropic, kind: direct-api, billing: api-usage }}\n  - {{ id: openai, kind: direct-api, billing: api-usage }}\nbudget: {repoBudget}\n");
        AssertValid(repo);
        var central = CentralPolicyLoader.LoadText($"schema_version: 1\n{centralExtra}budget: {centralBudget}\n", Source, "/ops");
        Assert.True(central.IsValid, string.Join("; ", central.Diagnostics.Select(d => $"{d.Code} {d.Path} {d.Message}")));
        var effective = EffectivePolicyResolver.Resolve(BuiltInInvariants.Current, central.Policy!, repo.Configuration!, RepositoryPath.Create(identity));
        Assert.True(effective.IsValid);
        return effective.Policy!;
    }

    private const string Providers = "providers:\n  - { id: anthropic, kind: direct-api, billing: api-usage, budget: { limits: { monthly: 200 } } }\n  - { id: openai, kind: direct-api, billing: api-usage }\n";

    [Theory]
    // repo only, central only, both (repo lower), both (central lower), neither (only the required per_task/monthly)
    [InlineData("{ limits: { per_task: 1, per_run: 4, monthly: 50 } }", "{ limits: {} }", 4)]
    [InlineData("{ limits: { per_task: 1, monthly: 50 } }", "{ limits: { per_run: 6 } }", 6)]
    [InlineData("{ limits: { per_task: 1, per_run: 4, monthly: 50 } }", "{ limits: { per_run: 6 } }", 4)]
    [InlineData("{ limits: { per_task: 1, per_run: 9, monthly: 50 } }", "{ limits: { per_run: 6 } }", 6)]
    [InlineData("{ limits: { per_task: 1, monthly: 50 } }", "{ limits: {} }", 0)]
    public void The_run_scope_limit_is_the_minimum_of_the_layers(string repo, string central, decimal expected)
    {
        var scopes = BudgetPlanner.ScopesFor(new BudgetContext("org/repo", "anthropic", "r", "t", WorkClass.Reactive, Now), Limits(repo, central, Providers));
        Assert.Equal(expected, scopes.Money.Single(s => s.Kind == BudgetScopeKind.Run).Limit.Limit.Amount);
    }

    [Fact]
    public async Task An_enabled_provider_without_a_per_run_limit_anywhere_cannot_spend()
    {
        var limits = Limits("{ limits: { per_task: 1, monthly: 50 } }", "{ limits: { daily: 10 } }", Providers);
        using var storage = new InMemoryLedgerStorage();
        var ledger = new BudgetLedger(storage, TimeProvider.System);
        await ledger.InitializeAsync("init", new Actor(ActorKind.Human, "operator"), "test", TestContext.Current.CancellationToken);

        var outcome = await new BudgetGate(ledger).TryReserveAsync(
            "call-1",
            new BudgetContext("org/repo", "anthropic", "run-1", "task-1", WorkClass.Reactive, Now),
            limits,
            new Money(0.01m, "USD"),
            100,
            TimeSpan.FromMinutes(5),
            TestContext.Current.CancellationToken);

        Assert.False(outcome.Granted);
        Assert.Equal(("run:run-1", DenialReason.InsufficientBudget), (outcome.Denial!.Scope!.Value.Key, outcome.Denial.Reason));
    }

    [Fact]
    public void The_organization_scope_is_present_only_when_central_policy_defines_it()
    {
        const string Repo = "{ limits: { per_task: 1, monthly: 50 } }";
        var context = new BudgetContext("org/repo", "openai", "r", "t", WorkClass.Reactive, Now);
        string[] variants =
        [
            Providers,                                                               // no organization block
            "organization: { id: org }\n" + Providers,                               // an id alone defines no total
        ];
        foreach (var variant in variants)
        {
            var scopes = BudgetPlanner.ScopesFor(context, Limits(Repo, "{ limits: { monthly: 300 } }", variant));
            Assert.Equal([BudgetScopeKind.Task, BudgetScopeKind.Run, BudgetScopeKind.Day, BudgetScopeKind.Month], scopes.Money.Select(s => s.Kind));
        }

        var withTotal = BudgetPlanner.ScopesFor(context, Limits(Repo, "{ limits: { monthly: 300 } }", "organization: { id: org, budget: { limits: { monthly: 900 } } }\n" + Providers));
        var organization = Assert.Single(withTotal.Money, s => s.Kind == BudgetScopeKind.Organization);
        Assert.Equal(("organization:org/month:2026-12", 900m), (organization.Limit.Scope.Key, organization.Limit.Limit.Amount));
    }

    [Fact]
    public void A_provider_scope_is_planned_only_for_the_provider_central_policy_limits()
    {
        var limits = Limits("{ limits: { per_task: 1, monthly: 50 } }", "{ limits: {} }", Providers);
        var anthropic = BudgetPlanner.ScopesFor(new BudgetContext("org/repo", "anthropic", "r", "t", WorkClass.Reactive, Now), limits);
        var openai = BudgetPlanner.ScopesFor(new BudgetContext("org/repo", "openai", "r", "t", WorkClass.Reactive, Now), limits);
        var provider = Assert.Single(anthropic.Money, s => s.Kind == BudgetScopeKind.Provider);
        Assert.Equal(("provider:anthropic/month:2026-12", 200m), (provider.Limit.Scope.Key, provider.Limit.Limit.Amount));
        Assert.DoesNotContain(openai.Money, s => s.Kind == BudgetScopeKind.Provider);
    }

    [Fact]
    public void Shared_totals_carry_central_provenance_and_ignore_repository_layers()
    {
        var policy = Effective(
            "{ limits: { per_task: 1, monthly: 50 } }",
            "{ limits: { monthly: 300 } }",
            "organization: { id: org, budget: { limits: { daily: 40, monthly: 900 } } }\n" + Providers + "repositories:\n  - { match: 'org/*', budget: { limits: { monthly: 20 } } }\n");
        Assert.Equal(("org", "Central:organization.id"), (policy.OrganizationBudget!.Id.Value, policy.OrganizationBudget.Id.Source.ToString()));
        Assert.Equal((900m, "Central:organization.budget.limits.monthly"), (policy.OrganizationBudget.Limits.Monthly!.Value.Amount, policy.OrganizationBudget.Limits.Monthly.Source.ToString()));
        Assert.Equal((200m, "Central:providers[0].budget.limits.monthly"), (policy.Providers[0].Limits.Monthly!.Value.Amount, policy.Providers[0].Limits.Monthly!.Source.ToString()));
        Assert.Null(policy.Providers[0].Limits.Daily);
        Assert.False(policy.Providers[1].Limits.IsSet);
        Assert.Equal(20m, policy.Limits.Monthly.Value.Amount);   // the override narrows the per-repository cap only
    }
}
