using Barc.Core.Paths;

namespace Barc.Configuration.Validation;

/// <summary>Configuration-facing helpers for repository path patterns.</summary>
/// <remarks>
/// Syntax and matching semantics are defined once, by <see cref="PathPattern"/> in <c>Barc.Core.Paths</c>, and are
/// documented in docs/operations/configuration-reference.md ("Path patterns").
/// </remarks>
public static class PathPatterns
{
    /// <summary>Gets the paths BARC never modifies, regardless of configuration (see <see cref="ProtectedPaths"/>).</summary>
    public static IReadOnlyList<string> Protected => ProtectedPaths.Patterns;

    /// <summary>Returns an error message if <paramref name="pattern"/> is not a valid path pattern, otherwise <see langword="null"/>.</summary>
    /// <param name="pattern">The pattern to check.</param>
    public static string? Validate(string? pattern) =>
        PathPattern.TryCompile(pattern, out _, out var error) ? null : $"Invalid path pattern '{pattern}': {error}";

    /// <summary>
    /// Returns <see langword="true"/> if <paramref name="pattern"/> explicitly names a protected path. Broad patterns such
    /// as <c>**</c> are permitted: protected paths are always subtracted when write permission is evaluated.
    /// </summary>
    /// <param name="pattern">A syntactically valid pattern.</param>
    public static bool TargetsProtectedPath(string pattern)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        return PathPattern.TryCompile(pattern, out var compiled, out _) && ProtectedPaths.IsTargetedBy(compiled);
    }
}
