namespace Barc.Core.Domain;

/// <summary>
/// How strongly the evidence supports a finding or estimate. Ordered from weakest to strongest.
/// </summary>
/// <remarks>
/// Confidence is a coarse, explainable scale on purpose: numeric probabilities produced by language
/// models are not calibrated and must not be presented as if they were.
/// </remarks>
public enum ConfidenceLevel
{
    /// <summary>Plausible but weakly supported; requires human triage before planning.</summary>
    Low = 0,

    /// <summary>Supported by concrete evidence that has not been independently verified.</summary>
    Medium = 1,

    /// <summary>Supported by verified evidence, e.g. a deterministic analyzer result or a reproducing test.</summary>
    High = 2,
}
