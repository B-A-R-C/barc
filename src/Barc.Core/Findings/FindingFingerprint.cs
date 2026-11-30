using System.Text.RegularExpressions;

namespace Barc.Core.Findings;

/// <summary>
/// A stable identity of a finding across runs, used for deduplication and for remembering rejected proposals.
/// </summary>
/// <remarks>
/// <para>Format: <c>fp&lt;version&gt;:&lt;64 lowercase hex characters&gt;</c>, e.g. <c>fp1:9f86…</c>.</para>
/// <para>
/// The bootstrap defines only the value type and its format. The fingerprint algorithm (which inputs are
/// normalized and hashed) is specified in docs/architecture/discovery-and-planning.md and implemented by
/// task BARC-021. The version prefix allows the algorithm to evolve without silently colliding with old values.
/// </para>
/// </remarks>
public readonly partial record struct FindingFingerprint
{
    private FindingFingerprint(string value) => Value = value;

    /// <summary>Gets the canonical string representation.</summary>
    public string Value { get; }

    /// <summary>Parses a fingerprint, returning <see langword="false"/> if the format is invalid.</summary>
    /// <param name="value">The candidate value.</param>
    /// <param name="fingerprint">The parsed fingerprint.</param>
    public static bool TryParse(string? value, out FindingFingerprint fingerprint)
    {
        if (value is not null && Format().IsMatch(value))
        {
            fingerprint = new FindingFingerprint(value);
            return true;
        }

        fingerprint = default;
        return false;
    }

    /// <summary>Parses a fingerprint.</summary>
    /// <param name="value">The value to parse.</param>
    /// <exception cref="FormatException">The value is not a valid fingerprint.</exception>
    public static FindingFingerprint Parse(string value) =>
        TryParse(value, out var fingerprint)
            ? fingerprint
            : throw new FormatException($"'{value}' is not a valid finding fingerprint (expected 'fp<version>:<64 hex chars>').");

    /// <inheritdoc />
    public override string ToString() => Value ?? string.Empty;

    [GeneratedRegex("^fp[1-9][0-9]*:[0-9a-f]{64}$", RegexOptions.CultureInvariant)]
    private static partial Regex Format();
}
