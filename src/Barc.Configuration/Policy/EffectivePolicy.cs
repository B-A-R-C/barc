using Barc.Configuration.Model;
using Barc.Core.Budget;
using Barc.Core.Domain;
using Barc.Core.Findings;
using Barc.Core.Paths;
using Barc.Core.Providers;

namespace Barc.Configuration.Policy;

/// <summary>The policy layers, from most to least authoritative.</summary>
public enum PolicyLayer
{
    /// <summary>Rules compiled into BARC.</summary>
    BuiltIn = 0,

    /// <summary>The operator's central policy.</summary>
    Central = 1,

    /// <summary>A central per-repository override (<c>repositories[].match</c>).</summary>
    CentralRepositoryOverride = 2,

    /// <summary>The repository's <c>.barc/config.yaml</c>.</summary>
    Repository = 3,
}

/// <summary>Which layer decided an effective value, and where.</summary>
/// <param name="Layer">The deciding layer.</param>
/// <param name="Path">The key path within that layer (or a description for built-in rules).</param>
public sealed record Provenance(PolicyLayer Layer, string Path)
{
    /// <inheritdoc />
    public override string ToString() => $"{Layer}:{Path}";
}

/// <summary>An effective value and the layer that decided it.</summary>
/// <typeparam name="T">The value type.</typeparam>
/// <param name="Value">The value.</param>
/// <param name="Source">Where it came from.</param>
public sealed record Effective<T>(T Value, Provenance Source);

/// <summary>A provider usable by this repository: allowed by both the repository and central policy.</summary>
/// <param name="Id">The provider id.</param>
/// <param name="Kind">Integration style (as defined by central policy).</param>
/// <param name="Billing">Billing model (as defined by central policy).</param>
/// <param name="CredentialEnvironmentVariable">Name of the credential variable (central policy).</param>
/// <param name="Models">Models the central policy allows for this provider.</param>
/// <param name="Limits">The provider's shared day and month totals (central policy only).</param>
public sealed record EffectiveProvider(string Id, ProviderKind Kind, BillingModel Billing, string? CredentialEnvironmentVariable, IReadOnlyList<PolicyModel> Models, EffectivePeriodLimits Limits);

/// <summary>
/// Shared day and month totals (provider or organization). Only central policy sets them, so there is nothing to
/// combine: a <see langword="null"/> period has no shared limit (and no ledger scope), unlike the per-repository limits,
/// which are zero when unset.
/// </summary>
/// <param name="Daily">Per-UTC-day total, or <see langword="null"/> for none.</param>
/// <param name="Monthly">Per-UTC-month total, or <see langword="null"/> for none.</param>
public sealed record EffectivePeriodLimits(Effective<Money>? Daily, Effective<Money>? Monthly)
{
    /// <summary>Gets limits with no period set.</summary>
    public static EffectivePeriodLimits None { get; } = new(null, null);

    /// <summary>Gets a value indicating whether at least one period has a limit.</summary>
    public bool IsSet => Daily is not null || Monthly is not null;
}

/// <summary>Organization-wide totals shared by every repository that uses the same ledger.</summary>
/// <param name="Id">The organization id (part of the ledger scope key).</param>
/// <param name="Limits">The totals.</param>
public sealed record EffectiveOrganizationBudget(Effective<string> Id, EffectivePeriodLimits Limits);

/// <summary>Effective model requirements for an activity.</summary>
/// <param name="Provider">The provider, if one was requested and is usable.</param>
/// <param name="Tier">Requested capability tier.</param>
/// <param name="Model">The explicit model, if requested and allowed by central policy.</param>
/// <param name="ReasoningEffort">Requested reasoning effort.</param>
public sealed record EffectiveModelSelection(string? Provider, ModelTier Tier, string? Model, ReasoningEffort ReasoningEffort);

/// <summary>Effective money limits; a limit no layer sets is zero (no spend).</summary>
/// <param name="Currency">The currency of every limit.</param>
/// <param name="PerTask">Per-task limit.</param>
/// <param name="PerRun">Per-run limit.</param>
/// <param name="Daily">Per-day limit.</param>
/// <param name="Monthly">Per-month limit.</param>
public sealed record EffectiveMoneyLimits(Effective<string> Currency, Effective<Money> PerTask, Effective<Money> PerRun, Effective<Money> Daily, Effective<Money> Monthly);

/// <summary>A command with its effective network permission.</summary>
/// <param name="Command">The repository's command definition.</param>
/// <param name="Network">Whether the command may use the network (requested AND hosts allowed by central policy).</param>
public sealed record EffectiveCommand(CommandSettings Command, Effective<bool> Network);

/// <summary>A risk elevation rule (repository rules are a union; rules can only raise risk).</summary>
/// <param name="Paths">Matching paths.</param>
/// <param name="Minimum">Minimum risk for matching changes.</param>
/// <param name="Source">Where the rule came from.</param>
public sealed record EffectiveRiskRule(PathPatternSet Paths, RiskLevel Minimum, Provenance Source);

/// <summary>
/// What BARC actually enforces for one repository: built-in invariants ∩ central policy ∩ repository configuration,
/// with the deciding layer recorded for every value. Produced only by <see cref="EffectivePolicyResolver"/>.
/// </summary>
public sealed record EffectivePolicy
{
    /// <summary>Gets the repository this policy applies to (supplied by the controller, never by repository content).</summary>
    public required RepositoryPath Repository { get; init; }

    /// <summary>Gets the content hash of the central policy used.</summary>
    public required string CentralPolicyHash { get; init; }

    /// <summary>Gets whether discovery is enabled.</summary>
    public required Effective<bool> Discovery { get; init; }

    /// <summary>Gets whether task execution is enabled.</summary>
    public required Effective<bool> Execution { get; init; }

    /// <summary>Gets whether pull request publishing is enabled.</summary>
    public required Effective<bool> PullRequests { get; init; }

    /// <summary>Gets the highest risk policy may authorize without a human, or <see langword="null"/> for none.</summary>
    public required Effective<RiskLevel?> AutoAuthorizeMax { get; init; }

    /// <summary>Gets the minimum independent approvals.</summary>
    public required Effective<int> RequiredApprovals { get; init; }

    /// <summary>Gets the review integrations to consult.</summary>
    public required Effective<IReadOnlyList<ReviewIntegration>> ReviewIntegrations { get; init; }

    /// <summary>Gets the usable providers.</summary>
    public required IReadOnlyList<EffectiveProvider> Providers { get; init; }

    /// <summary>Gets the default model requirements.</summary>
    public required EffectiveModelSelection DefaultModel { get; init; }

    /// <summary>Gets per-activity model requirements.</summary>
    public required IReadOnlyDictionary<AgentActivity, EffectiveModelSelection> ActivityModels { get; init; }

    /// <summary>Gets the money limits.</summary>
    public required EffectiveMoneyLimits Limits { get; init; }

    /// <summary>
    /// Gets the organization-wide totals, or <see langword="null"/> when central policy defines none (then no
    /// organization scope is planned).
    /// </summary>
    public required EffectiveOrganizationBudget? OrganizationBudget { get; init; }

    /// <summary>Gets the per-task token limit, or <see langword="null"/> for none.</summary>
    public required Effective<long?> TokensPerTask { get; init; }

    /// <summary>Gets the per-run token limit, or <see langword="null"/> for none.</summary>
    public required Effective<long?> TokensPerRun { get; init; }

    /// <summary>Gets the per-task wall-clock limit.</summary>
    public required Effective<TimeSpan> TaskTimeout { get; init; }

    /// <summary>Gets the per-run wall-clock limit.</summary>
    public required Effective<TimeSpan> RunTimeout { get; init; }

    /// <summary>Gets the maximum concurrently executing tasks.</summary>
    public required Effective<int> MaxConcurrentTasks { get; init; }

    /// <summary>Gets the fraction of each period held back for reactive work.</summary>
    public required Effective<decimal> ReserveFraction { get; init; }

    /// <summary>Gets the analysis scope.</summary>
    public required PathScope AnalysisScope { get; init; }

    /// <summary>Gets the write permission: protected &gt; forbidden &gt; allowed.</summary>
    public required WritablePathPolicy Writable { get; init; }

    /// <summary>Gets risk elevation rules.</summary>
    public required IReadOnlyList<EffectiveRiskRule> RiskRules { get; init; }

    /// <summary>Gets the hosts commands with network permission may reach.</summary>
    public required Effective<IReadOnlyList<string>> AllowedHosts { get; init; }

    /// <summary>Gets the commands, keyed by name.</summary>
    public required IReadOnlyDictionary<string, EffectiveCommand> Commands { get; init; }

    /// <summary>Gets the required validation commands.</summary>
    public required IReadOnlyList<string> RequiredValidation { get; init; }

    /// <summary>Gets the optional validation commands.</summary>
    public required IReadOnlyList<string> OptionalValidation { get; init; }

    /// <summary>Gets the finding categories to look for.</summary>
    public required IReadOnlyList<FindingCategory> DiscoveryCategories { get; init; }

    /// <summary>Gets the maximum findings per run.</summary>
    public required Effective<int> MaxFindingsPerRun { get; init; }

    /// <summary>Gets the minimum confidence for findings.</summary>
    public required Effective<ConfidenceLevel> MinConfidence { get; init; }

    /// <summary>Gets the maximum open proposals.</summary>
    public required Effective<int> MaxOpenPullRequests { get; init; }

    /// <summary>Gets the pull request settings requested by the repository (no central counterpart in v1).</summary>
    public required PullRequestSettings PullRequestSettings { get; init; }

    /// <summary>Gets whether BARC may merge (always <see langword="false"/>).</summary>
    public required Effective<bool> AutomaticMerge { get; init; }
}
