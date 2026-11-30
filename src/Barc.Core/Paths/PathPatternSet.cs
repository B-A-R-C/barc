namespace Barc.Core.Paths;

/// <summary>An ordered collection of patterns; a path matches the set if it matches any pattern.</summary>
public sealed class PathPatternSet
{
    private readonly PathPattern[] _patterns;

    /// <summary>Initializes a new set.</summary>
    /// <param name="patterns">The patterns.</param>
    public PathPatternSet(IEnumerable<PathPattern> patterns)
    {
        ArgumentNullException.ThrowIfNull(patterns);
        _patterns = [.. patterns];
    }

    /// <summary>Gets the empty set, which matches nothing.</summary>
    public static PathPatternSet Empty { get; } = new([]);

    /// <summary>Gets the patterns.</summary>
    public IReadOnlyList<PathPattern> Patterns => _patterns;

    /// <summary>Compiles a set from pattern texts.</summary>
    /// <param name="patterns">The pattern texts.</param>
    /// <exception cref="ArgumentException">A pattern is invalid.</exception>
    public static PathPatternSet Compile(IEnumerable<string> patterns) => new(patterns.Select(PathPattern.Compile));

    /// <summary>Returns <see langword="true"/> if any pattern matches <paramref name="path"/>.</summary>
    /// <param name="path">The path to test.</param>
    public bool IsMatch(RepositoryPath path) => Array.Exists(_patterns, p => p.IsMatch(path));
}

/// <summary>Include/exclude scope: a path is in scope if any include matches and no exclude matches.</summary>
/// <param name="Include">Patterns that bring paths into scope.</param>
/// <param name="Exclude">Patterns that remove paths from scope; they take precedence.</param>
public sealed record PathScope(PathPatternSet Include, PathPatternSet Exclude)
{
    /// <summary>Returns <see langword="true"/> if <paramref name="path"/> is in scope.</summary>
    /// <param name="path">The path to test.</param>
    public bool Contains(RepositoryPath path) => Include.IsMatch(path) && !Exclude.IsMatch(path);
}
