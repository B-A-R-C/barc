using System.Security.Cryptography;
using System.Text;

namespace Barc.Core.Findings;

/// <summary>
/// Helpers that derive stable <see cref="FingerprintInput.EvidenceKey"/> values. Producers should use these rather
/// than inventing ad-hoc keys, and must never derive a key from model-written prose.
/// </summary>
public static class EvidenceKeys
{
    /// <summary>
    /// Derives a key from a code excerpt so that formatting-only differences do not change it:
    /// line endings (CRLF, CR) become LF; on every line, runs of ASCII whitespace (space, tab, CR, LF, FF, VT) collapse
    /// to one space and leading/trailing whitespace is removed; empty lines are dropped. Result:
    /// <c>code-v1:</c> + lowercase hex SHA-256 of the UTF-8 normalized text (lines joined with LF).
    /// </summary>
    /// <param name="excerpt">The verified excerpt (for AI findings: the cited code as it exists in the repository).</param>
    /// <exception cref="ArgumentException">The excerpt is empty after normalization.</exception>
    public static string FromCodeExcerpt(string excerpt)
    {
        ArgumentNullException.ThrowIfNull(excerpt);
        var lines = new List<string>();
        foreach (var raw in excerpt.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n'))
        {
            var line = CollapseWhitespace(raw);
            if (line.Length > 0)
            {
                lines.Add(line);
            }
        }

        if (lines.Count == 0)
        {
            throw new ArgumentException("The excerpt contains no code after whitespace normalization.", nameof(excerpt));
        }

        return "code-v1:" + Hash(string.Join('\n', lines));
    }

    /// <summary>
    /// Derives a key from ordered parts (e.g. dependency id and advisory id) without separator ambiguity:
    /// <c>parts-v1:</c> + lowercase hex SHA-256 of the canonical JSON array of the parts (escaping as in
    /// <see cref="FindingFingerprinter"/>). <c>["a|b","c"]</c> and <c>["a","b|c"]</c> therefore differ.
    /// </summary>
    /// <param name="parts">At least one part; parts may be empty strings but not null.</param>
    public static string FromParts(params string[] parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        if (parts.Length == 0)
        {
            throw new ArgumentException("At least one part is required.", nameof(parts));
        }

        var builder = new StringBuilder("[");
        for (var i = 0; i < parts.Length; i++)
        {
            ArgumentNullException.ThrowIfNull(parts[i], nameof(parts));
            if (i > 0)
            {
                builder.Append(',');
            }

            FindingFingerprinter.AppendString(builder, parts[i]);
        }

        return "parts-v1:" + Hash(builder.Append(']').ToString());
    }

    private static string Hash(string text) => Convert.ToHexStringLower(SHA256.HashData(FindingFingerprinter.Encode(text)));

    private static string CollapseWhitespace(string line)
    {
        var builder = new StringBuilder(line.Length);
        var pendingSpace = false;
        foreach (var c in line)
        {
            if (c is ' ' or '\t' or '\n' or '\r' or '\f' or '\v')
            {
                pendingSpace = builder.Length > 0;
                continue;
            }

            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }

            builder.Append(c);
        }

        return builder.ToString();
    }
}
