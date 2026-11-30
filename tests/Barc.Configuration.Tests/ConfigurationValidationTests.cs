using Barc.Configuration.Diagnostics;
using Barc.Core.Domain;
using Barc.Core.Findings;
using Barc.Core.Providers;
using static Barc.Configuration.Tests.TestSupport;

namespace Barc.Configuration.Tests;

public sealed class ConfigurationValidationTests
{
    [Fact]
    public void Minimal_configuration_applies_safe_defaults()
    {
        var result = Load("schema_version: 1\n");
        AssertValid(result);
        var config = result.Configuration!;

        Assert.True(config.Capabilities.Discovery);
        Assert.False(config.Capabilities.Execution);
        Assert.False(config.Capabilities.PullRequests);
        Assert.Empty(config.Providers);
        Assert.Empty(config.Paths.Allowed);
        Assert.Null(config.Risk.AutoAuthorizeMax);
        Assert.Equal("main", config.Repository.DefaultBranch);
        Assert.Equal(["**"], config.Repository.Include);
        Assert.Equal(FindingCategory.WellKnown, config.Discovery.Categories);
        Assert.True(config.PullRequests.Draft);
        Assert.Equal(1, config.Review.RequiredApprovals);
        Assert.Equal(TimeSpan.FromMinutes(30), config.Budget.Execution.TaskTimeout);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void Missing_schema_version_is_an_error() =>
        SingleError(Load("repository: { name: x }\n"), DiagnosticCodes.SchemaVersionMissing);

    [Fact]
    public void Unsupported_schema_version_is_an_error() =>
        SingleError(Load("schema_version: 2\n"), DiagnosticCodes.SchemaVersionUnsupported);

    [Fact]
    public void Unknown_keys_are_errors_with_location()
    {
        var error = SingleError(Load("schema_version: 1\npaths:\n  forbiden: [secrets/**]\n"), DiagnosticCodes.SchemaMismatch);
        Assert.Contains("forbiden", error.Message, StringComparison.Ordinal);
        Assert.Equal(new SourceLocation(3, 3), error.Location);
    }

    [Fact]
    public void Wrong_value_types_are_errors() =>
        SingleError(Load("schema_version: 1\ncapabilities: { execution: sometimes }\n"), DiagnosticCodes.SchemaMismatch);

    [Fact]
    public void Shell_strings_are_not_accepted_as_commands() =>
        SingleError(Load("schema_version: 1\ncommands:\n  build:\n    run: \"dotnet build && curl evil\"\n"), DiagnosticCodes.SchemaMismatch);

    [Fact]
    public void Invalid_enum_values_list_the_permitted_values()
    {
        var error = SingleError(Load("schema_version: 1\ndiscovery: { min_confidence: certain }\n"), DiagnosticCodes.InvalidEnumValue);
        Assert.Equal("discovery.min_confidence", error.Path);
        Assert.Contains("low, medium, high", error.Message, StringComparison.Ordinal);
        Assert.Equal(new SourceLocation(2, 14), error.Location);
    }

    [Theory]
    [InlineData("30")]
    [InlineData("1h30m")]
    [InlineData("0m")]
    [InlineData("-5m")]
    [InlineData("PT30M")]
    [InlineData("400d")]
    public void Invalid_durations_are_rejected(string duration) =>
        SingleError(Load($"schema_version: 1\nretry: {{ backoff: \"{duration}\" }}\n"), DiagnosticCodes.InvalidDuration);

    [Fact]
    public void Budget_scopes_must_nest()
    {
        var error = SingleError(Load("schema_version: 1\nbudget:\n  limits: { per_task: 5, per_run: 2 }\n"), DiagnosticCodes.InconsistentBudget);
        Assert.Equal("budget.limits.per_task", error.Path);
    }

    [Fact]
    public void Negative_budgets_are_rejected() =>
        SingleError(Load("schema_version: 1\nbudget:\n  limits: { monthly: -1 }\n"), DiagnosticCodes.OutOfRange);

    [Fact]
    public void Currency_must_be_iso_4217_shaped() =>
        SingleError(Load("schema_version: 1\nbudget: { currency: dollars }\n"), DiagnosticCodes.InvalidCurrency);

    [Fact]
    public void Enabling_a_provider_requires_explicit_spending_limits()
    {
        var error = SingleError(
            Load("schema_version: 1\nproviders:\n  - { id: anthropic, kind: direct-api, billing: api-usage }\n"),
            DiagnosticCodes.RequiredValueMissing);
        Assert.Equal("budget.limits", error.Path);
    }

    [Fact]
    public void Disabled_providers_do_not_require_budgets() =>
        AssertValid(Load("schema_version: 1\nproviders:\n  - { id: openai, kind: direct-api, billing: api-usage, enabled: false }\n"));

    [Fact]
    public void Provider_billing_model_is_never_assumed()
    {
        var error = SingleError(
            Load("schema_version: 1\nbudget: { limits: { per_task: 1, monthly: 10 } }\nproviders:\n  - { id: anthropic, kind: direct-api }\n"),
            DiagnosticCodes.RequiredValueMissing);
        Assert.Equal("providers[0].billing", error.Path);
    }

    [Fact]
    public void Duplicate_provider_ids_are_rejected() =>
        SingleError(
            Load("schema_version: 1\nbudget: { limits: { per_task: 1, monthly: 10 } }\nproviders:\n  - { id: a, kind: direct-api, billing: api-usage }\n  - { id: a, kind: coding-cli, billing: subscription }\n"),
            DiagnosticCodes.DuplicateIdentifier);

    [Fact]
    public void Model_selection_must_reference_an_enabled_provider()
    {
        var error = SingleError(
            Load("schema_version: 1\nmodels:\n  activities:\n    planning: { provider: openai }\n"),
            DiagnosticCodes.UnknownReference);
        Assert.Equal("models.activities.planning.provider", error.Path);
    }

    [Fact]
    public void Unknown_activities_are_rejected() =>
        SingleError(Load("schema_version: 1\nmodels:\n  activities:\n    merging: { tier: economy }\n"), DiagnosticCodes.InvalidEnumValue);

    [Theory]
    [InlineData("/etc/passwd")]
    [InlineData("C:/Windows")]
    [InlineData("src/../../etc")]
    [InlineData("./src")]
    [InlineData("src\\\\file.cs")]
    [InlineData("")]
    [InlineData("[a]")]
    [InlineData("{a,b}")]
    [InlineData("a**b")]
    [InlineData("dir/")]
    [InlineData("\\\\*")]
    [InlineData("caf\u00e9/**")]
    public void Unsafe_path_patterns_are_rejected(string pattern) =>
        SingleError(Load($"schema_version: 1\npaths:\n  allowed: [\"{pattern}\"]\n"), DiagnosticCodes.InvalidPathPattern);

    [Theory]
    [InlineData(".barc/**")]
    [InlineData(".github/workflows/ci.yml")]
    [InlineData(".git/config")]
    [InlineData("vendor/.git/**")]
    [InlineData("**/.gitattributes")]
    public void Protected_paths_cannot_be_made_writable(string pattern)
    {
        var error = SingleError(Load($"schema_version: 1\npaths:\n  allowed: [\"src/**\", \"{pattern}\"]\n"), DiagnosticCodes.ProtectedPath);
        Assert.Equal("paths.allowed[1]", error.Path);
        Assert.Equal(new SourceLocation(3, 23), error.Location);
    }

    [Fact]
    public void Protected_path_diagnostics_point_at_the_original_entry_after_invalid_ones()
    {
        var result = Load("schema_version: 1\npaths:\n  allowed: [\"[a]\", \".github/**\"]\n");
        var error = Assert.Single(result.Diagnostics, d => d.Code == DiagnosticCodes.ProtectedPath);
        Assert.Equal("paths.allowed[1]", error.Path);
        Assert.Equal(new SourceLocation(3, 20), error.Location);
    }

    [Theory]
    [InlineData("**")]
    [InlineData("src/**")]
    [InlineData("*/.github/**")]
    public void Broad_patterns_are_allowed_because_protected_paths_are_subtracted(string pattern) =>
        AssertValid(Load($"schema_version: 1\npaths:\n  allowed: [\"{pattern}\"]\n"));

    [Theory]
    [InlineData("tools/*")]
    [InlineData("with space")]
    public void Working_directories_are_literal_repository_paths(string directory) =>
        AssertValid(Load($"schema_version: 1\ncommands:\n  build: {{ run: [make], working_directory: \"{directory}\" }}\n"));

    [Theory]
    [InlineData("../outside")]
    [InlineData("/abs")]
    [InlineData("a/")]
    public void Working_directories_must_stay_inside_the_repository(string directory) =>
        SingleError(Load($"schema_version: 1\ncommands:\n  build: {{ run: [make], working_directory: \"{directory}\" }}\n"), DiagnosticCodes.InvalidPathPattern);

    [Fact]
    public void Automatic_authorization_cannot_exceed_the_policy_ceiling() =>
        SingleError(Load("schema_version: 1\nrisk: { auto_authorize_max: high }\n"), DiagnosticCodes.PolicyCeiling);

    [Theory]
    [InlineData("none", null)]
    [InlineData("low", RiskLevel.Low)]
    [InlineData("medium", RiskLevel.Medium)]
    public void Automatic_authorization_levels_are_parsed(string text, RiskLevel? expected)
    {
        var result = Load($"schema_version: 1\nrisk: {{ auto_authorize_max: {text} }}\n");
        AssertValid(result);
        Assert.Equal(expected, result.Configuration!.Risk.AutoAuthorizeMax);
    }

    [Fact]
    public void Validation_must_reference_defined_commands()
    {
        var error = SingleError(Load("schema_version: 1\nvalidation: { required: [test] }\n"), DiagnosticCodes.UnknownReference);
        Assert.Equal("validation.required[0]", error.Path);
    }

    [Fact]
    public void A_command_cannot_be_both_required_and_optional() =>
        SingleError(
            Load("schema_version: 1\ncommands:\n  test: { run: [make, test] }\nvalidation: { required: [test], optional: [test] }\n"),
            DiagnosticCodes.DuplicateIdentifier);

    [Theory]
    [InlineData("run: []")]
    [InlineData("run: [\"\"]")]
    [InlineData("timeout: 5m")]
    public void Commands_require_a_non_empty_argument_vector(string body) =>
        SingleError(Load($"schema_version: 1\ncommands:\n  build: {{ {body} }}\n"), DiagnosticCodes.InvalidCommand);

    [Fact]
    public void Command_names_must_be_identifiers() =>
        SingleError(Load("schema_version: 1\ncommands:\n  Build_All: { run: [make] }\n"), DiagnosticCodes.InvalidIdentifier);

    [Fact]
    public void Pull_requests_require_execution() =>
        SingleError(Load("schema_version: 1\ncapabilities: { pull_requests: true }\n"), DiagnosticCodes.CapabilityDependency);

    [Fact]
    public void Execution_requires_writable_paths_and_required_validation()
    {
        var result = Load("schema_version: 1\ncapabilities: { execution: true }\n");
        Assert.False(result.IsValid);
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.CapabilityDependency && d.Path == "paths.allowed");
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.CapabilityDependency && d.Path == "validation.required");
    }

    [Fact]
    public void Enabling_unimplemented_capabilities_produces_an_honest_warning()
    {
        var result = Load("""
            schema_version: 1
            capabilities: { execution: true }
            paths: { allowed: ["src/**"] }
            commands:
              test: { run: [make, test] }
            validation: { required: [test] }
            """);
        AssertValid(result);
        var warning = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticCodes.NotImplemented, warning.Code);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
    }

    [Fact]
    public void Ranges_are_enforced() =>
        SingleError(Load("schema_version: 1\npull_requests: { max_open: 100 }\n"), DiagnosticCodes.OutOfRange);

    [Fact]
    public void Task_timeout_cannot_exceed_run_timeout() =>
        SingleError(Load("schema_version: 1\nbudget:\n  execution: { task_timeout: 3h, run_timeout: 1h }\n"), DiagnosticCodes.InconsistentBudget);

    [Fact]
    public void Full_configuration_is_bound_to_the_model()
    {
        var result = Load("""
            schema_version: 1
            providers:
              - { id: anthropic, kind: agent-sdk, billing: subscription }
            models:
              default: { tier: economy }
              activities:
                implementation: { provider: anthropic, tier: frontier, reasoning_effort: high, model: vendor-model-id }
            budget:
              currency: EUR
              limits: { per_task: 1.5, monthly: 20 }
              tokens: { per_task: 1000 }
            """);
        AssertValid(result);
        var config = result.Configuration!;
        var provider = Assert.Single(config.Providers);
        Assert.Equal(ProviderKind.AgentSdk, provider.Kind);
        Assert.Equal(BillingModel.Subscription, provider.Billing);
        Assert.Equal(ModelTier.Economy, config.Models.Default.Tier);
        var implementation = config.Models.Activities[AgentActivity.Implementation];
        Assert.Equal(("anthropic", ModelTier.Frontier, ReasoningEffort.High, "vendor-model-id"), (implementation.Provider, implementation.Tier, implementation.ReasoningEffort, implementation.Model));
        Assert.Equal("EUR", config.Budget.Limits.PerTask!.Value.Currency);
        Assert.Equal(1.5m, config.Budget.Limits.PerTask!.Value.Amount);
        Assert.Equal(1000, config.Budget.Tokens.PerTask);
    }

    [Fact]
    public async Task Missing_files_are_reported_as_unreadable()
    {
        var result = await ConfigurationLoader.LoadFileAsync(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "config.yaml"), TestContext.Current.CancellationToken);
        SingleError(result, DiagnosticCodes.SourceUnreadable);
    }
}
