namespace Barc.Configuration.Diagnostics;

/// <summary>Severity of a configuration diagnostic.</summary>
public enum DiagnosticSeverity
{
    /// <summary>Informational; no action required.</summary>
    Info = 0,

    /// <summary>The configuration is usable but probably not what the author intended.</summary>
    Warning = 1,

    /// <summary>The configuration is invalid and must not be used.</summary>
    Error = 2,
}

/// <summary>A 1-based position in a configuration source.</summary>
/// <param name="Line">1-based line number.</param>
/// <param name="Column">1-based column number.</param>
public readonly record struct SourceLocation(long Line, long Column)
{
    /// <inheritdoc />
    public override string ToString() => $"{Line}:{Column}";
}

/// <summary>A single, machine-readable validation result for a configuration source.</summary>
/// <param name="Code">Stable diagnostic code, e.g. <c>CFG0101</c>. See <see cref="DiagnosticCodes"/>.</param>
/// <param name="Severity">The severity.</param>
/// <param name="Message">A human-readable message.</param>
/// <param name="Path">Dotted path of the offending node, e.g. <c>budget.limits.per_task</c>, if applicable.</param>
/// <param name="Location">Source position, if known.</param>
public sealed record ConfigurationDiagnostic(
    string Code,
    DiagnosticSeverity Severity,
    string Message,
    string? Path = null,
    SourceLocation? Location = null);
