using System.Text.RegularExpressions;
using Barc.Configuration.Diagnostics;
using Barc.Configuration.Model;
using Barc.Configuration.Yaml;
using Barc.Core.Budget;
using Barc.Core.Domain;
using Barc.Core.Findings;
using Barc.Core.Paths;
using Barc.Core.Providers;
using Barc.Core.Text;

namespace Barc.Configuration.Validation;

/// <summary>
/// Semantic validation of a deserialized configuration and construction of the immutable model with defaults.
/// </summary>
/// <remarks>
/// The validator is deliberately strict and fail-closed: a value that is ambiguous or unsafe is an error,
/// never silently corrected. Every rule maps to a stable diagnostic code (see <see cref="DiagnosticCodes"/>).
/// </remarks>
internal sealed partial class ConfigurationValidator(DiagnosticBag diagnostics)
{
    /// <summary>Schema versions this BARC version understands.</summary>
    public static readonly IReadOnlySet<int> SupportedSchemaVersions = new HashSet<int> { 1 };

    /// <summary>Repository configuration may never allow policy to authorize more than this risk without a human.</summary>
    public const RiskLevel AutoAuthorizeCeiling = RiskLevel.Medium;

    public BarcConfiguration? Validate(RawConfiguration raw)
    {
        if (raw.SchemaVersion is not { } version)
        {
            diagnostics.Error(DiagnosticCodes.SchemaVersionMissing, "schema_version", "The 'schema_version' key is required. Use 'schema_version: 1'.");
            return null;
        }

        if (!SupportedSchemaVersions.Contains(version))
        {
            diagnostics.Error(
                DiagnosticCodes.SchemaVersionUnsupported,
                "schema_version",
                $"Schema version {version} is not supported by this BARC version (supported: {string.Join(", ", SupportedSchemaVersions)}).");
            return null;
        }

        var commands = Commands(raw.Commands);
        var providers = Providers(raw.Providers);
        var configuration = new BarcConfiguration
        {
            SchemaVersion = version,
            Repository = Repository(raw.Repository),
            Capabilities = Capabilities(raw.Capabilities),
            Discovery = Discovery(raw.Discovery),
            Triggers = Triggers(raw.Triggers),
            Providers = providers,
            Models = Models(raw.Models, providers),
            Budget = Budget(raw.Budget),
            Risk = Risk(raw.Risk),
            Paths = Paths(raw.Paths),
            Commands = commands,
            Validation = Validation(raw.Validation, commands),
            PullRequests = PullRequests(raw.PullRequests),
            Review = Review(raw.Review),
            Retry = Retry(raw.Retry),
            Logging = Logging(raw.Logging),
        };

        CrossChecks(configuration);
        return diagnostics.HasErrors ? null : configuration;
    }

    private RepositorySettings Repository(RawRepository? raw)
    {
        var branch = raw?.DefaultBranch ?? "main";
        if (!BranchName().IsMatch(branch) || branch.Contains("..", StringComparison.Ordinal))
        {
            diagnostics.Error(DiagnosticCodes.InvalidIdentifier, "repository.default_branch", $"'{branch}' is not a valid branch name.");
        }

        return new RepositorySettings(
            raw?.Name,
            branch,
            PatternList(raw?.Include, "repository.include") is { Count: > 0 } include ? include : ["**"],
            PatternList(raw?.Exclude, "repository.exclude"));
    }

    private static CapabilitySettings Capabilities(RawCapabilities? raw) =>
        new(raw?.Discovery ?? true, raw?.Execution ?? false, raw?.PullRequests ?? false);

    private DiscoverySettings Discovery(RawDiscovery? raw)
    {
        List<FindingCategory> categories = [];
        if (raw?.Categories is null)
        {
            categories.AddRange(FindingCategory.WellKnown);
        }
        else
        {
            for (var i = 0; i < raw.Categories.Count; i++)
            {
                var value = raw.Categories[i];
                if (FindingCategory.IsValid(value))
                {
                    categories.Add(new FindingCategory(value));
                }
                else
                {
                    diagnostics.Error(DiagnosticCodes.InvalidIdentifier, $"discovery.categories[{i}]", $"'{value}' is not a valid category. Use lowercase kebab-case.");
                }
            }
        }

        return new DiscoverySettings(
            categories,
            Range(raw?.MaxFindingsPerRun, 25, 1, 500, "discovery.max_findings_per_run"),
            Enum(raw?.MinConfidence, ConfidenceLevel.Medium, "discovery.min_confidence"),
            Duration(raw?.RejectionCooldown, TimeSpan.FromDays(90), "discovery.rejection_cooldown"));
    }

    private TriggerSettings Triggers(RawTriggers? raw)
    {
        var events = new List<EventTrigger>();
        for (var i = 0; i < (raw?.Events?.Count ?? 0); i++)
        {
            var item = raw!.Events![i];
            var path = $"triggers.events[{i}]";
            if (item.Event is null || item.Action is null)
            {
                diagnostics.Error(DiagnosticCodes.RequiredValueMissing, path, "Event triggers require both 'event' and 'action'.");
                continue;
            }

            events.Add(new EventTrigger(Enum(item.Event, TriggerEvent.CiFailure, $"{path}.event"), Enum(item.Action, TriggerAction.Investigate, $"{path}.action")));
        }

        return new TriggerSettings(raw?.Manual ?? true, raw?.Schedule ?? false, events);
    }

    private List<ProviderSettings> Providers(List<RawProvider>? raw)
    {
        var result = new List<ProviderSettings>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < (raw?.Count ?? 0); i++)
        {
            var item = raw![i];
            var path = $"providers[{i}]";
            if (!Identifier(item.Id, $"{path}.id"))
            {
                continue;
            }

            if (!seen.Add(item.Id!))
            {
                diagnostics.Error(DiagnosticCodes.DuplicateIdentifier, $"{path}.id", $"Provider '{item.Id}' is defined more than once.");
            }

            if (item.Kind is null)
            {
                diagnostics.Error(DiagnosticCodes.RequiredValueMissing, $"{path}.kind", $"Provider '{item.Id}' requires 'kind' ({string.Join(", ", KebabCase.Names<ProviderKind>())}).");
            }

            if (item.Billing is null)
            {
                diagnostics.Error(DiagnosticCodes.RequiredValueMissing, $"{path}.billing", $"Provider '{item.Id}' requires 'billing' ({string.Join(", ", KebabCase.Names<BillingModel>())}). Billing models are never assumed.");
            }

            result.Add(new ProviderSettings(
                item.Id!,
                Enum(item.Kind, ProviderKind.DirectApi, $"{path}.kind"),
                item.Enabled ?? true,
                Enum(item.Billing, BillingModel.ApiUsage, $"{path}.billing")));
        }

        return result;
    }

    private ModelSettings Models(RawModels? raw, List<ProviderSettings> providers)
    {
        var defaultSelection = Selection(raw?.Default, "models.default", providers)
            ?? new ModelSelection(null, ModelTier.Standard, null, ReasoningEffort.Medium);

        var activities = new Dictionary<AgentActivity, ModelSelection>();
        foreach (var (name, selection) in raw?.Activities ?? [])
        {
            var path = $"models.activities.{name}";
            if (!KebabCase.TryParse<AgentActivity>(name, out var activity))
            {
                diagnostics.Error(DiagnosticCodes.InvalidEnumValue, path, $"'{name}' is not a known activity ({string.Join(", ", KebabCase.Names<AgentActivity>())}).");
                continue;
            }

            if (Selection(selection, path, providers) is { } parsed)
            {
                activities[activity] = parsed;
            }
        }

        return new ModelSettings(defaultSelection, activities);
    }

    private ModelSelection? Selection(RawModelSelection? raw, string path, List<ProviderSettings> providers)
    {
        if (raw is null)
        {
            return null;
        }

        if (raw.Provider is not null && !providers.Exists(p => p.Id == raw.Provider && p.Enabled))
        {
            diagnostics.Error(DiagnosticCodes.UnknownReference, $"{path}.provider", $"Provider '{raw.Provider}' is not defined or not enabled in 'providers'.");
        }

        if (raw.Model is not null && (raw.Model.Length is 0 or > 128 || raw.Model.Any(char.IsWhiteSpace)))
        {
            diagnostics.Error(DiagnosticCodes.InvalidIdentifier, $"{path}.model", "Model ids must be 1-128 characters without whitespace.");
        }

        return new ModelSelection(
            raw.Provider,
            Enum(raw.Tier, ModelTier.Standard, $"{path}.tier"),
            raw.Model,
            Enum(raw.ReasoningEffort, ReasoningEffort.Medium, $"{path}.reasoning_effort"));
    }

    private BudgetSettings Budget(RawBudget? raw)
    {
        var currency = raw?.Currency ?? "USD";
        if (!Money.IsValidCurrency(currency))
        {
            diagnostics.Error(DiagnosticCodes.InvalidCurrency, "budget.currency", $"'{currency}' is not a three-letter uppercase ISO 4217 currency code.");
            currency = "USD";
        }

        Money? Amount(decimal? value, string key)
        {
            if (value is null)
            {
                return null;
            }

            if (value < 0)
            {
                diagnostics.Error(DiagnosticCodes.OutOfRange, $"budget.limits.{key}", "Budget limits must not be negative.");
                return null;
            }

            return new Money(value.Value, currency);
        }

        var limits = new MoneyLimits(
            Amount(raw?.Limits?.PerTask, "per_task"),
            Amount(raw?.Limits?.PerRun, "per_run"),
            Amount(raw?.Limits?.Daily, "daily"),
            Amount(raw?.Limits?.Monthly, "monthly"));

        // Each narrower scope must fit inside every broader scope that is set.
        (Money? Value, string Key)[] ordered = [(limits.PerTask, "per_task"), (limits.PerRun, "per_run"), (limits.Daily, "daily"), (limits.Monthly, "monthly")];
        for (var narrow = 0; narrow < ordered.Length; narrow++)
        {
            for (var broad = narrow + 1; broad < ordered.Length; broad++)
            {
                if (ordered[narrow].Value is { } n && ordered[broad].Value is { } b && n.Amount > b.Amount)
                {
                    diagnostics.Error(
                        DiagnosticCodes.InconsistentBudget,
                        $"budget.limits.{ordered[narrow].Key}",
                        $"'{ordered[narrow].Key}' ({n}) exceeds '{ordered[broad].Key}' ({b}).");
                }
            }
        }

        long? Tokens(long? value, string key)
        {
            if (value is <= 0)
            {
                diagnostics.Error(DiagnosticCodes.OutOfRange, $"budget.tokens.{key}", "Token limits must be positive.");
                return null;
            }

            return value;
        }

        var tokens = new TokenLimits(Tokens(raw?.Tokens?.PerTask, "per_task"), Tokens(raw?.Tokens?.PerRun, "per_run"));
        if (tokens is { PerTask: { } tt, PerRun: { } tr } && tt > tr)
        {
            diagnostics.Error(DiagnosticCodes.InconsistentBudget, "budget.tokens.per_task", $"'per_task' ({tt}) exceeds 'per_run' ({tr}).");
        }

        var taskTimeout = Duration(raw?.Execution?.TaskTimeout, TimeSpan.FromMinutes(30), "budget.execution.task_timeout");
        var runTimeout = Duration(raw?.Execution?.RunTimeout, TimeSpan.FromHours(2), "budget.execution.run_timeout");
        if (taskTimeout > TimeSpan.FromHours(24))
        {
            diagnostics.Error(DiagnosticCodes.OutOfRange, "budget.execution.task_timeout", "Task timeouts must not exceed 24h.");
        }

        if (taskTimeout > runTimeout)
        {
            diagnostics.Error(DiagnosticCodes.InconsistentBudget, "budget.execution.task_timeout", "'task_timeout' exceeds 'run_timeout'.");
        }

        var reserve = raw?.ReserveFraction ?? 0m;
        if (reserve is < 0m or > 0.9m)
        {
            diagnostics.Error(DiagnosticCodes.OutOfRange, "budget.reserve_fraction", "'reserve_fraction' must be between 0 and 0.9.");
        }

        return new BudgetSettings(
            currency,
            limits,
            tokens,
            new ExecutionLimits(taskTimeout, runTimeout, Range(raw?.Execution?.MaxConcurrentTasks, 1, 1, 16, "budget.execution.max_concurrent_tasks")),
            reserve);
    }

    private RiskSettings Risk(RawRisk? raw)
    {
        RiskLevel? autoMax = null;
        if (raw?.AutoAuthorizeMax is { } text && text != "none")
        {
            autoMax = Enum(text, RiskLevel.Low, "risk.auto_authorize_max");
            if (autoMax > AutoAuthorizeCeiling)
            {
                diagnostics.Error(
                    DiagnosticCodes.PolicyCeiling,
                    "risk.auto_authorize_max",
                    $"Repository configuration cannot allow automatic authorization above '{KebabCase.Format(AutoAuthorizeCeiling)}'. High and critical risk tasks always require a human.");
            }
        }

        var rules = new List<RiskRule>();
        for (var i = 0; i < (raw?.Rules?.Count ?? 0); i++)
        {
            var rule = raw!.Rules![i];
            var path = $"risk.rules[{i}]";
            var patterns = PatternList(rule.Paths, $"{path}.paths");
            if (patterns.Count == 0 || rule.Minimum is null)
            {
                diagnostics.Error(DiagnosticCodes.RequiredValueMissing, path, "Risk rules require non-empty 'paths' and a 'minimum' risk.");
                continue;
            }

            rules.Add(new RiskRule(patterns, Enum(rule.Minimum, RiskLevel.Low, $"{path}.minimum")));
        }

        return new RiskSettings(autoMax, rules);
    }

    private PathSettings Paths(RawPaths? raw)
    {
        var allowed = PatternList(raw?.Allowed, "paths.allowed");

        // Index the original list (not the filtered one) so diagnostics point at the offending entry.
        for (var i = 0; i < (raw?.Allowed?.Count ?? 0); i++)
        {
            var pattern = raw!.Allowed![i];
            if (PathPatterns.Validate(pattern) is null && PathPatterns.TargetsProtectedPath(pattern))
            {
                diagnostics.Error(
                    DiagnosticCodes.ProtectedPath,
                    $"paths.allowed[{i}]",
                    $"'{pattern}' targets a protected path. BARC never modifies {string.Join(", ", PathPatterns.Protected)}.");
            }
        }

        return new PathSettings(allowed, PatternList(raw?.Forbidden, "paths.forbidden"));
    }

    private Dictionary<string, CommandSettings> Commands(Dictionary<string, RawCommand>? raw)
    {
        var result = new Dictionary<string, CommandSettings>(StringComparer.Ordinal);
        foreach (var (name, command) in raw ?? [])
        {
            var path = $"commands.{name}";
            if (!Identifier(name, path))
            {
                continue;
            }

            if (command?.Run is not { Count: > 0 } run || run.Exists(string.IsNullOrEmpty))
            {
                diagnostics.Error(DiagnosticCodes.InvalidCommand, $"{path}.run", "'run' must be a non-empty list: the executable followed by its arguments. Shell strings are not supported.");
                continue;
            }

            if (run.Exists(arg => arg.Any(c => c is '\0' or '\n' or '\r')))
            {
                diagnostics.Error(DiagnosticCodes.InvalidCommand, $"{path}.run", "Command arguments must not contain NUL or line-break characters.");
            }

            string? workingDirectory = null;
            if (command.WorkingDirectory is { } wd)
            {
                if (!RepositoryPath.TryCreate(wd, out _, out var error))
                {
                    diagnostics.Error(DiagnosticCodes.InvalidPathPattern, $"{path}.working_directory", $"Invalid working directory '{wd}': {error}");
                }
                else
                {
                    workingDirectory = wd;
                }
            }

            var timeout = Duration(command.Timeout, TimeSpan.FromMinutes(15), $"{path}.timeout");
            if (timeout > TimeSpan.FromHours(6))
            {
                diagnostics.Error(DiagnosticCodes.OutOfRange, $"{path}.timeout", "Command timeouts must not exceed 6h.");
            }

            result[name] = new CommandSettings(name, [.. run], timeout, workingDirectory, command.Network ?? false);
        }

        return result;
    }

    private ValidationSettings Validation(RawValidation? raw, Dictionary<string, CommandSettings> commands)
    {
        List<string> Refs(List<string>? names, string key)
        {
            var list = new List<string>();
            for (var i = 0; i < (names?.Count ?? 0); i++)
            {
                var name = names![i];
                if (!commands.ContainsKey(name))
                {
                    diagnostics.Error(DiagnosticCodes.UnknownReference, $"validation.{key}[{i}]", $"Command '{name}' is not defined in 'commands'.");
                }
                else
                {
                    list.Add(name);
                }
            }

            return list;
        }

        var required = Refs(raw?.Required, "required");
        var optional = Refs(raw?.Optional, "optional");
        foreach (var duplicate in required.Intersect(optional, StringComparer.Ordinal))
        {
            diagnostics.Error(DiagnosticCodes.DuplicateIdentifier, "validation.optional", $"Command '{duplicate}' cannot be both required and optional.");
        }

        return new ValidationSettings(required, optional);
    }

    private PullRequestSettings PullRequests(RawPullRequests? raw)
    {
        var prefix = raw?.BranchPrefix ?? "barc/";
        if (!BranchName().IsMatch(prefix) || !prefix.EndsWith('/'))
        {
            diagnostics.Error(DiagnosticCodes.InvalidIdentifier, "pull_requests.branch_prefix", "'branch_prefix' must be a valid branch name prefix ending with '/'.");
        }

        var labels = raw?.Labels ?? ["barc"];
        for (var i = 0; i < labels.Count; i++)
        {
            if (string.IsNullOrWhiteSpace(labels[i]) || labels[i].Length > 50)
            {
                diagnostics.Error(DiagnosticCodes.InvalidIdentifier, $"pull_requests.labels[{i}]", "Labels must be 1-50 characters.");
            }
        }

        return new PullRequestSettings(raw?.Draft ?? true, prefix, [.. labels], Range(raw?.MaxOpen, 3, 1, 20, "pull_requests.max_open"));
    }

    private ReviewSettings Review(RawReview? raw)
    {
        var integrations = new List<ReviewIntegration>();
        for (var i = 0; i < (raw?.Integrations?.Count ?? 0); i++)
        {
            integrations.Add(Enum(raw!.Integrations![i], ReviewIntegration.Github, $"review.integrations[{i}]"));
        }

        return new ReviewSettings(Range(raw?.RequiredApprovals, 1, 1, 10, "review.required_approvals"), integrations.Count > 0 ? integrations : [ReviewIntegration.Github]);
    }

    private RetrySettings Retry(RawRetry? raw) =>
        new(Range(raw?.MaxAttempts, 2, 1, 5, "retry.max_attempts"), Duration(raw?.Backoff, TimeSpan.FromMinutes(10), "retry.backoff"));

    private LoggingSettings Logging(RawLogging? raw) =>
        new(Enum(raw?.Level, LogLevelSetting.Information, "logging.level"), Duration(raw?.Retention, TimeSpan.FromDays(30), "logging.retention"));

    private void CrossChecks(BarcConfiguration configuration)
    {
        var capabilities = configuration.Capabilities;
        if (capabilities.PullRequests && !capabilities.Execution)
        {
            diagnostics.Error(DiagnosticCodes.CapabilityDependency, "capabilities.pull_requests", "'pull_requests' requires 'execution' to be enabled.");
        }

        if (capabilities.Execution && !capabilities.Discovery && configuration.Triggers.Events.Count == 0)
        {
            diagnostics.Warning(DiagnosticCodes.CapabilityDependency, "capabilities.execution", "'execution' is enabled but neither discovery nor event triggers can produce tasks; only explicit task definitions will run.");
        }

        if (capabilities.Execution)
        {
            if (configuration.Paths.Allowed.Count == 0)
            {
                diagnostics.Error(DiagnosticCodes.CapabilityDependency, "paths.allowed", "'execution' requires at least one writable path in 'paths.allowed'.");
            }

            if (configuration.Validation.Required.Count == 0)
            {
                diagnostics.Error(DiagnosticCodes.CapabilityDependency, "validation.required", "'execution' requires at least one required validation command. An agent's claim of correctness is not evidence.");
            }

            diagnostics.Warning(DiagnosticCodes.NotImplemented, "capabilities.execution", "Task execution is not implemented in this BARC version; the setting is validated but has no effect.");
        }

        if (capabilities.PullRequests)
        {
            diagnostics.Warning(DiagnosticCodes.NotImplemented, "capabilities.pull_requests", "Pull request publishing is not implemented in this BARC version; the setting is validated but has no effect.");
        }

        if (configuration.Providers.Any(p => p.Enabled))
        {
            diagnostics.Warning(DiagnosticCodes.NotImplemented, "providers", "AI provider integration is not implemented in this BARC version; providers are validated but never called.");
        }

        if (configuration.Providers.Any(p => p.Enabled) && (configuration.Budget.Limits.PerTask is null || configuration.Budget.Limits.Monthly is null))
        {
            diagnostics.Error(
                DiagnosticCodes.RequiredValueMissing,
                "budget.limits",
                "Enabling an AI provider requires at least 'budget.limits.per_task' and 'budget.limits.monthly'. Spending without explicit limits is never permitted.");
        }
    }

    private bool Identifier(string? value, string path)
    {
        if (value is null)
        {
            diagnostics.Error(DiagnosticCodes.RequiredValueMissing, path, "An identifier is required.");
            return false;
        }

        if (!FindingCategory.IsValid(value))
        {
            diagnostics.Error(DiagnosticCodes.InvalidIdentifier, path, $"'{value}' is not a valid identifier. Use lowercase kebab-case, at most 64 characters.");
            return false;
        }

        return true;
    }

    private List<string> PatternList(List<string>? patterns, string path)
    {
        var result = new List<string>();
        for (var i = 0; i < (patterns?.Count ?? 0); i++)
        {
            if (PathPatterns.Validate(patterns![i]) is { } error)
            {
                diagnostics.Error(DiagnosticCodes.InvalidPathPattern, $"{path}[{i}]", error);
            }
            else
            {
                result.Add(patterns[i]);
            }
        }

        return result;
    }

    private TEnum Enum<TEnum>(string? text, TEnum fallback, string path)
        where TEnum : struct, System.Enum
    {
        if (text is null)
        {
            return fallback;
        }

        if (KebabCase.TryParse<TEnum>(text, out var value))
        {
            return value;
        }

        diagnostics.Error(DiagnosticCodes.InvalidEnumValue, path, $"'{text}' is not one of: {string.Join(", ", KebabCase.Names<TEnum>())}.");
        return fallback;
    }

    private TimeSpan Duration(string? text, TimeSpan fallback, string path)
    {
        if (text is null)
        {
            return fallback;
        }

        if (DurationParser.TryParse(text, out var duration))
        {
            return duration.Value;
        }

        diagnostics.Error(DiagnosticCodes.InvalidDuration, path, $"'{text}' is not a valid duration. Use a positive integer followed by s, m, h or d (e.g. '30m'), at most 366d.");
        return fallback;
    }

    private int Range(int? value, int fallback, int min, int max, string path)
    {
        if (value is null)
        {
            return fallback;
        }

        if (value < min || value > max)
        {
            diagnostics.Error(DiagnosticCodes.OutOfRange, path, $"Value {value} is outside the permitted range {min}-{max}.");
            return fallback;
        }

        return value.Value;
    }

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._/\-]{0,199}$", RegexOptions.CultureInvariant)]
    private static partial Regex BranchName();
}
