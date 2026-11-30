using Barc.Core.Paths;

namespace Barc.Core.Tests.Paths;

public sealed class WritablePathPolicyTests
{
    private static readonly string[] SegmentPool =
        ["src", "docs", ".git", ".github", ".barc", ".gitattributes", ".gitmodules", "workflows", "a", "b.cs", "hooks", "config", ".env"];

    private static WritablePathPolicy Policy(string[] allowed, string[] forbidden) =>
        new(PathPatternSet.Compile(allowed), PathPatternSet.Compile(forbidden));

    [Theory]
    [InlineData("src/app.cs", true)]
    [InlineData("src/secrets/key.pem", false)]
    [InlineData("docs/index.md", false)]
    [InlineData("src/.gitattributes", false)]
    [InlineData("src/vendor/.git/config", false)]
    public void Forbidden_and_protected_override_allowed(string path, bool writable) =>
        Assert.Equal(writable, Policy(["src/**"], ["src/secrets/**"]).IsWritable(RepositoryPath.Create(path)));

    [Theory]
    [InlineData(".barc/config.yaml")]
    [InlineData(".github/workflows/ci.yml")]
    [InlineData(".git/config")]
    [InlineData(".gitmodules")]
    [InlineData(".gitattributes")]
    [InlineData("deep/dir/.gitattributes")]
    [InlineData("deep/dir/.git/hooks/pre-commit")]
    public void Protected_paths_are_never_writable_even_when_explicitly_allowed(string path) =>
        Assert.False(Policy(["**", path, ".barc/**", ".github/**", "**/.git/**"], []).IsWritable(RepositoryPath.Create(path)));

    [Fact]
    public void Nothing_is_writable_without_allowed_patterns() =>
        Assert.False(Policy([], []).IsWritable(RepositoryPath.Create("src/app.cs")));

    [Fact]
    public void Protected_paths_are_never_writable_for_random_paths_and_policies()
    {
        // Property-style check with a fixed seed: whatever the allowed/forbidden sets, a path the protected set
        // matches is never writable, and the answer always equals the documented precedence formula.
        var random = new Random(20261130);
        var allowedPool = new[] { "**", "src/**", "*", "**/*", ".github/**", ".barc/**", "**/.git/**", "**/hooks/**", "*/*" };
        var forbiddenPool = new[] { "docs/**", "**/*.cs", "a/**" };
        for (var i = 0; i < 5000; i++)
        {
            var path = RepositoryPath.Create(string.Join('/', Enumerable.Range(0, random.Next(1, 6)).Select(_ => SegmentPool[random.Next(SegmentPool.Length)])));
            var allowed = allowedPool.Where(_ => random.Next(2) == 0).ToArray();
            var forbidden = forbiddenPool.Where(_ => random.Next(3) == 0).ToArray();
            var policy = Policy(allowed, forbidden);

            var expected = !ProtectedPaths.IsProtected(path) && !policy.Forbidden.IsMatch(path) && policy.Allowed.IsMatch(path);
            Assert.Equal(expected, policy.IsWritable(path));
            if (ProtectedPaths.IsProtected(path))
            {
                Assert.False(policy.IsWritable(path), $"Protected path {path} was writable.");
            }
        }
    }

    [Theory]
    [InlineData(".barc/**", true)]
    [InlineData(".github/workflows/ci.yml", true)]
    [InlineData(".github/*", true)]
    [InlineData(".git/config", true)]
    [InlineData("vendor/.git/**", true)]
    [InlineData("**/.gitattributes", true)]
    [InlineData(".gitmodules", true)]
    [InlineData(".git*", true)]
    [InlineData("**", false)]
    [InlineData("*", false)]
    [InlineData("src/**", false)]
    [InlineData("*/.github/**", false)]
    [InlineData(".githubx/**", false)]
    public void Explicit_targeting_of_protected_paths_is_detected(string pattern, bool targets) =>
        Assert.Equal(targets, ProtectedPaths.IsTargetedBy(PathPattern.Compile(pattern)));

    [Fact]
    public void Scope_requires_an_include_and_no_exclude()
    {
        var scope = new PathScope(PathPatternSet.Compile(["src/**", "*.md"]), PathPatternSet.Compile(["src/generated/**"]));
        Assert.True(scope.Contains(RepositoryPath.Create("src/a.cs")));
        Assert.True(scope.Contains(RepositoryPath.Create("README.md")));
        Assert.False(scope.Contains(RepositoryPath.Create("src/generated/a.cs")));
        Assert.False(scope.Contains(RepositoryPath.Create("docs/README.md")));
        Assert.False(new PathScope(PathPatternSet.Empty, PathPatternSet.Empty).Contains(RepositoryPath.Create("a")));
    }
}
