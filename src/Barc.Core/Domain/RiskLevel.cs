namespace Barc.Core.Domain;

/// <summary>
/// Risk classification of a finding, task or change set. Ordered from least to most risky so that
/// values can be compared (<c>risk &gt;= RiskLevel.High</c>).
/// </summary>
/// <remarks>
/// See docs/architecture/discovery-and-planning.md. <see cref="High"/> and <see cref="Critical"/> changes
/// always require independent human authorization; no configuration can lower that requirement.
/// </remarks>
public enum RiskLevel
{
    /// <summary>Isolated change with a small blast radius and strong validation coverage.</summary>
    Low = 0,

    /// <summary>Change that touches shared code or has incomplete validation coverage.</summary>
    Medium = 1,

    /// <summary>Change affecting public contracts, security-relevant code or many components.</summary>
    High = 2,

    /// <summary>Change affecting authentication, authorization, cryptography, data integrity or release infrastructure.</summary>
    Critical = 3,
}
