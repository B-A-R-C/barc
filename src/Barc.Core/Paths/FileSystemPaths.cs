namespace Barc.Core.Paths;

/// <summary>Host file-system path checks used to keep trusted files (state, policy) out of untrusted repositories.</summary>
public static class FileSystemPaths
{
    /// <summary>Maximum number of symbolic links followed while resolving one path (as operating systems do).</summary>
    public const int MaxLinkHops = 40;

    /// <summary>
    /// Returns the absolute path with symbolic links resolved for every existing component — including links that
    /// appear inside link targets — so that no chain of links can hide where a file really is. Components that do not
    /// exist yet are appended unchanged.
    /// </summary>
    /// <param name="path">A relative or absolute path.</param>
    /// <exception cref="IOException">More than <see cref="MaxLinkHops"/> links were followed (for example a cycle).</exception>
    public static string ResolveReal(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var full = Path.GetFullPath(path);
        var current = Path.GetPathRoot(full)!;
        var pending = new Queue<string>(Components(full));
        var hops = 0;
        while (pending.TryDequeue(out var part))
        {
            var next = Path.Combine(current, part);
            FileSystemInfo info = Directory.Exists(next) ? new DirectoryInfo(next) : new FileInfo(next);
            if (info.LinkTarget is not { } target)
            {
                current = next;
                continue;
            }

            if (++hops > MaxLinkHops)
            {
                throw new IOException($"Too many levels of symbolic links while resolving '{path}'.");
            }

            // Restart from the link target's root, followed by the components not yet processed, so that links
            // inside the target are resolved too.
            var absoluteTarget = Path.GetFullPath(Path.IsPathRooted(target) ? target : Path.Combine(current, target));
            pending = new Queue<string>(Components(absoluteTarget).Concat(pending));
            current = Path.GetPathRoot(absoluteTarget)!;
        }

        return current;
    }

    private static string[] Components(string fullPath) =>
        fullPath[Path.GetPathRoot(fullPath)!.Length..].Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);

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
