using Barc.Configuration.Diagnostics;
using Barc.Configuration.Policy;
using Barc.Core.Domain;
using Barc.Core.Providers;
using Json.Schema;
using static Barc.Configuration.Tests.TestSupport;

namespace Barc.Configuration.Tests;

public sealed class CentralPolicyTests : IDisposable
{
    private static readonly PolicySource TestSource = new(PolicySourceKind.CommandLine, "/ops/barc-policy.yaml");
    private static readonly Lazy<JsonSchema> Schema = new(() => JsonSchema.FromFile(Path.Combine(RepositoryRoot, "schemas", "barc-policy.v1.schema.json")));
    private readonly string _directory = Directory.CreateTempSubdirectory("barc-policy-").FullName;

    private static string ExamplePath => Path.Combine(RepositoryRoot, "examples", "policy", "barc-policy.yaml");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private static PolicyLoadResult Load(string yaml) => CentralPolicyLoader.LoadText(yaml, TestSource, "/ops");

    private static ConfigurationDiagnostic SingleError(PolicyLoadResult result, string code)
    {
        Assert.False(result.IsValid, "Expected the policy to be invalid.");
        return Assert.Single(result.Diagnostics, d => d.Code == code && d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void The_built_in_policy_is_conservative()
    {
        var policy = CentralPolicy.BuiltIn;
        Assert.Equal(PolicySourceKind.BuiltIn, policy.Source.Kind);
        Assert.Empty(policy.Providers);           // nothing can spend money
        Assert.Empty(policy.AllowedHosts);        // no network
        Assert.False(policy.Autonomy.AllowExecution);
        Assert.False(policy.Autonomy.AllowPullRequests);
        Assert.Null(policy.Autonomy.MaxAutoAuthorize);
        Assert.Null(policy.PriceTablePath);
        Assert.Empty(policy.Repositories);
        Assert.StartsWith("sha256:", policy.ContentHash, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_example_policy_is_valid_and_fully_bound()
    {
        var result = await CentralPolicyLoader.LoadAsync(new PolicySource(PolicySourceKind.CommandLine, ExamplePath), repositoryRoot: null, Token);
        Assert.True(result.IsValid, string.Join("; ", result.Diagnostics.Select(d => $"{d.Code} {d.Path} {d.Message}")));
        var policy = result.Policy!;
        Assert.Equal("example-org", policy.OrganizationId);
        Assert.Equal(RiskLevel.Low, policy.Autonomy.MaxAutoAuthorize);
        var anthropic = policy.Providers[0];
        Assert.Equal(("anthropic", ProviderKind.DirectApi, BillingModel.ApiUsage, "ANTHROPIC_API_KEY"), (anthropic.Id, anthropic.Kind, anthropic.Billing, anthropic.CredentialEnvironmentVariable));
        Assert.Equal([ModelTier.Standard, ModelTier.Frontier], anthropic.Models[1].Tiers);
        Assert.Equal(Path.Combine(Path.GetDirectoryName(ExamplePath)!, "prices.yaml"), policy.PriceTablePath);
        Assert.Equal(300m, policy.Budget.Limits.Monthly!.Value.Amount);
        Assert.Equal(["api.nuget.org", "registry.npmjs.org"], policy.AllowedHosts);
        var payments = Assert.Single(policy.Repositories);
        Assert.Equal(50m, payments.Limits!.Monthly!.Value.Amount);
        Assert.Equal((null, true, false), (payments.Autonomy!.MaxAutoAuthorize, payments.Autonomy.RestrictMaxAutoAuthorize, payments.Autonomy.AllowPullRequests));
    }

    [Fact]
    public async Task The_example_policy_conforms_to_the_json_schema()
    {
        var yaml = await File.ReadAllTextAsync(ExamplePath, Token);
        Assert.True(Schema.Value.Evaluate(YamlJson.ToElement(yaml)).IsValid);
    }

    public static TheoryData<string> InvalidPolicies() =>
    [
        "organization: { id: x }\n",
        "schema_version: 2\n",
        "schema_version: 1\nextra: true\n",
        "schema_version: 1\nautonomy: { max_auto_authorize: high }\n",
        "schema_version: 1\nproviders:\n  - { id: a, kind: direct-api, billing: api-usage, credential: { env: lower_case } }\n",
        "schema_version: 1\nproviders:\n  - { id: a, kind: direct-api, billing: api-usage, models: [{ id: m, tiers: [premium] }] }\n",
        "schema_version: 1\nnetwork: { allowed_hosts: [\"https://api.example.com\"] }\n",
        "schema_version: 1\nbudget: { limits: { daily: -1 } }\n",
        "schema_version: 1\norganization: { budget: { limits: { monthly: 10 } } }\n",
        "schema_version: 1\norganization: { id: org, budget: { limits: { per_run: 1 } } }\n",
        "schema_version: 1\nproviders:\n  - { id: a, kind: direct-api, billing: api-usage, budget: { limits: { monthly: -5 } } }\n",
        "schema_version: 1\nproviders:\n  - { id: a, kind: direct-api, billing: api-usage, budget: { limits: { per_task: 1 } } }\n",
    ];

    [Theory]
    [MemberData(nameof(InvalidPolicies))]
    public void Schema_and_validator_agree_on_invalid_policies(string yaml)
    {
        Assert.False(Load(yaml).IsValid, "validator accepted the policy");
        Assert.False(Schema.Value.Evaluate(YamlJson.ToElement(yaml)).IsValid, "schema accepted the policy");
    }

    [Fact]
    public void Unknown_keys_are_rejected() =>
        SingleError(Load("schema_version: 1\nautonomy: { allow_merging: true }\n"), DiagnosticCodes.SchemaMismatch);

    [Fact]
    public void Duplicate_provider_ids_are_rejected() =>
        SingleError(Load("schema_version: 1\nproviders:\n  - { id: a, kind: direct-api, billing: api-usage }\n  - { id: a, kind: coding-cli, billing: subscription }\n"), DiagnosticCodes.PolicyDuplicateIdentifier);

    [Fact]
    public void Unknown_tiers_are_rejected()
    {
        var error = SingleError(Load("schema_version: 1\nproviders:\n  - { id: a, kind: direct-api, billing: api-usage, models: [{ id: m, tiers: [standard, premium] }] }\n"), DiagnosticCodes.PolicyInvalidEnumValue);
        Assert.Equal("providers[0].models[0].tiers[1]", error.Path);
    }

    [Fact]
    public void Model_ids_are_opaque()
    {
        var result = Load("schema_version: 1\nproviders:\n  - { id: a, kind: direct-api, billing: api-usage, models: [{ id: 'vendor/any-model:2027@preview', tiers: [economy] }] }\n");
        Assert.True(result.IsValid);
        Assert.Equal("vendor/any-model:2027@preview", result.Policy!.Providers[0].Models[0].Id);
    }

    [Theory]
    [InlineData("credential: 'sk-ant-api03-AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA'", DiagnosticCodes.PossibleSecret)]
    [InlineData("credential: { env: ANTHROPIC_API_KEY, value: hunter2 }", DiagnosticCodes.SchemaMismatch)]
    [InlineData("credential: { value: hunter2 }", DiagnosticCodes.SchemaMismatch)]
    [InlineData("credential: plain-text-password", DiagnosticCodes.SchemaMismatch)]
    [InlineData("credential: { env: 'sk-ant-api03-AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA' }", DiagnosticCodes.PossibleSecret)]
    public void Literal_credentials_are_rejected(string credential, string code) =>
        Assert.Contains(Load($"schema_version: 1\nproviders:\n  - id: a\n    kind: direct-api\n    billing: api-usage\n    {credential}\n").Diagnostics, d => d.Code == code);

    [Fact]
    public void Secrets_are_rejected_anywhere_in_the_file() =>
        SingleError(Load("schema_version: 1\norganization: { id: 'ghp_AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA' }\n"), DiagnosticCodes.PossibleSecret);

    [Fact]
    public void Credential_messages_never_echo_values()
    {
        var error = SingleError(Load("schema_version: 1\nproviders:\n  - { id: a, kind: direct-api, billing: api-usage, credential: { env: 'not a name' } }\n"), DiagnosticCodes.PolicyInvalidCredentialReference);
        Assert.DoesNotContain("not a name", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("https://api.example.com")]
    [InlineData("*.example.com")]
    [InlineData("API.example.com")]
    [InlineData("api.example.com:443")]
    [InlineData("localhost")]
    [InlineData("10.0.0.1/24")]
    public void Hosts_must_be_exact_lowercase_names(string host) =>
        SingleError(Load($"schema_version: 1\nnetwork: {{ allowed_hosts: [\"{host}\"] }}\n"), DiagnosticCodes.PolicyInvalidHost);

    [Fact]
    public void Automatic_authorization_is_capped_at_medium() =>
        SingleError(Load("schema_version: 1\nautonomy: { max_auto_authorize: critical }\n"), DiagnosticCodes.PolicyAutonomyCeiling);

    [Theory]
    [InlineData("budget: { limits: { monthly: 400 } }", "repositories[0].budget.limits.monthly")]
    [InlineData("autonomy: { max_auto_authorize: medium }", "repositories[0].autonomy.max_auto_authorize")]
    [InlineData("autonomy: { allow_execution: true }", "repositories[0].autonomy.allow_execution")]
    [InlineData("autonomy: { allow_pull_requests: true }", "repositories[0].autonomy.allow_pull_requests")]
    public void Repository_overrides_can_only_narrow(string body, string path)
    {
        var yaml = $"schema_version: 1\nautonomy: {{ max_auto_authorize: low }}\nbudget: {{ limits: {{ monthly: 300 }} }}\nrepositories:\n  - {{ match: 'org/*', {body} }}\n";
        Assert.Equal(path, SingleError(Load(yaml), DiagnosticCodes.PolicyOverrideWidens).Path);
    }

    [Fact]
    public void Repository_patterns_use_path_pattern_syntax() =>
        SingleError(Load("schema_version: 1\nrepositories:\n  - { match: 'org/{a,b}' }\n"), DiagnosticCodes.PolicyInvalidPattern);

    [Fact]
    public void Budget_limits_must_nest() =>
        SingleError(Load("schema_version: 1\nbudget: { limits: { per_run: 20, daily: 10 } }\n"), DiagnosticCodes.PolicyInvalidBudget);

    // ---- provider and organization totals (additive v1 keys) ------------------------------------------------------

    [Fact]
    public async Task The_example_policy_defines_provider_and_organization_totals()
    {
        var policy = (await CentralPolicyLoader.LoadAsync(new PolicySource(PolicySourceKind.CommandLine, ExamplePath), repositoryRoot: null, Token)).Policy!;
        Assert.Equal((100m, 1000m), (policy.OrganizationLimits.Daily!.Value.Amount, policy.OrganizationLimits.Monthly!.Value.Amount));
        Assert.Equal("USD", policy.OrganizationLimits.Monthly.Value.Currency);
        Assert.Equal((null, 600m), (policy.Providers[0].Limits.Daily, policy.Providers[0].Limits.Monthly!.Value.Amount));
        Assert.False(policy.Providers[1].Limits.IsSet);
    }

    [Fact]
    public void Totals_are_unset_unless_configured()
    {
        var policy = Load("schema_version: 1\norganization: { id: org }\nproviders:\n  - { id: a, kind: direct-api, billing: api-usage }\n").Policy!;
        Assert.False(policy.OrganizationLimits.IsSet);
        Assert.False(policy.Providers[0].Limits.IsSet);
        Assert.False(CentralPolicy.BuiltIn.OrganizationLimits.IsSet);
    }

    [Fact]
    public void An_organization_total_requires_an_organization_id() =>
        Assert.Equal("organization.id", SingleError(Load("schema_version: 1\norganization: { budget: { limits: { monthly: 10 } } }\n"), DiagnosticCodes.PolicyRequiredValueMissing).Path);

    [Theory]
    [InlineData("organization: { id: org, budget: { limits: { daily: 20, monthly: 10 } } }\n", "organization.budget.limits.daily")]
    [InlineData("organization: { id: org, budget: { limits: { monthly: -1 } } }\n", "organization.budget.limits.monthly")]
    [InlineData("providers:\n  - { id: a, kind: direct-api, billing: api-usage, budget: { limits: { daily: 20, monthly: 10 } } }\n", "providers[0].budget.limits.daily")]
    public void Totals_must_be_non_negative_and_nest(string body, string path) =>
        Assert.Equal(path, SingleError(Load("schema_version: 1\n" + body), DiagnosticCodes.PolicyInvalidBudget).Path);

    [Theory]
    [InlineData("providers:\n  - { id: a, kind: direct-api, billing: api-usage, budget: { limits: { monthly: 1001 } } }\n", "providers[0].budget.limits.monthly")]
    [InlineData("providers:\n  - { id: a, kind: direct-api, billing: api-usage, budget: { limits: { daily: 101 } } }\n", "providers[0].budget.limits.daily")]
    [InlineData("budget: { limits: { daily: 150 } }\n", "budget.limits.daily")]
    [InlineData("repositories:\n  - { match: 'org/*', budget: { limits: { monthly: 2000 } } }\n", "repositories[0].budget.limits.monthly")]
    public void Limits_may_not_exceed_the_organization_total(string body, string path) =>
        Assert.Equal(path, SingleError(Load("schema_version: 1\norganization: { id: org, budget: { limits: { daily: 100, monthly: 1000 } } }\n" + body), DiagnosticCodes.PolicyBudgetExceedsOrganization).Path);

    [Fact]
    public void Limits_equal_to_the_organization_total_are_valid() =>
        Assert.True(Load("schema_version: 1\norganization: { id: org, budget: { limits: { monthly: 1000 } } }\nbudget: { limits: { monthly: 1000 } }\nproviders:\n  - { id: a, kind: direct-api, billing: api-usage, budget: { limits: { monthly: 1000 } } }\n").IsValid);

    [Fact]
    public void The_content_hash_of_a_policy_without_totals_is_unchanged_by_the_new_keys()
    {
        // Computed before provider and organization totals existed: audit records stay comparable across the upgrade.
        var policy = Load("""
            schema_version: 1
            organization: { id: example-org }
            providers:
              - { id: anthropic, kind: direct-api, billing: api-usage, credential: { env: ANTHROPIC_API_KEY }, models: [{ id: m, tiers: [standard] }] }
            budget: { currency: USD, limits: { per_run: 10, daily: 25, monthly: 300 } }
            repositories:
              - { match: "example-org/payments-*", budget: { limits: { monthly: 50 } } }
            """).Policy!;
        Assert.Equal("sha256:385d9442a70dca66b00ef401a30e6bac9cc005806f1359ef8f70cc76699939a1", policy.ContentHash);
    }

    [Theory]
    [InlineData("organization: { id: org, budget: { limits: { monthly: 1000 } } }\nproviders:\n  - { id: a, kind: direct-api, billing: api-usage }\n")]
    [InlineData("organization: { id: org }\nproviders:\n  - { id: a, kind: direct-api, billing: api-usage, budget: { limits: { monthly: 1000 } } }\n")]
    public void Totals_are_part_of_the_content_hash(string body)
    {
        const string Base = "organization: { id: org }\nproviders:\n  - { id: a, kind: direct-api, billing: api-usage }\n";
        var without = Load("schema_version: 1\n" + Base).Policy!;
        var with = Load("schema_version: 1\n" + body).Policy!;
        var respelled = Load("schema_version: 1\n" + body.Replace("1000", "1000.00", StringComparison.Ordinal)).Policy!;
        Assert.NotEqual(without.ContentHash, with.ContentHash);
        Assert.Equal(with.ContentHash, respelled.ContentHash);
    }

    [Fact]
    public void Organization_and_provider_totals_hash_differently() =>
        Assert.NotEqual(
            Load("schema_version: 1\norganization: { id: org, budget: { limits: { monthly: 5 } } }\nproviders:\n  - { id: a, kind: direct-api, billing: api-usage }\n").Policy!.ContentHash,
            Load("schema_version: 1\norganization: { id: org }\nproviders:\n  - { id: a, kind: direct-api, billing: api-usage, budget: { limits: { monthly: 5 } } }\n").Policy!.ContentHash);

    [Fact]
    public void Missing_sections_default_to_the_conservative_values()
    {
        var policy = Load("schema_version: 1\n").Policy!;
        Assert.Equal((null, false, false), (policy.Autonomy.MaxAutoAuthorize, policy.Autonomy.AllowExecution, policy.Autonomy.AllowPullRequests));
        Assert.Empty(policy.Providers);
        Assert.Equal(CentralPolicy.BuiltIn.ContentHash, policy.ContentHash);   // same content as the built-in policy
    }

    [Fact]
    public void The_content_hash_ignores_comments_and_formatting_but_not_values()
    {
        var compact = Load("schema_version: 1\nbudget: { currency: EUR, limits: { monthly: 100 } }\nnetwork: { allowed_hosts: [a.example.com] }\n").Policy!;
        var spaced = Load("""
            # comment
            schema_version: 1
            network:
              allowed_hosts:
                - a.example.com     # trailing comment
            budget:
              limits:
                monthly: 100.0
              currency: EUR
            """).Policy!;
        var changed = Load("schema_version: 1\nbudget: { currency: EUR, limits: { monthly: 101 } }\nnetwork: { allowed_hosts: [a.example.com] }\n").Policy!;

        Assert.Equal(compact.ContentHash, spaced.ContentHash);
        Assert.NotEqual(compact.ContentHash, changed.ContentHash);
    }

    [Fact]
    public void The_content_hash_does_not_depend_on_where_the_policy_is_stored()
    {
        const string Yaml = "schema_version: 1\nprice_table: ./prices.yaml\n";
        var here = CentralPolicyLoader.LoadText(Yaml, TestSource, Path.Combine(_directory, "a")).Policy!;
        var there = CentralPolicyLoader.LoadText(Yaml, TestSource, Path.Combine(_directory, "elsewhere", "b")).Policy!;
        Assert.NotEqual(here.PriceTablePath, there.PriceTablePath);
        Assert.Equal("./prices.yaml", here.PriceTableReference);
        Assert.Equal(here.ContentHash, there.ContentHash);
    }

    [Fact]
    public void A_relative_base_directory_is_qualified_instead_of_failing()
    {
        var policy = CentralPolicyLoader.LoadText("schema_version: 1\nprice_table: prices.yaml\n", TestSource, "relative/dir").Policy!;
        Assert.True(Path.IsPathFullyQualified(policy.PriceTablePath!));
    }

    [Fact]
    public void Sources_follow_the_documented_precedence()
    {
        Assert.Equal(new PolicySource(PolicySourceKind.CommandLine, Path.Combine(_directory, "cli.yaml")), CentralPolicyLoader.ResolveSource("cli.yaml", "env.yaml", _directory));
        Assert.Equal(new PolicySource(PolicySourceKind.Environment, Path.Combine(_directory, "env.yaml")), CentralPolicyLoader.ResolveSource(null, "env.yaml", _directory));
        Assert.Equal(PolicySource.BuiltIn, CentralPolicyLoader.ResolveSource(null, null, _directory));
        Assert.Equal(PolicySource.BuiltIn, CentralPolicyLoader.ResolveSource(" ", "", _directory));
    }

    [Fact]
    public void There_is_no_implicit_lookup()
    {
        // A conventionally named policy in the working directory (or repository) is never picked up.
        File.WriteAllText(Path.Combine(_directory, CentralPolicyLoader.ConventionalFileName), "schema_version: 1\nautonomy: { allow_execution: true }\n");
        Assert.Equal(PolicySource.BuiltIn, CentralPolicyLoader.ResolveSource(null, null, _directory));
    }

    [Fact]
    public async Task A_policy_inside_the_analyzed_repository_is_rejected()
    {
        var repository = Directory.CreateDirectory(Path.Combine(_directory, "repo")).FullName;
        var inside = Path.Combine(repository, ".barc", "barc-policy.yaml");
        Directory.CreateDirectory(Path.GetDirectoryName(inside)!);
        await File.WriteAllTextAsync(inside, "schema_version: 1\n", Token);

        var result = await CentralPolicyLoader.LoadAsync(new PolicySource(PolicySourceKind.CommandLine, inside), repository, Token);
        SingleError(result, DiagnosticCodes.PolicyInsideRepository);
    }

    [Fact]
    public async Task A_symlink_cannot_hide_that_the_policy_is_inside_the_repository()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Creating symbolic links needs extra privileges on Windows.");
        var repository = Directory.CreateDirectory(Path.Combine(_directory, "repo")).FullName;
        var target = Path.Combine(repository, "policy.yaml");
        await File.WriteAllTextAsync(target, "schema_version: 1\n", Token);
        var link = Path.Combine(_directory, "ops-policy.yaml");
        File.CreateSymbolicLink(link, target);

        var result = await CentralPolicyLoader.LoadAsync(new PolicySource(PolicySourceKind.Environment, link), repository, Token);
        SingleError(result, DiagnosticCodes.PolicyInsideRepository);
    }

    [Fact]
    public async Task Missing_policy_files_are_unreadable_not_silently_built_in()
    {
        var result = await CentralPolicyLoader.LoadAsync(new PolicySource(PolicySourceKind.Environment, Path.Combine(_directory, "absent.yaml")), null, Token);
        SingleError(result, DiagnosticCodes.SourceUnreadable);
    }
}
