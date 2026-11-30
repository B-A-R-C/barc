using Barc.Core.Persistence;

namespace Barc.Persistence.Sqlite;

/// <summary>Chooses where the state database lives. It never lives inside the repository working tree.</summary>
public static class StateStoreLocation
{
    /// <summary>The environment variable that overrides the default location.</summary>
    public const string EnvironmentVariable = "BARC_STATE_PATH";

    /// <summary>
    /// Resolves the database path: <paramref name="explicitPath"/> (e.g. <c>--state</c>), else
    /// <paramref name="environmentPath"/> (<c>BARC_STATE_PATH</c>), else the platform default:
    /// <c>$XDG_STATE_HOME/barc</c> or <c>~/.local/state/barc</c> on Linux, <c>~/Library/Application Support/barc/state</c>
    /// on macOS, <c>%LOCALAPPDATA%\barc\state</c> on Windows — with file name <c>&lt;repository-id&gt;.db</c>.
    /// </summary>
    /// <param name="explicitPath">A path given on the command line, if any.</param>
    /// <param name="environmentPath">The value of <see cref="EnvironmentVariable"/>, if any.</param>
    /// <param name="repositoryRoot">The working tree BARC operates on.</param>
    /// <param name="repositoryId">An identifier for the repository, e.g. <c>owner/name</c>; sanitized for the file name.</param>
    /// <exception cref="StateStoreUnavailableException">The resolved path is inside <paramref name="repositoryRoot"/>.</exception>
    public static string Resolve(string? explicitPath, string? environmentPath, string repositoryRoot, string repositoryId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repositoryRoot);
        ArgumentException.ThrowIfNullOrWhiteSpace(repositoryId);

        var chosen = !string.IsNullOrWhiteSpace(explicitPath) ? explicitPath
            : !string.IsNullOrWhiteSpace(environmentPath) ? environmentPath
            : Path.Combine(DefaultDirectory(), FileName(repositoryId));
        var full = Path.GetFullPath(chosen);

        if (IsInside(full, Path.GetFullPath(repositoryRoot)))
        {
            throw new StateStoreUnavailableException(
                $"The state database '{full}' is inside the repository '{repositoryRoot}'. Repository content is untrusted and must never contain or reach BARC's state; choose a path outside the working tree.");
        }

        return full;
    }

    /// <summary>Returns the platform default directory for state databases.</summary>
    public static string DefaultDirectory()
    {
        if (OperatingSystem.IsWindows())
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "barc", "state");
        }

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (OperatingSystem.IsMacOS())
        {
            return Path.Combine(home, "Library", "Application Support", "barc", "state");
        }

        var xdg = Environment.GetEnvironmentVariable("XDG_STATE_HOME");
        return Path.IsPathFullyQualified(xdg ?? string.Empty) ? Path.Combine(xdg!, "barc") : Path.Combine(home, ".local", "state", "barc");
    }

    internal static string FileName(string repositoryId)
    {
        var safe = new string([.. repositoryId.Select(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' ? c : '_')]).Trim('.');
        return (safe.Length == 0 ? "repository" : safe[..Math.Min(safe.Length, 100)]) + ".db";
    }

    internal static bool IsInside(string path, string root)
    {
        var comparison = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var normalizedRoot = Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar;
        return path.StartsWith(normalizedRoot, comparison) || string.Equals(Path.TrimEndingDirectorySeparator(path), Path.TrimEndingDirectorySeparator(root), comparison);
    }
}
