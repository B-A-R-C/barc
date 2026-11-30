namespace Barc.Configuration.Validation;

/// <summary>Syntactic rules for repository path glob patterns, and the built-in protected paths.</summary>
/// <remarks>
/// Pattern <em>matching</em> semantics are specified in docs/operations/configuration-reference.md and
/// implemented by task BARC-018; this type only enforces the syntactic rules that make a pattern safe to evaluate.
/// </remarks>
public static class PathPatterns
{
    /// <summary>
    /// Paths BARC never modifies, regardless of repository configuration: its own configuration, CI workflows,
    /// repository metadata and git internals. Changing these could escalate BARC's privileges or disable
    /// controls, so they are protected by the controller, not by configurable policy.
    /// </summary>
    public static IReadOnlyList<string> Protected { get; } = [".barc/**", ".github/**", ".git/**", ".gitmodules", ".gitattributes"];

    /// <summary>Returns an error message if <paramref name="pattern"/> is not a safe repository-relative glob, otherwise <see langword="null"/>.</summary>
    /// <param name="pattern">The pattern to check.</param>
    public static string? Validate(string? pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern))
        {
            return "Path patterns must not be empty.";
        }

        if (pattern.Length > 512)
        {
            return "Path patterns must not exceed 512 characters.";
        }

        if (pattern.Contains('\\', StringComparison.Ordinal))
        {
            return "Use forward slashes in path patterns.";
        }

        if (pattern.StartsWith('/') || (pattern.Length >= 2 && pattern[1] == ':'))
        {
            return "Path patterns must be relative to the repository root.";
        }

        if (pattern.Split('/').Any(segment => segment is ".." or "."))
        {
            return "Path patterns must not contain '.' or '..' segments.";
        }

        if (pattern.Any(char.IsControl))
        {
            return "Path patterns must not contain control characters.";
        }

        return null;
    }

    /// <summary>
    /// Returns <see langword="true"/> if <paramref name="pattern"/> explicitly targets a protected path.
    /// Broad patterns such as <c>**</c> are permitted: protected paths are subtracted when policy is evaluated.
    /// </summary>
    /// <param name="pattern">A syntactically valid pattern.</param>
    public static bool TargetsProtectedPath(string pattern)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        var head = pattern.Split('/')[0];
        return head is ".barc" or ".github" or ".git" or ".gitmodules" or ".gitattributes";
    }
}
