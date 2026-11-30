namespace Barc.Core.Paths;

/// <summary>
/// Paths BARC never modifies, whatever any configuration or policy says: its own configuration, CI workflows and
/// repository metadata, and git control files at any depth. Changing them could escalate BARC's privileges, disable
/// controls or alter how git checks out and filters content.
/// </summary>
public static class ProtectedPaths
{
    /// <summary>Gets the protected patterns (built-in invariant; see ADR-0006).</summary>
    public static IReadOnlyList<string> Patterns { get; } = [".barc/**", ".github/**", "**/.git/**", ".gitmodules", "**/.gitattributes"];

    /// <summary>Gets the compiled protected patterns.</summary>
    public static PathPatternSet Set { get; } = PathPatternSet.Compile(Patterns);

    /// <summary>Returns <see langword="true"/> if <paramref name="path"/> is protected.</summary>
    /// <param name="path">The path to test.</param>
    public static bool IsProtected(RepositoryPath path) => Set.IsMatch(path);

    /// <summary>
    /// Returns <see langword="true"/> if <paramref name="pattern"/> explicitly names a protected location, judged by the
    /// pattern's shortest concrete match and that match's direct children. Broad patterns such as <c>**</c> or
    /// <c>src/**</c> are not reported: protected paths are subtracted by <see cref="WritablePathPolicy"/> anyway.
    /// This is a diagnostic aid for configuration authors, never an enforcement mechanism.
    /// </summary>
    /// <param name="pattern">The pattern to inspect.</param>
    public static bool IsTargetedBy(PathPattern pattern)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        if (pattern.ShortestWitness() is not { } witness)
        {
            return false;
        }

        return IsProtected(witness)
            || (RepositoryPath.TryCreate(witness.Value + "/x", out var child, out _) && IsProtected(child) && pattern.IsMatch(child));
    }
}

/// <summary>
/// Decides whether BARC may modify a path. Precedence, strongest first: protected paths are never writable;
/// forbidden patterns override allowed ones; otherwise a path is writable only if an allowed pattern matches.
/// </summary>
/// <param name="Allowed">Patterns BARC may modify.</param>
/// <param name="Forbidden">Patterns BARC must never modify.</param>
public sealed record WritablePathPolicy(PathPatternSet Allowed, PathPatternSet Forbidden)
{
    /// <summary>Returns <see langword="true"/> if BARC may modify <paramref name="path"/>.</summary>
    /// <param name="path">The path to test.</param>
    public bool IsWritable(RepositoryPath path) =>
        !ProtectedPaths.IsProtected(path) && !Forbidden.IsMatch(path) && Allowed.IsMatch(path);
}
