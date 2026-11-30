namespace Barc.Core.Domain;

/// <summary>Estimated implementation complexity of a finding or task.</summary>
public enum ComplexityLevel
{
    /// <summary>Mechanical change, typically a few lines in one file.</summary>
    Trivial = 0,

    /// <summary>Focused change in a small number of files.</summary>
    Small = 1,

    /// <summary>Change across several files or components that requires design judgement.</summary>
    Medium = 2,

    /// <summary>Change that should normally be decomposed into smaller tasks before execution.</summary>
    Large = 3,
}
