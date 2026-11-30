using Barc.Core.Domain;

namespace Barc.Core.Findings;

/// <summary>Opaque identifier of a single observed finding.</summary>
/// <param name="Value">The underlying identifier.</param>
public readonly record struct FindingId(Guid Value)
{
    /// <summary>Creates a new, time-ordered identifier.</summary>
    /// <param name="timeProvider">The clock used for the time component.</param>
    public static FindingId New(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        return new FindingId(Guid.CreateVersion7(timeProvider.GetUtcNow()));
    }

    /// <inheritdoc />
    public override string ToString() => $"finding-{Value:N}";
}

/// <summary>A location in the repository that a finding refers to.</summary>
/// <param name="Path">Repository-relative path using forward slashes.</param>
/// <param name="Symbol">Optional symbol (type, member, function) for line-independent identity.</param>
/// <param name="StartLine">Optional 1-based start line at the analyzed commit.</param>
/// <param name="EndLine">Optional 1-based end line at the analyzed commit.</param>
public sealed record SourceReference(string Path, string? Symbol = null, int? StartLine = null, int? EndLine = null);

/// <summary>The kind of evidence supporting a finding.</summary>
public enum EvidenceKind
{
    /// <summary>Output of a deterministic analyzer or tool.</summary>
    ToolOutput = 0,

    /// <summary>A quoted excerpt of repository content.</summary>
    CodeExcerpt = 1,

    /// <summary>A measurement such as a benchmark or metric.</summary>
    Measurement = 2,

    /// <summary>Reasoning produced by an AI model. Never sufficient on its own for high confidence.</summary>
    ModelAssessment = 3,
}

/// <summary>A single piece of evidence supporting a finding.</summary>
/// <param name="Kind">The kind of evidence.</param>
/// <param name="Summary">A human-readable summary.</param>
/// <param name="Source">Where the evidence came from (analyzer id, command, model session).</param>
/// <param name="Reference">Optional repository location the evidence refers to.</param>
public sealed record Evidence(EvidenceKind Kind, string Summary, string Source, SourceReference? Reference = null);

/// <summary>
/// A structured, evidence-backed observation about the repository that may lead to an engineering task.
/// </summary>
/// <remarks>
/// A finding is an observation, not a decision: creating a finding never authorizes any change.
/// The record mirrors the finding contract in docs/architecture/discovery-and-planning.md.
/// </remarks>
public sealed record Finding
{
    /// <summary>Gets the unique identifier of this observation.</summary>
    public required FindingId Id { get; init; }

    /// <summary>Gets the stable cross-run identity used for deduplication.</summary>
    public required FindingFingerprint Fingerprint { get; init; }

    /// <summary>Gets the category.</summary>
    public required FindingCategory Category { get; init; }

    /// <summary>Gets a short title.</summary>
    public required string Title { get; init; }

    /// <summary>Gets a detailed description.</summary>
    public required string Description { get; init; }

    /// <summary>Gets the supporting evidence. A finding without evidence is invalid.</summary>
    public required IReadOnlyList<Evidence> Evidence { get; init; }

    /// <summary>Gets the affected files or components.</summary>
    public required IReadOnlyList<SourceReference> AffectedLocations { get; init; }

    /// <summary>Gets the expected benefit of addressing the finding.</summary>
    public required string ExpectedBenefit { get; init; }

    /// <summary>Gets the estimated implementation complexity.</summary>
    public required ComplexityLevel EstimatedComplexity { get; init; }

    /// <summary>Gets the confidence in the finding.</summary>
    public required ConfidenceLevel Confidence { get; init; }

    /// <summary>Gets the risk of addressing the finding.</summary>
    public required RiskLevel Risk { get; init; }

    /// <summary>Gets the suggested validation strategy for a fix.</summary>
    public required string SuggestedValidation { get; init; }

    /// <summary>Gets findings that must be addressed first.</summary>
    public IReadOnlyList<FindingFingerprint> Dependencies { get; init; } = [];

    /// <summary>Gets potential compatibility implications of a fix, if any.</summary>
    public string? CompatibilityImplications { get; init; }

    /// <summary>Gets the analyzer or agent that produced the finding.</summary>
    public required string Producer { get; init; }

    /// <summary>Gets the commit at which the finding was observed.</summary>
    public required string ObservedAtCommit { get; init; }
}
