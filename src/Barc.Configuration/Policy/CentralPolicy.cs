using Barc.Configuration.Model;
using Barc.Core.Budget;
using Barc.Core.Domain;
using Barc.Core.Paths;
using Barc.Core.Providers;

namespace Barc.Configuration.Policy;

/// <summary>Where the central policy came from.</summary>
public enum PolicySourceKind
{
    /// <summary>No policy file was given; the built-in conservative policy applies.</summary>
    BuiltIn = 0,

    /// <summary>The global <c>--policy</c> option.</summary>
    CommandLine = 1,

    /// <summary>The <c>BARC_POLICY_FILE</c> environment variable.</summary>
    Environment = 2,
}

/// <summary>The resolved policy source.</summary>
/// <param name="Kind">The kind of source.</param>
/// <param name="Path">The absolute file path, or <see langword="null"/> for the built-in policy.</param>
public sealed record PolicySource(PolicySourceKind Kind, string? Path)
{
    /// <summary>Gets the built-in source.</summary>
    public static PolicySource BuiltIn { get; } = new(PolicySourceKind.BuiltIn, null);
}

/// <summary>Organization-wide autonomy ceilings.</summary>
/// <param name="MaxAutoAuthorize">Highest risk policy may authorize without a human, or <see langword="null"/> for none.</param>
/// <param name="AllowExecution">Whether task execution may be enabled at all.</param>
/// <param name="AllowPullRequests">Whether pull request publishing may be enabled at all.</param>
public sealed record PolicyAutonomy(RiskLevel? MaxAutoAuthorize, bool AllowExecution, bool AllowPullRequests);

/// <summary>Per-repository autonomy narrowing; <see langword="null"/> fields inherit the organization value.</summary>
/// <param name="MaxAutoAuthorize">Narrower automatic authorization ceiling, if given.</param>
/// <param name="RestrictMaxAutoAuthorize">Whether <paramref name="MaxAutoAuthorize"/> was given (a <see langword="null"/> value then means "none").</param>
/// <param name="AllowExecution">Narrower execution permission, if given.</param>
/// <param name="AllowPullRequests">Narrower pull request permission, if given.</param>
public sealed record PolicyAutonomyOverride(RiskLevel? MaxAutoAuthorize, bool RestrictMaxAutoAuthorize, bool? AllowExecution, bool? AllowPullRequests);

/// <summary>A model the organization allows, and the capability tiers it serves.</summary>
/// <param name="Id">The vendor model id (opaque; never validated against a built-in list).</param>
/// <param name="Tiers">The tiers repository configuration may request it through.</param>
public sealed record PolicyModel(string Id, IReadOnlyList<ModelTier> Tiers);

/// <summary>An AI provider the organization allows.</summary>
/// <param name="Id">The provider id.</param>
/// <param name="Kind">Integration style.</param>
/// <param name="Billing">How usage is paid for.</param>
/// <param name="CredentialEnvironmentVariable">The <em>name</em> of the environment variable holding the credential.</param>
/// <param name="Models">Allowed models with their tiers.</param>
public sealed record PolicyProvider(string Id, ProviderKind Kind, BillingModel Billing, string? CredentialEnvironmentVariable, IReadOnlyList<PolicyModel> Models)
{
    /// <summary>
    /// Gets the provider's shared day and month totals (<c>providers[].budget.limits</c>) in the policy currency, across
    /// every repository that shares a ledger. Unset periods have no provider-level limit.
    /// </summary>
    public PeriodLimits Limits { get; init; } = PeriodLimits.None;
}

/// <summary>The central <c>budget</c> block.</summary>
/// <param name="Currency">Currency of every limit in the policy, including provider and organization totals.</param>
/// <param name="Limits">Caps that apply to <em>each</em> repository on its own (not a shared total); unset means "no central cap".</param>
public sealed record PolicyBudget(string Currency, MoneyLimits Limits);

/// <summary>A narrowing override for repositories whose <c>owner/name</c> matches <see cref="Match"/>.</summary>
/// <param name="Match">The repository pattern (path pattern syntax over <c>owner/name</c>).</param>
/// <param name="Limits">Narrower budget limits, if given.</param>
/// <param name="Autonomy">Narrower autonomy, if given.</param>
public sealed record RepositoryOverride(PathPattern Match, MoneyLimits? Limits, PolicyAutonomyOverride? Autonomy);

/// <summary>
/// The validated, immutable central (operator) policy. Repository configuration can only narrow it (ADR-0006); it
/// is never read from the analyzed repository.
/// </summary>
public sealed record CentralPolicy
{
    /// <summary>Gets the schema version.</summary>
    public required int SchemaVersion { get; init; }

    /// <summary>Gets where the policy came from.</summary>
    public required PolicySource Source { get; init; }

    /// <summary>Gets the organization id, if given.</summary>
    public string? OrganizationId { get; init; }

    /// <summary>Gets the autonomy ceilings.</summary>
    public required PolicyAutonomy Autonomy { get; init; }

    /// <summary>
    /// Gets the organization-wide day and month totals (<c>organization.budget.limits</c>), shared by every repository
    /// that uses the same ledger. Only set together with <see cref="OrganizationId"/>; unset periods have no
    /// organization-wide limit.
    /// </summary>
    public PeriodLimits OrganizationLimits { get; init; } = PeriodLimits.None;

    /// <summary>Gets the allowed providers.</summary>
    public required IReadOnlyList<PolicyProvider> Providers { get; init; }

    /// <summary>Gets the price table reference exactly as written in the policy file, if given. Part of the content hash.</summary>
    public string? PriceTableReference { get; init; }

    /// <summary>Gets the absolute path of the price table (consumed by BARC-042), resolved against the policy file's directory.
    /// Not part of the content hash, so the same policy hashes identically wherever it is stored.</summary>
    public string? PriceTablePath { get; init; }

    /// <summary>Gets the organization budget.</summary>
    public required PolicyBudget Budget { get; init; }

    /// <summary>Gets the hosts sandbox commands may reach when they request network access.</summary>
    public required IReadOnlyList<string> AllowedHosts { get; init; }

    /// <summary>Gets per-repository narrowing overrides, in file order.</summary>
    public required IReadOnlyList<RepositoryOverride> Repositories { get; init; }

    /// <summary>
    /// Gets <c>sha256:&lt;hex&gt;</c> over the canonical form of this policy's content (not the raw file bytes), so comments
    /// and formatting do not change it. Recorded in run reports for auditability.
    /// </summary>
    public required string ContentHash { get; init; }

    /// <summary>
    /// Gets the built-in conservative policy used when no policy file is given: no providers (nothing can spend
    /// money), no network, no execution, no pull requests, no automatic authorization.
    /// </summary>
    public static CentralPolicy BuiltIn { get; } = PolicyValidator.WithHash(new CentralPolicy
    {
        SchemaVersion = 1,
        Source = PolicySource.BuiltIn,
        OrganizationId = null,
        OrganizationLimits = PeriodLimits.None,
        Autonomy = new PolicyAutonomy(null, AllowExecution: false, AllowPullRequests: false),
        Providers = [],
        PriceTableReference = null,
        PriceTablePath = null,
        Budget = new PolicyBudget("USD", new MoneyLimits(null, null, null, null)),
        AllowedHosts = [],
        Repositories = [],
        ContentHash = string.Empty,
    });
}
