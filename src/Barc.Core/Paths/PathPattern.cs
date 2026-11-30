using System.Diagnostics.CodeAnalysis;

namespace Barc.Core.Paths;

/// <summary>
/// A compiled repository path glob (syntax version 1). Semantics, normative for every BARC component:
/// <list type="bullet">
/// <item><c>*</c> matches zero or more characters within one segment (never <c>/</c>).</item>
/// <item><c>?</c> matches exactly one character (Unicode scalar) other than <c>/</c>.</item>
/// <item><c>**</c> as a whole segment matches zero or more segments; adjacent to other characters it is an error.</item>
/// <item>Everything else matches literally, ordinal and case-sensitive on every platform.</item>
/// <item>A pattern without <c>/</c> matches only at the repository root (no implicit <c>**/</c>).</item>
/// <item>Dotfiles get no special treatment.</item>
/// <item>Character classes, braces, escapes, a leading or trailing <c>/</c>, empty, <c>.</c> or <c>..</c> segments and
/// non-printable-ASCII characters are syntax errors.</item>
/// </list>
/// </summary>
/// <remarks>
/// The matcher is segment-based dynamic programming without regular expressions, so matching time is bounded by
/// O(pattern segments × path segments × segment length) and cannot backtrack catastrophically.
/// Normative examples: tests/Barc.Core.Tests/Paths/glob-conformance.txt.
/// </remarks>
public sealed class PathPattern
{
    /// <summary>Maximum accepted pattern length.</summary>
    public const int MaxLength = 512;

    private readonly Segment[] _segments;

    private PathPattern(string text, Segment[] segments)
    {
        Text = text;
        _segments = segments;
    }

    /// <summary>Gets the pattern as written.</summary>
    public string Text { get; }

    /// <summary>Compiles <paramref name="text"/>.</summary>
    /// <param name="text">The pattern text.</param>
    /// <param name="pattern">The compiled pattern.</param>
    /// <param name="error">Why the pattern was rejected.</param>
    /// <returns><see langword="true"/> if the pattern is valid.</returns>
    public static bool TryCompile(string? text, [NotNullWhen(true)] out PathPattern? pattern, [NotNullWhen(false)] out string? error)
    {
        pattern = null;
        error = CheckText(text);
        if (error is not null)
        {
            return false;
        }

        var segments = new List<Segment>();
        foreach (var part in text!.Split('/'))
        {
            if (part.Length == 0)
            {
                error = text.EndsWith('/')
                    ? "a trailing '/' is not allowed; write 'dir/**' to match a directory and its contents."
                    : "the pattern contains an empty segment (leading or doubled '/').";
                return false;
            }

            if (part is "." or "..")
            {
                error = "'.' and '..' segments are not allowed.";
                return false;
            }

            if (part == "**")
            {
                // Consecutive '**' segments are equivalent to one; collapsing keeps matching cost proportional to the path.
                if (segments.Count == 0 || segments[^1].Kind != SegmentKind.AnyDepth)
                {
                    segments.Add(new Segment(SegmentKind.AnyDepth, part));
                }

                continue;
            }

            if (part.Contains("**", StringComparison.Ordinal))
            {
                error = $"'**' must be a whole segment ('{part}'); use '*' within a segment.";
                return false;
            }

            segments.Add(new Segment(part.AsSpan().IndexOfAny('*', '?') >= 0 ? SegmentKind.Wildcard : SegmentKind.Literal, part));
        }

        pattern = new PathPattern(text, [.. segments]);
        return true;
    }

    /// <summary>Compiles a pattern.</summary>
    /// <param name="text">The pattern text.</param>
    /// <exception cref="ArgumentException">The pattern is invalid.</exception>
    public static PathPattern Compile(string text) =>
        TryCompile(text, out var pattern, out var error) ? pattern : throw new ArgumentException($"'{text}' is not a valid path pattern: {error}", nameof(text));

    /// <summary>Returns <see langword="true"/> if <paramref name="path"/> matches this pattern.</summary>
    /// <param name="path">The path to test.</param>
    public bool IsMatch(RepositoryPath path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var names = path.SegmentSpan;

        // reachable[j]: the pattern prefix processed so far can consume exactly the first j path segments.
        Span<bool> reachable = names.Length < 256 ? stackalloc bool[names.Length + 1] : new bool[names.Length + 1];
        Span<bool> next = names.Length < 256 ? stackalloc bool[names.Length + 1] : new bool[names.Length + 1];
        reachable[0] = true;

        for (var i = 0; i < _segments.Length; i++)
        {
            var segment = _segments[i];
            next.Clear();
            var any = false;
            if (segment.Kind == SegmentKind.AnyDepth)
            {
                var first = reachable.IndexOf(true);
                if (first >= 0)
                {
                    next[first..].Fill(true);
                    any = true;
                }
            }
            else
            {
                // The last segment can only complete a match on the last path segment, and a segment followed by
                // '**' only needs its earliest match (the '**' extends it to every later position). Both keep
                // alternating patterns such as '**/a*/**/a*/…' linear in the path length.
                var isLast = i == _segments.Length - 1;
                var firstOnly = !isLast && _segments[i + 1].Kind == SegmentKind.AnyDepth;
                for (var j = isLast ? names.Length - 1 : 0; j < names.Length; j++)
                {
                    if (j >= 0 && reachable[j] && segment.Matches(names[j]))
                    {
                        next[j + 1] = true;
                        any = true;
                        if (firstOnly)
                        {
                            break;
                        }
                    }
                }
            }

            if (!any)
            {
                return false;
            }

            next.CopyTo(reachable);
        }

        return reachable[names.Length];
    }

    /// <summary>
    /// Returns a concrete path that this pattern matches, choosing the shortest expansion of every wildcard
    /// (<c>**</c> → no segment, <c>*</c> → nothing, <c>?</c> → <c>x</c>; a segment that would become empty becomes
    /// <c>x</c>), or <see langword="null"/> if the pattern matches no non-empty path of that shape (the pattern <c>**</c>).
    /// </summary>
    /// <remarks>Used for diagnostics only; policy decisions always match concrete paths.</remarks>
    public RepositoryPath? ShortestWitness()
    {
        var parts = _segments
            .Where(s => s.Kind != SegmentKind.AnyDepth)
            .Select(s => s.Text.Replace("*", string.Empty, StringComparison.Ordinal).Replace('?', 'x'))
            .Select(p => p.Length > 0 ? p : "x");
        return RepositoryPath.TryCreate(string.Join('/', parts), out var path, out _) && IsMatch(path) ? path : null;
    }

    /// <inheritdoc />
    public override string ToString() => Text;

    private static string? CheckText(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return "path patterns must not be empty.";
        }

        if (text.Length > MaxLength)
        {
            return $"path patterns must not exceed {MaxLength} characters.";
        }

        foreach (var c in text)
        {
            switch (c)
            {
                case '\\':
                    return "backslashes (escapes or Windows separators) are not supported; use forward slashes.";
                case '[' or ']':
                    return "character classes ('[...]') are not supported.";
                case '{' or '}':
                    return "brace alternatives ('{a,b}') are not supported; list separate patterns instead.";
                case < ' ' or > '~':
                    return "path patterns may only contain printable ASCII characters; use '?' or '*' for other characters.";
            }
        }

        if (text[0] == '/' || (text.Length >= 2 && text[1] == ':'))
        {
            return "path patterns must be relative to the repository root.";
        }

        return null;
    }

    private enum SegmentKind
    {
        Literal,
        Wildcard,
        AnyDepth,
    }

    private readonly record struct Segment(SegmentKind Kind, string Text)
    {
        public bool Matches(string name) => Kind switch
        {
            SegmentKind.Literal => string.Equals(Text, name, StringComparison.Ordinal),
            SegmentKind.Wildcard => WildcardMatches(Text, name),
            _ => true,
        };

        /// <summary>Greedy two-pointer match with a single backtrack point; O(pattern × name) worst case.</summary>
        private static bool WildcardMatches(string pattern, string name)
        {
            int p = 0, n = 0, starP = -1, starN = 0;
            while (n < name.Length)
            {
                if (p < pattern.Length && pattern[p] == '?')
                {
                    p++;
                    n += RuneLength(name, n);
                }
                else if (p < pattern.Length && pattern[p] == '*')
                {
                    starP = p++;
                    starN = n;
                }
                else if (p < pattern.Length && pattern[p] == name[n])
                {
                    p++;
                    n++;
                }
                else if (starP >= 0)
                {
                    p = starP + 1;
                    starN += RuneLength(name, starN);
                    n = starN;
                }
                else
                {
                    return false;
                }
            }

            while (p < pattern.Length && pattern[p] == '*')
            {
                p++;
            }

            return p == pattern.Length;
        }

        private static int RuneLength(string s, int index) =>
            char.IsHighSurrogate(s[index]) && index + 1 < s.Length && char.IsLowSurrogate(s[index + 1]) ? 2 : 1;
    }
}
