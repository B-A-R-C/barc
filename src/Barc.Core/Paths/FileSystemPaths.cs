namespace Barc.Core.Paths;

/// <summary>Host file-system path checks used to keep trusted files (state, policy) out of untrusted repositories.</summary>
public static class FileSystemPaths
{
    /// <summary>
    /// Returns the absolute path with symbolic links resolved for every existing component, so that a link cannot hide
    /// where a file really is. Components that do not exist yet are appended unchanged.
    /// </summary>
    /// <param name="path">A relative or absolute path.</param>
    public static string ResolveReal(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var full = Path.GetFullPath(path);
        var root = Path.GetPathRoot(full)!;
        var current = root;
        foreach (var part in full[root.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            var next = Path.Combine(current, part);
            FileSystemInfo info = Directory.Exists(next) ? new DirectoryInfo(next) : new FileInfo(next);
            current = info.Exists && info.LinkTarget is not null
                ? Path.GetFullPath(info.ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? next)
                : next;
        }

        return current;
    }

    /// <summary>
    /// Returns <see langword="true"/> if <paramref name="path"/> is <paramref name="root"/> or lies below it, after
    /// resolving symbolic links. Comparison ignores case on Windows and macOS, whose default file systems do.
    /// </summary>
    /// <param name="path">The path to test.</param>
    /// <param name="root">The directory.</param>
    public static bool IsInside(string path, string root)
    {
        var resolvedPath = Path.TrimEndingDirectorySeparator(ResolveReal(path));
        var resolvedRoot = Path.TrimEndingDirectorySeparator(ResolveReal(root));
        var comparison = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return string.Equals(resolvedPath, resolvedRoot, comparison)
            || resolvedPath.StartsWith(resolvedRoot + Path.DirectorySeparatorChar, comparison);
    }
}
