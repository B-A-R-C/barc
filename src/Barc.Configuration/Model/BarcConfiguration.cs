using Barc.Core.Budget;
using Barc.Core.Domain;
using Barc.Core.Findings;
using Barc.Core.Providers;

namespace Barc.Configuration.Model;

/// <summary>
/// The validated, immutable repository configuration (schema version 1) with all defaults applied.
/// </summary>
/// <remarks>
/// This is the configuration a repository <em>requests</em>. The policy BARC actually enforces is the
/// intersection of this configuration with the operator's central policy, which repository content can never
/// widen (see docs/architecture/configuration.md). The reference for every key is
/// docs/operations/configuration-reference.md.
/// </remarks>
public sealed record BarcConfiguration
{
    /// <summary>Gets the configuration schema version.</summary>
    public required int SchemaVersion { get; init; }

    /// <summary>Gets repository identity and analysis scope.</summary>
    public required RepositorySettings Repository { get; init; }

    /// <summary>Gets the enabled capabilities.</summary>
    public required CapabilitySettings Capabilities { get; init; }

    /// <summary>Gets discovery policy.</summary>
    public required DiscoverySettings Discovery { get; init; }

    /// <summary>Gets trigger settings.</summary>
    public required TriggerSettings Triggers { get; init; }

    /// <summary>Gets the AI providers the repository is willing to use.</summary>
    public required IReadOnlyList<ProviderSettings> Providers { get; init; }

    /// <summary>Gets the model selection policy.</summary>
    public required ModelSettings Models { get; init; }

    /// <summary>Gets the requested budget limits.</summary>
    public required BudgetSettings Budget { get; init; }

    /// <summary>Gets risk policy.</summary>
    public required RiskSettings Risk { get; init; }

    /// <summary>Gets the writable path policy.</summary>
    public required PathSettings Paths { get; init; }

    /// <summary>Gets named commands, keyed by name.</summary>
    public required IReadOnlyDictionary<string, CommandSettings> Commands { get; init; }

    /// <summary>Gets the validation policy.</summary>
    public required ValidationSettings Validation { get; init; }

    /// <summary>Gets the pull request policy.</summary>
    public required PullRequestSettings PullRequests { get; init; }

    /// <summary>Gets the review policy.</summary>
    public required ReviewSettings Review { get; init; }

    /// <summary>Gets retry policy.</summary>
    public required RetrySettings Retry { get; init; }

    /// <summary>Gets logging policy.</summary>
    public required LoggingSettings Logging { get; init; }
}

/// <summary>Repository identity and analysis scope.</summary>
/// <param name="Name">Informational repository name, e.g. <c>owner/name</c>.</param>
/// <param name="DefaultBranch">The branch BARC analyzes and targets with proposals.</param>
/// <param name="Include">Glob patterns of paths in analysis scope.</param>
/// <param name="Exclude">Glob patterns of paths excluded from analysis.</param>
public sealed record RepositorySettings(string? Name, string DefaultBranch, IReadOnlyList<string> Include, IReadOnlyList<string> Exclude);

/// <summary>Capabilities the repository opts into. Everything that can modify the repository defaults to off.</summary>
/// <param name="Discovery">Whether BARC may analyze the repository and record findings.</param>
/// <param name="Execution">Whether BARC may execute authorized tasks in an isolated workspace.</param>
/// <param name="PullRequests">Whether BARC may publish validated changes as pull requests.</param>
public sealed record CapabilitySettings(bool Discovery, bool Execution, bool PullRequests);

/// <summary>Discovery policy.</summary>
/// <param name="Categories">Finding categories to look for.</param>
/// <param name="MaxFindingsPerRun">Upper bound on findings recorded per run.</param>
/// <param name="MinConfidence">Findings below this confidence are discarded.</param>
/// <param name="RejectionCooldown">How long a rejected fingerprint is suppressed.</param>
public sealed record DiscoverySettings(IReadOnlyList<FindingCategory> Categories, int MaxFindingsPerRun, ConfidenceLevel MinConfidence, TimeSpan RejectionCooldown);

/// <summary>Events that can start a BARC run.</summary>
public enum TriggerEvent
{
    /// <summary>A CI build or test run failed on the default branch.</summary>
    CiFailure = 0,

    /// <summary>A dependency update was proposed or published.</summary>
    DependencyUpdate = 1,

    /// <summary>A security advisory affecting a dependency was published.</summary>
    SecurityAdvisory = 2,

    /// <summary>An issue received the BARC request label.</summary>
    IssueLabeled = 3,
}

/// <summary>What BARC does in response to a trigger event.</summary>
public enum TriggerAction
{
    /// <summary>Investigate and record findings only.</summary>
    Investigate = 0,

    /// <summary>Investigate and, if authorized by policy, propose a fix.</summary>
    ProposeFix = 1,

    /// <summary>Run a discovery pass.</summary>
    Discover = 2,
}

/// <summary>An event-to-action mapping.</summary>
/// <param name="Event">The triggering event.</param>
/// <param name="Action">The action to take.</param>
public sealed record EventTrigger(TriggerEvent Event, TriggerAction Action);

/// <summary>Trigger settings. Schedules themselves are defined by the hosting CI system (e.g. a workflow cron).</summary>
/// <param name="Manual">Whether manually requested runs are accepted.</param>
/// <param name="Schedule">Whether scheduled runs are accepted.</param>
/// <param name="Events">Event-driven runs.</param>
public sealed record TriggerSettings(bool Manual, bool Schedule, IReadOnlyList<EventTrigger> Events);

/// <summary>An AI provider the repository permits.</summary>
/// <param name="Id">Provider identifier, e.g. <c>anthropic</c>.</param>
/// <param name="Kind">Integration style.</param>
/// <param name="Enabled">Whether the provider may be used.</param>
/// <param name="Billing">How usage is paid for.</param>
public sealed record ProviderSettings(string Id, ProviderKind Kind, bool Enabled, BillingModel Billing);

/// <summary>Model requirements for an activity.</summary>
/// <param name="Provider">Optional provider id; <see langword="null"/> means any enabled provider.</param>
/// <param name="Tier">Capability tier, mapped to a concrete model by central policy.</param>
/// <param name="Model">Optional explicit model id; still subject to central policy allowlists.</param>
/// <param name="ReasoningEffort">Requested reasoning effort.</param>
public sealed record ModelSelection(string? Provider, ModelTier Tier, string? Model, ReasoningEffort ReasoningEffort);

/// <summary>Model selection policy.</summary>
/// <param name="Default">Requirements used when an activity has no override.</param>
/// <param name="Activities">Per-activity overrides.</param>
public sealed record ModelSettings(ModelSelection Default, IReadOnlyDictionary<AgentActivity, ModelSelection> Activities);

/// <summary>Requested spending limits. <see langword="null"/> means "not set" (spending is then not permitted).</summary>
/// <param name="PerTask">Limit per task.</param>
/// <param name="PerRun">Limit per run.</param>
/// <param name="Daily">Limit per UTC day.</param>
/// <param name="Monthly">Limit per UTC calendar month.</param>
public sealed record MoneyLimits(Money? PerTask, Money? PerRun, Money? Daily, Money? Monthly);

/// <summary>Requested token limits.</summary>
/// <param name="PerTask">Maximum tokens (input plus output) per task.</param>
/// <param name="PerRun">Maximum tokens per run.</param>
public sealed record TokenLimits(long? PerTask, long? PerRun);

/// <summary>Wall-clock and concurrency limits.</summary>
/// <param name="TaskTimeout">Maximum wall-clock time per task.</param>
/// <param name="RunTimeout">Maximum wall-clock time per run.</param>
/// <param name="MaxConcurrentTasks">Maximum tasks executing at once.</param>
public sealed record ExecutionLimits(TimeSpan TaskTimeout, TimeSpan RunTimeout, int MaxConcurrentTasks);

/// <summary>Budget settings.</summary>
/// <param name="Currency">Currency of all monetary limits.</param>
/// <param name="Limits">Monetary limits.</param>
/// <param name="Tokens">Token limits.</param>
/// <param name="Execution">Time and concurrency limits.</param>
/// <param name="ReserveFraction">Fraction of every period's budget held back for reactive work.</param>
public sealed record BudgetSettings(string Currency, MoneyLimits Limits, TokenLimits Tokens, ExecutionLimits Execution, decimal ReserveFraction);

/// <summary>Raises the minimum risk of changes touching matching paths.</summary>
/// <param name="Paths">Glob patterns.</param>
/// <param name="Minimum">Minimum risk for matching changes.</param>
public sealed record RiskRule(IReadOnlyList<string> Paths, RiskLevel Minimum);

/// <summary>Risk policy.</summary>
/// <param name="AutoAuthorizeMax">Highest risk that policy may authorize without a human, or <see langword="null"/> for none.</param>
/// <param name="Rules">Path-based risk elevation rules.</param>
public sealed record RiskSettings(RiskLevel? AutoAuthorizeMax, IReadOnlyList<RiskRule> Rules);

/// <summary>Writable path policy. Protected paths are always excluded, whatever is configured here.</summary>
/// <param name="Allowed">Glob patterns BARC may modify.</param>
/// <param name="Forbidden">Glob patterns BARC must never modify; takes precedence over <paramref name="Allowed"/>.</param>
public sealed record PathSettings(IReadOnlyList<string> Allowed, IReadOnlyList<string> Forbidden);

/// <summary>A named command executed inside the sandbox. Commands are argument vectors, never shell strings.</summary>
/// <param name="Name">The command name.</param>
/// <param name="Run">Executable followed by its arguments.</param>
/// <param name="Timeout">Maximum wall-clock time.</param>
/// <param name="WorkingDirectory">Repository-relative working directory, or <see langword="null"/> for the root.</param>
/// <param name="Network">Whether the command requests network access (subject to central policy).</param>
public sealed record CommandSettings(string Name, IReadOnlyList<string> Run, TimeSpan Timeout, string? WorkingDirectory, bool Network);

/// <summary>Validation policy.</summary>
/// <param name="Required">Commands that must succeed for a change to be proposed.</param>
/// <param name="Optional">Commands whose results are reported but do not block.</param>
public sealed record ValidationSettings(IReadOnlyList<string> Required, IReadOnlyList<string> Optional);

/// <summary>Pull request policy. BARC never merges pull requests.</summary>
/// <param name="Draft">Whether proposals are opened as drafts.</param>
/// <param name="BranchPrefix">Prefix of branches created by BARC.</param>
/// <param name="Labels">Labels applied to proposals.</param>
/// <param name="MaxOpen">Maximum simultaneously open BARC proposals.</param>
public sealed record PullRequestSettings(bool Draft, string BranchPrefix, IReadOnlyList<string> Labels, int MaxOpen);

/// <summary>Known review integrations.</summary>
public enum ReviewIntegration
{
    /// <summary>Pull request reviews, CODEOWNERS and branch protection of the hosting platform.</summary>
    Github = 0,

    /// <summary>HAIRS — Human &lt;&gt; AI Review System (optional, independent project).</summary>
    Hairs = 1,

    /// <summary>A custom review service reached through a signed webhook.</summary>
    Webhook = 2,
}

/// <summary>Review policy.</summary>
/// <param name="RequiredApprovals">Minimum independent approvals before a proposal may be considered accepted.</param>
/// <param name="Integrations">Review integrations to consult.</param>
public sealed record ReviewSettings(int RequiredApprovals, IReadOnlyList<ReviewIntegration> Integrations);

/// <summary>Retry policy for failed task attempts.</summary>
/// <param name="MaxAttempts">Maximum execution attempts per task.</param>
/// <param name="Backoff">Minimum delay between attempts.</param>
public sealed record RetrySettings(int MaxAttempts, TimeSpan Backoff);

/// <summary>Minimum log level.</summary>
public enum LogLevelSetting
{
    /// <summary>Everything, including very detailed diagnostics.</summary>
    Trace = 0,

    /// <summary>Debugging information.</summary>
    Debug = 1,

    /// <summary>Normal operational messages.</summary>
    Information = 2,

    /// <summary>Unexpected but handled situations.</summary>
    Warning = 3,

    /// <summary>Failures.</summary>
    Error = 4,
}

/// <summary>Logging policy.</summary>
/// <param name="Level">Minimum log level.</param>
/// <param name="Retention">How long run logs and reports are retained by integrations that store them.</param>
public sealed record LoggingSettings(LogLevelSetting Level, TimeSpan Retention);
