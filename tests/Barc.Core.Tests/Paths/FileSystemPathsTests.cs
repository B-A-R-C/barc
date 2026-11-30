using Barc.Core.Paths;

namespace Barc.Core.Tests.Paths;

public sealed class FileSystemPathsTests : IDisposable
{
    private readonly string _base = Directory.CreateTempSubdirectory("barc-fs-").FullName;

    public void Dispose() => Directory.Delete(_base, recursive: true);

    [Fact]
    public void Plain_paths_inside_and_outside_are_classified()
    {
        var root = Directory.CreateDirectory(Path.Combine(_base, "repo")).FullName;
        Assert.True(FileSystemPaths.IsInside(Path.Combine(root, "a", "b.yaml"), root));
        Assert.True(FileSystemPaths.IsInside(root, root));
        Assert.False(FileSystemPaths.IsInside(Path.Combine(_base, "repo-other", "x"), root));
        Assert.False(FileSystemPaths.IsInside(Path.Combine(root, "..", "x"), root));
    }

    [Fact]
    public void Link_targets_are_resolved_through_further_links()
    {
        // Reproduces the macOS layout where /var is a symlink to /private/var: the repository is addressed through
        // a directory link, and a file link outside the repository points into it through the same directory link.
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Creating symbolic links needs extra privileges on Windows.");
        var real = Directory.CreateDirectory(Path.Combine(_base, "private", "var")).FullName;
        var alias = Path.Combine(_base, "var");
        Directory.CreateSymbolicLink(alias, real);
        var repository = Directory.CreateDirectory(Path.Combine(alias, "repo")).FullName;
        var target = Path.Combine(repository, "policy.yaml");
        File.WriteAllText(target, "schema_version: 1\n");
        var link = Path.Combine(alias, "ops-policy.yaml");
        File.CreateSymbolicLink(link, target);

        Assert.True(FileSystemPaths.IsInside(link, repository));
        Assert.True(FileSystemPaths.IsInside(link, Path.Combine(real, "repo")));
        // The temporary directory itself may sit behind a link (macOS: /var -> /private/var), so compare with the
        // fully resolved location of the real directory.
        Assert.Equal(Path.Combine(FileSystemPaths.ResolveReal(real), "repo", "policy.yaml"), FileSystemPaths.ResolveReal(link));
    }

    [Fact]
    public void Relative_link_targets_are_resolved_from_the_link_directory()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Creating symbolic links needs extra privileges on Windows.");
        var repository = Directory.CreateDirectory(Path.Combine(_base, "repo")).FullName;
        File.WriteAllText(Path.Combine(repository, "policy.yaml"), "x");
        var link = Path.Combine(_base, "relative-link.yaml");
        File.CreateSymbolicLink(link, Path.Combine("repo", "policy.yaml"));

        Assert.True(FileSystemPaths.IsInside(link, repository));
    }

    [Fact]
    public void Link_cycles_do_not_hang()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Creating symbolic links needs extra privileges on Windows.");
        var a = Path.Combine(_base, "a");
        var b = Path.Combine(_base, "b");
        File.CreateSymbolicLink(a, b);
        File.CreateSymbolicLink(b, a);
        Assert.Throws<IOException>(() => FileSystemPaths.ResolveReal(a));
    }
}
