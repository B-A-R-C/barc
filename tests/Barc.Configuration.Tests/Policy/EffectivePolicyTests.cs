using System.Globalization;
using System.Text;
using Barc.Configuration.Diagnostics;
using Barc.Configuration.Model;
using Barc.Configuration.Policy;
using Barc.Core.Domain;
using Barc.Core.Paths;
using static Barc.Configuration.Tests.TestSupport;

namespace Barc.Configuration.Tests.Policy;

public sealed class EffectivePolicyTests
{
    private static readonly RepositoryPath Identity = RepositoryPath.Create("example-org/service");
    private static readonly PolicySource Source = new(PolicySourceKind.CommandLine, "/ops/barc-policy.yaml");

    private static BarcConfiguration Repo(string yaml)
    {
        var result = Load("schema_version: 1\n" + yaml);
        AssertValid(result);
        return result.Configuration!;
    }

    private static CentralPolicy Central(string yaml)
    {
        var result = CentralPolicyLoader.LoadText("schema_version: 1\n" + yaml, Source, "/ops");
        Assert.True(result.IsValid, string.Join("; ", result.Diagnostics.Select(d => $"{d.Code} {d.Path} {d.Message}")));
        return result.Policy!;
    }

    private static EffectivePolicyResult Resolve(string repo, string central, RepositoryPath? identity = null) =>
        EffectivePolicyResolver.Resolve(BuiltInInvariants.Current, Central(central), Repo(repo), identity ?? Identity);

    private static EffectivePolicy Policy(string repo, string central, RepositoryPath? identity = null)
    {
        var result = Resolve(repo, central, identity);
        Assert.True(result.IsValid, string.Join("; ", result.Diagnostics.Select(d => $"{d.Code} {d.Message}")));
        return result.Policy!;
    }

    private const string Executable = "capabilities: { execution: true, pull_requests: true }\npaths: { allowed: [\"src/**\"] }\ncommands:\n  test: { run: [make, test] }\nvalidation: { required: [test] }\n";

    // ---- capabilities ------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(true, true, true, PolicyLayer.Repository)]
    [InlineData(true, false, false, PolicyLayer.Central)]
    [InlineData(false, true, false, PolicyLayer.Repository)]
    public void Execution_is_the_and_of_all_layers(bool repo, bool central, bool expected, PolicyLayer decidedBy)
    {
        var repoYaml = repo ? Executable : "";
        var result = Resolve(repoYaml, $"autonomy: {{ allow_execution: {central.ToString().ToLowerInvariant()}, allow_pull_requests: true }}\n");
        Assert.Equal((expected, decidedBy), (result.Policy!.Execution.Value, result.Policy.Execution.Source.Layer));
        Assert.Equal(repo && !central, result.Diagnostics.Any(d => d.Code == DiagnosticCodes.CapabilityNarrowed && d.Path == "capabilities.execution"));
    }

    [Fact]
    public void Pull_requests_need_execution_at_every_layer()
    {
        var policy = Policy(Executable, "autonomy: { allow_execution: false, allow_pull_requests: true }\n");
        Assert.False(policy.PullRequests.Value);
        Assert.Equal(PolicyLayer.Central, policy.PullRequests.Source.Layer);
    }

    [Fact]
    public void The_built_in_policy_allows_nothing_that_needs_trust()
    {
        var policy = EffectivePolicyResolver.Resolve(BuiltInInvariants.Current, CentralPolicy.BuiltIn, Repo(Executable + "risk: { auto_authorize_max: medium }\n"), Identity).Policy!;
        Assert.False(policy.Execution.Value);
        Assert.False(policy.PullRequests.Value);
        Assert.Null(policy.AutoAuthorizeMax.Value);
        Assert.Empty(policy.Providers);
        Assert.False(policy.AutomaticMerge.Value);
    }

    // ---- autonomy ----------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("medium", "medium", RiskLevel.Medium, PolicyLayer.BuiltIn)]
    [InlineData("medium", "low", RiskLevel.Low, PolicyLayer.Central)]
    [InlineData("low", "medium", RiskLevel.Low, PolicyLayer.Repository)]
    [InlineData("medium", "none", null, PolicyLayer.Central)]
    [InlineData("none", "medium", null, PolicyLayer.Repository)]
    public void Automatic_authorization_is_the_minimum_including_the_built_in_ceiling(string repo, string central, RiskLevel? expected, PolicyLayer decidedBy)
    {
        var policy = Policy($"risk: {{ auto_authorize_max: {repo} }}\n", $"autonomy: {{ max_auto_authorize: {central} }}\n");
        Assert.Equal((expected, decidedBy), (policy.AutoAuthorizeMax.Value, policy.AutoAuthorizeMax.Source.Layer));
    }

    // ---- budget ------------------------------------------------------------------------------------------------

    [Fact]
    public void Money_limits_unset_in_every_layer_are_zero()
    {
        var policy = Policy("", "");
        foreach (var limit in new[] { policy.Limits.PerTask, policy.Limits.PerRun, policy.Limits.Daily, policy.Limits.Monthly })
        {
            Assert.Equal(0m, limit.Value.Amount);
            Assert.Equal(PolicyLayer.BuiltIn, limit.Source.Layer);
            Assert.Contains("fail closed", limit.Source.Path, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Money_limits_are_the_minimum_of_the_layers_that_set_them()
    {
        var result = Resolve(
            "budget: { limits: { per_task: 2, per_run: 8, monthly: 400 } }\n",
            "budget: { limits: { per_run: 10, daily: 25, monthly: 300 } }\n");
        var limits = result.Policy!.Limits;
        Assert.Equal((2m, PolicyLayer.Repository), (limits.PerTask.Value.Amount, limits.PerTask.Source.Layer));
        Assert.Equal((8m, PolicyLayer.Repository), (limits.PerRun.Value.Amount, limits.PerRun.Source.Layer));
        Assert.Equal((25m, PolicyLayer.Central), (limits.Daily.Value.Amount, limits.Daily.Source.Layer));
        Assert.Equal((300m, PolicyLayer.Central, "budget.limits.monthly"), (limits.Monthly.Value.Amount, limits.Monthly.Source.Layer, limits.Monthly.Source.Path));
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.BudgetNarrowed && d.Path == "budget.limits.monthly" && d.Severity == DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Ties_name_the_most_authoritative_layer() =>
        Assert.Equal(PolicyLayer.Central, Policy("budget: { limits: { monthly: 300 } }\n", "budget: { limits: { monthly: 300 } }\n").Limits.Monthly.Source.Layer);

    [Fact]
    public void Currency_mismatch_is_an_error()
    {
        var result = Resolve("budget: { currency: EUR, limits: { monthly: 10 } }\n", "budget: { currency: USD, limits: { monthly: 300 } }\n");
        Assert.False(result.IsValid);
        Assert.Null(result.Policy);
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.CurrencyMismatch && d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void A_repository_without_money_limits_adopts_the_central_currency()
    {
        var policy = Policy("", "budget: { currency: EUR, limits: { monthly: 300 } }\n");
        Assert.Equal("EUR", policy.Limits.Currency.Value);
        Assert.Equal("EUR", policy.Limits.PerTask.Value.Currency);
    }

    // ---- providers, models, network ----------------------------------------------------------------------------

    private const string TwoProviders = """
        providers:
          - { id: anthropic, kind: direct-api, billing: api-usage, credential: { env: ANTHROPIC_API_KEY }, models: [{ id: model-a, tiers: [standard] }] }
          - { id: openai, kind: direct-api, billing: api-usage, models: [{ id: model-o, tiers: [standard] }] }

        """;

    [Fact]
    public void Providers_are_the_intersection_and_central_definitions_win()
    {
        var result = Resolve(
            """
            providers:
              - { id: anthropic, kind: direct-api, billing: api-usage }
              - { id: openai, kind: coding-cli, billing: subscription }
              - { id: local, kind: direct-api, billing: self-hosted }
              - { id: disabled, kind: direct-api, billing: api-usage, enabled: false }
            budget: { limits: { per_task: 1, monthly: 10 } }
            """,
            TwoProviders);
        var provider = Assert.Single(result.Policy!.Providers);
        Assert.Equal(("anthropic", "ANTHROPIC_API_KEY"), (provider.Id, provider.CredentialEnvironmentVariable));
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.ProviderMismatch && d.Path == "providers[1]");
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.ProviderNarrowed && d.Path == "providers[2]");
        Assert.DoesNotContain(result.Diagnostics, d => d.Path == "providers[3]");
    }

    [Fact]
    public void Models_must_be_allowed_by_central_policy()
    {
        var result = Resolve(
            """
            providers:
              - { id: anthropic, kind: direct-api, billing: api-usage }
            budget: { limits: { per_task: 1, monthly: 10 } }
            models:
              default: { provider: anthropic, model: model-a }
              activities:
                implementation: { provider: anthropic, tier: frontier, model: model-unlisted }
            """,
            TwoProviders);
        var policy = result.Policy!;
        Assert.Equal("model-a", policy.DefaultModel.Model);
        Assert.Null(policy.ActivityModels[Core.Providers.AgentActivity.Implementation].Model);
        Assert.Equal(Core.Providers.ModelTier.Frontier, policy.ActivityModels[Core.Providers.AgentActivity.Implementation].Tier);
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.ModelNarrowed);
    }

    [Theory]
    [InlineData(true, "[api.nuget.org]", true)]
    [InlineData(true, "[]", false)]
    [InlineData(false, "[api.nuget.org]", false)]
    public void Command_network_is_the_and_of_request_and_central_hosts(bool requested, string hosts, bool expected)
    {
        var result = Resolve($"commands:\n  restore: {{ run: [dotnet, restore], network: {requested.ToString().ToLowerInvariant()} }}\n", $"network: {{ allowed_hosts: {hosts} }}\n");
        Assert.Equal(expected, result.Policy!.Commands["restore"].Network.Value);
        Assert.Equal(requested && !expected, result.Diagnostics.Any(d => d.Code == DiagnosticCodes.NetworkNarrowed));
    }

    // ---- approvals, paths --------------------------------------------------------------------------------------

    [Fact]
    public void Required_approvals_are_at_least_the_built_in_minimum()
    {
        Assert.Equal(3, Policy("review: { required_approvals: 3 }\n", "").RequiredApprovals.Value);
        var minimum = Policy("", "").RequiredApprovals;
        Assert.True(minimum.Value >= BuiltInInvariants.Current.MinimumRequiredApprovals);
    }

    [Theory]
    [InlineData(".barc/config.yaml")]
    [InlineData(".github/workflows/ci.yml")]
    [InlineData("src/.gitattributes")]
    [InlineData("src/secret/key.pem")]
    public void Forbidden_and_protected_paths_are_never_writable(string path)
    {
        var policy = Policy("paths: { allowed: [\"**\"], forbidden: [\"src/secret/**\"] }\n", "");
        Assert.False(policy.Writable.IsWritable(RepositoryPath.Create(path)));
        Assert.True(policy.Writable.IsWritable(RepositoryPath.Create("src/app.cs")));
    }

    // ---- overrides ---------------------------------------------------------------------------------------------

    private const string WithOverrides = """
        autonomy: { max_auto_authorize: medium, allow_execution: true, allow_pull_requests: true }
        budget: { limits: { monthly: 300 } }
        repositories:
          - { match: "example-org/payments-*", budget: { limits: { monthly: 50 } }, autonomy: { max_auto_authorize: none, allow_pull_requests: false } }
          - { match: "example-org/payments-legacy", autonomy: { allow_execution: false } }

        """;

    [Fact]
    public void Matching_overrides_narrow_and_name_themselves_as_the_source()
    {
        var policy = Policy(Executable + "risk: { auto_authorize_max: low }\nbudget: { limits: { monthly: 200 } }\n", WithOverrides, RepositoryPath.Create("example-org/payments-api"));
        Assert.Equal((50m, PolicyLayer.CentralRepositoryOverride, "repositories[0].budget.limits.monthly"), (policy.Limits.Monthly.Value.Amount, policy.Limits.Monthly.Source.Layer, policy.Limits.Monthly.Source.Path));
        Assert.Null(policy.AutoAuthorizeMax.Value);
        Assert.False(policy.PullRequests.Value);
        Assert.True(policy.Execution.Value);
    }

    [Fact]
    public void Several_overrides_can_apply_and_all_narrow()
    {
        var policy = Policy(Executable, WithOverrides, RepositoryPath.Create("example-org/payments-legacy"));
        Assert.False(policy.Execution.Value);
        Assert.Equal("repositories[1].autonomy.allow_execution", policy.Execution.Source.Path);
        Assert.Equal(50m, policy.Limits.Monthly.Value.Amount);
    }

    [Fact]
    public void Non_matching_overrides_are_ignored()
    {
        var policy = Policy(Executable + "risk: { auto_authorize_max: low }\n", WithOverrides, RepositoryPath.Create("example-org/website"));
        Assert.Equal((300m, PolicyLayer.Central), (policy.Limits.Monthly.Value.Amount, policy.Limits.Monthly.Source.Layer));
        Assert.Equal(RiskLevel.Low, policy.AutoAuthorizeMax.Value);
        Assert.True(policy.PullRequests.Value);
    }

    // ---- golden and properties ---------------------------------------------------------------------------------

    [Fact]
    public async Task Golden_dotnet_library_example_with_example_policy()
    {
        var repo = await ConfigurationLoader.LoadFileAsync(Path.Combine(RepositoryRoot, "examples", "dotnet-library", ".barc", "config.yaml"), TestContext.Current.CancellationToken);
        var central = await CentralPolicyLoader.LoadAsync(new PolicySource(PolicySourceKind.CommandLine, Path.Combine(RepositoryRoot, "examples", "policy", "barc-policy.yaml")), null, TestContext.Current.CancellationToken);
        var result = EffectivePolicyResolver.Resolve(BuiltInInvariants.Current, central.Policy!, repo.Configuration!, RepositoryPath.Create("example-org/fast-collections"));
        Assert.True(result.IsValid);

        var actual = EffectivePolicyJson.Write(result.Policy!).Replace(RepositoryRoot.Replace('\\', '/'), "<repo>", StringComparison.Ordinal);
        var path = Path.Combine(RepositoryRoot, "tests", "Barc.Configuration.Tests", "Policy", "golden", "dotnet-library.effective.json");
        if (Environment.GetEnvironmentVariable("BARC_UPDATE_GOLDEN") == "1")
        {
            await File.WriteAllTextAsync(path, actual, TestContext.Current.CancellationToken);
        }

        Assert.Equal((await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken)).ReplaceLineEndings("\n"), actual);
    }

    [Fact]
    public void Narrowing_holds_for_a_thousand_random_layer_combinations()
    {
        // Property: whatever the inputs, the effective value is never more permissive than any single layer.
        var random = new Random(20261130);
        decimal?[] amounts = [null, 0m, 1m, 5m, 50m, 300m];
        string[] levels = ["none", "low", "medium"];
        string[] samplePaths = [".barc/config.yaml", ".github/x.yml", "src/a.cs", "src/secret/k.pem", "docs/x.md", "deep/.git/config", "a/.gitattributes"];
        var checkedCombinations = 0;
        for (var i = 0; i < 1000; i++)
        {
            var repoLimits = Enumerable.Range(0, 4).Select(_ => amounts[random.Next(amounts.Length)]).ToArray();
            var centralLimits = Enumerable.Range(0, 4).Select(_ => amounts[random.Next(amounts.Length)]).ToArray();
            var overrideLimit = amounts[random.Next(amounts.Length)];
            var repoExecution = random.Next(2) == 0;
            var repoPrs = repoExecution && random.Next(2) == 0;
            var centralExecution = random.Next(2) == 0;
            var centralPrs = random.Next(2) == 0;
            var repoAuto = levels[random.Next(levels.Length)];
            var centralAuto = levels[random.Next(levels.Length)];
            var matches = random.Next(2) == 0;
            decimal?[] organizationTotals = [null, 300m, 1000m];   // never below a generated per-repository limit (POL0112)
            var organizationMonthly = organizationTotals[random.Next(organizationTotals.Length)];

            // Keep generated layers individually valid (nesting per_task <= per_run <= daily <= monthly).
            Array.Sort(repoLimits, (a, b) => (a ?? decimal.MaxValue).CompareTo(b ?? decimal.MaxValue));
            Array.Sort(centralLimits, (a, b) => (a ?? decimal.MaxValue).CompareTo(b ?? decimal.MaxValue));
            var overrideValue = overrideLimit is { } o && centralLimits[3] is { } c && o > c ? c : overrideLimit;

            var repoYaml = new StringBuilder();
            repoYaml.Append(CultureInfo.InvariantCulture, $"capabilities: {{ execution: {Bool(repoExecution)}, pull_requests: {Bool(repoPrs)} }}\n");
            if (repoExecution)
            {
                repoYaml.Append("paths: { allowed: [\"**\"], forbidden: [\"src/secret/**\"] }\ncommands:\n  t: { run: [t] }\nvalidation: { required: [t] }\n");
            }

            repoYaml.Append(CultureInfo.InvariantCulture, $"risk: {{ auto_authorize_max: {repoAuto} }}\nbudget: {{ limits: {Limits(repoLimits)} }}\n");
            var centralYaml = (organizationMonthly is { } om ? $"organization: {{ id: org, budget: {{ limits: {{ monthly: {om.ToString(CultureInfo.InvariantCulture)} }} }} }}\n" : string.Empty) +
                $"autonomy: {{ max_auto_authorize: {centralAuto}, allow_execution: {Bool(centralExecution)}, allow_pull_requests: {Bool(centralPrs)} }}\n" +
                $"budget: {{ limits: {Limits(centralLimits)} }}\n" +
                (overrideValue is { } ov ? $"repositories:\n  - {{ match: \"org/*\", budget: {{ limits: {{ monthly: {ov.ToString(CultureInfo.InvariantCulture)} }} }} }}\n" : string.Empty);

            var policy = Policy(repoYaml.ToString(), centralYaml, RepositoryPath.Create(matches ? "org/repo" : "other/repo"));
            checkedCombinations++;

            Assert.True(!policy.Execution.Value || (repoExecution && centralExecution));
            Assert.True(!policy.PullRequests.Value || (repoPrs && centralPrs && policy.Execution.Value));
            Assert.True(Rank(policy.AutoAuthorizeMax.Value) <= Math.Min(Math.Min(Rank(repoAuto), Rank(centralAuto)), (int)BuiltInInvariants.Current.AutoAuthorizeCeiling));
            var effective = new[] { policy.Limits.PerTask, policy.Limits.PerRun, policy.Limits.Daily, policy.Limits.Monthly };
            for (var k = 0; k < 4; k++)
            {
                var value = effective[k].Value.Amount;
                Assert.True(repoLimits[k] is not { } r || value <= r);
                Assert.True(centralLimits[k] is not { } cl || value <= cl);
                Assert.True(repoLimits[k] is not null || centralLimits[k] is not null || (k == 3 && overrideValue is not null && matches) || value == 0m);
            }

            if (matches && overrideValue is { } applied)
            {
                Assert.True(policy.Limits.Monthly.Value.Amount <= applied);
            }

            // The planner sees exactly the narrowed per-repository limits; the organization total is central policy's,
            // whatever the repository asks for, and exists only when central policy defines it.
            var budget = policy.ToBudgetLimits();
            Assert.Equal(effective.Select(e => e.Value), new[] { budget.PerTask, budget.PerRun, budget.Daily, budget.Monthly });
            Assert.Equal(organizationMonthly, budget.Organization?.Limits.Monthly?.Amount);
            Assert.True(policy.OrganizationBudget is null || policy.OrganizationBudget.Limits.Monthly!.Source.Layer == PolicyLayer.Central);

            foreach (var sample in samplePaths.Select(RepositoryPath.Create))
            {
                Assert.True(!policy.Writable.IsWritable(sample) || (!ProtectedPaths.IsProtected(sample) && !sample.Value.StartsWith("src/secret/", StringComparison.Ordinal)));
            }
        }

        Assert.Equal(1000, checkedCombinations);

        static string Bool(bool value) => value ? "true" : "false";
        static int Rank(object? level) => level switch { null or "none" => -1, "low" or RiskLevel.Low => 0, "medium" or RiskLevel.Medium => 1, RiskLevel r => (int)r, _ => 9 };
        static string Limits(decimal?[] values)
        {
            string[] keys = ["per_task", "per_run", "daily", "monthly"];
            var parts = keys.Zip(values).Where(p => p.Second is not null).Select(p => $"{p.First}: {p.Second!.Value.ToString(CultureInfo.InvariantCulture)}");
            return "{ " + string.Join(", ", parts) + " }";
        }
    }

    [Fact]
    public void The_resolver_performs_no_io()
    {
        var source = File.ReadAllText(Path.Combine(RepositoryRoot, "src", "Barc.Configuration", "Policy", "EffectivePolicyResolver.cs"));
        foreach (var forbidden in new[] { "File.", "Directory.", "Environment.", "DateTime", "Stream", "HttpClient" })
        {
            Assert.DoesNotContain(forbidden, source, StringComparison.Ordinal);
        }
    }
}
