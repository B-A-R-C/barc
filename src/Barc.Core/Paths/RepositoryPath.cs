using System.Diagnostics.CodeAnalysis;

namespace Barc.Core.Paths;

/// <summary>
/// A validated repository-relative file or directory path: forward slashes, no leading or trailing slash, no empty,
/// <c>.</c> or <c>..</c> segments, no control characters.
/// </summary>
/// <remarks>
/// <para>
/// Paths are compared <b>exactly as git stores them</b> (ordinal, case-sensitive, no Unicode normalization). BARC
/// runs with invariant globalization, where Unicode normalization is unavailable, so instead of normalizing (which
/// would silently do nothing) this type rejects the only characters whose canonical (NFC) form is ASCII —
/// U+212A KELVIN SIGN, U+037E GREEK QUESTION MARK and U+1FEF GREEK VARIA. Because <see cref="PathPattern"/>s are
/// ASCII-only, no accepted path can be canonically equivalent to a different path that a pattern literal names.
/// </para>
/// <para>
/// Case collisions (<c>SRC/a</c> vs <c>src/a</c>) are distinct paths here; rejecting them in change sets is the
/// job of change-set enforcement (BARC-075).
/// </para>
/// </remarks>
public sealed class RepositoryPath : IEquatable<RepositoryPath>
{
    /// <summary>Maximum accepted path length in UTF-16 code units.</summary>
    public const int MaxLength = 4096;

    private readonly string[] _segments;

    private RepositoryPath(string value, string[] segments)
    {
        Value = value;
        _segments = segments;
    }

    /// <summary>Gets the canonical text of the path, e.g. <c>src/app/Program.cs</c>.</summary>
    public string Value { get; }

    /// <summary>Gets the path segments.</summary>
    public IReadOnlyList<string> Segments => _segments;

    internal ReadOnlySpan<string> SegmentSpan => _segments;

    /// <summary>Validates <paramref name="value"/> and creates a path.</summary>
    /// <param name="value">The candidate path.</param>
    /// <param name="path">The created path.</param>
    /// <param name="error">Why the value was rejected.</param>
    /// <returns><see langword="true"/> if the value is a valid repository-relative path.</returns>
    public static bool TryCreate(string? value, [NotNullWhen(true)] out RepositoryPath? path, [NotNullWhen(false)] out string? error)
    {
        path = null;
        error = Check(value);
        if (error is not null)
        {
            return false;
        }

        path = new RepositoryPath(value!, value!.Split('/'));
        return true;
    }

    /// <summary>Creates a path.</summary>
    /// <param name="value">The path text.</param>
    /// <exception cref="ArgumentException">The value is not a valid repository-relative path.</exception>
    public static RepositoryPath Create(string value) =>
        TryCreate(value, out var path, out var error) ? path : throw new ArgumentException($"'{value}' is not a valid repository path: {error}", nameof(value));

    /// <inheritdoc />
    public bool Equals(RepositoryPath? other) => other is not null && string.Equals(Value, other.Value, StringComparison.Ordinal);

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as RepositoryPath);

    /// <inheritdoc />
    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);

    /// <inheritdoc />
    public override string ToString() => Value;

    private static string? Check(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "the path is empty.";
        }

        if (value.Length > MaxLength)
        {
            return $"the path exceeds {MaxLength} characters.";
        }

        if (value.Contains('\\', StringComparison.Ordinal))
        {
            return "use forward slashes.";
        }

        if (value[0] == '/' || (value.Length >= 2 && value[1] == ':'))
        {
            return "the path must be relative to the repository root.";
        }

        foreach (var c in value)
        {
            if (char.IsControl(c))
            {
                return "the path contains a control character.";
            }

            if (c is 'K' or ';' or '`')
            {
                return $"the path contains U+{(int)c:X4}, which is canonically equivalent to an ASCII character.";
            }
        }

        foreach (var segment in value.Split('/'))
        {
            if (segment.Length == 0)
            {
                return "the path contains an empty segment (leading, trailing or doubled '/').";
            }

            if (segment is "." or "..")
            {
                return "the path contains a '.' or '..' segment.";
            }
        }

        return null;
    }
}
