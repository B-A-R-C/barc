using Barc.Core.Domain;
using Barc.Core.Paths;

namespace Barc.Configuration.Policy;

/// <summary>
/// Rules compiled into BARC that no policy or configuration can relax (ADR-0006). They are the outermost layer of the
/// effective policy.
/// </summary>
/// <param name="AutoAuthorizeCeiling">Highest risk any policy may authorize without a human.</param>
/// <param name="MinimumRequiredApprovals">Minimum independent approvals for a proposal.</param>
/// <param name="ProtectedPaths">Paths never writable.</param>
/// <param name="AutomaticMergeAllowed">Whether BARC may merge (never, ADR-0012).</param>
/// <param name="SpendingWithUnknownCostAllowed">Whether a call may proceed without a known price (never, ADR-0011).</param>
public sealed record BuiltInInvariants(
    RiskLevel AutoAuthorizeCeiling,
    int MinimumRequiredApprovals,
    PathPatternSet ProtectedPaths,
    bool AutomaticMergeAllowed,
    bool SpendingWithUnknownCostAllowed)
{
    /// <summary>Gets the invariants of this BARC version.</summary>
    public static BuiltInInvariants Current { get; } = new(
        RiskLevel.Medium,
        MinimumRequiredApprovals: 1,
        Core.Paths.ProtectedPaths.Set,
        AutomaticMergeAllowed: false,
        SpendingWithUnknownCostAllowed: false);
}
