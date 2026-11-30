using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Barc.Configuration.Validation;

/// <summary>Parses configuration durations of the form <c>&lt;positive integer&gt;(s|m|h|d)</c>, e.g. <c>30m</c>.</summary>
/// <remarks>A single unit is used deliberately: compound or ISO 8601 forms are easy to misread in review.</remarks>
public static partial class DurationParser
{
    /// <summary>The longest duration accepted anywhere in configuration.</summary>
    public static readonly TimeSpan Maximum = TimeSpan.FromDays(366);

    /// <summary>Parses <paramref name="text"/>.</summary>
    /// <param name="text">The duration text.</param>
    /// <param name="duration">The parsed duration.</param>
    /// <returns><see langword="true"/> if the text is a valid, positive duration not exceeding <see cref="Maximum"/>.</returns>
    public static bool TryParse(string? text, [NotNullWhen(true)] out TimeSpan? duration)
    {
        duration = null;
        if (text is null)
        {
            return false;
        }

        var match = Pattern().Match(text);
        if (!match.Success || !long.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var amount) || amount == 0)
        {
            return false;
        }

        var seconds = match.Groups[2].Value switch
        {
            "s" => 1L,
            "m" => 60L,
            "h" => 3600L,
            _ => 86400L,
        };

        if (amount > (long)Maximum.TotalSeconds / seconds)
        {
            return false;
        }

        duration = TimeSpan.FromSeconds(amount * seconds);
        return true;
    }

    [GeneratedRegex("^([0-9]{1,9})(s|m|h|d)$", RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();
}
