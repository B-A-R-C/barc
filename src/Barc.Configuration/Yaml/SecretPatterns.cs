using System.Text.RegularExpressions;

namespace Barc.Configuration.Yaml;

/// <summary>
/// Heuristic detection of well-known credential formats in configuration values.
/// </summary>
/// <remarks>
/// This is a defense-in-depth guard against accidentally committing secrets, not a secret scanner.
/// False negatives are expected; the authoritative control is that repository configuration has no field
/// that accepts credentials.
/// </remarks>
internal static partial class SecretPatterns
{
    public static bool LooksLikeSecret(string value) => value.Length >= 16 && Known().IsMatch(value);

    [GeneratedRegex(
        @"(sk-ant-[A-Za-z0-9_\-]{20,}|sk-(proj-|svcacct-)?[A-Za-z0-9_\-]{32,}|gh[pousr]_[A-Za-z0-9]{36,}|github_pat_[A-Za-z0-9_]{22,}|AKIA[0-9A-Z]{16}|AIza[0-9A-Za-z_\-]{35}|xox[abprs]-[A-Za-z0-9\-]{10,}|-----BEGIN [A-Z ]*PRIVATE KEY-----)",
        RegexOptions.CultureInvariant,
        matchTimeoutMilliseconds: 1000)]
    private static partial Regex Known();
}
