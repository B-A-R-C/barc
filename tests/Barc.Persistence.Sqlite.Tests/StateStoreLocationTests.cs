using Barc.Core.Persistence;

namespace Barc.Persistence.Sqlite.Tests;

public sealed class StateStoreLocationTests
{
    private static readonly string Repository = Path.Combine(Path.GetTempPath(), "barc-location-test", "repo");

    [Fact]
    public void Explicit_paths_take_precedence_over_the_environment()
    {
        var explicitPath = Path.Combine(Path.GetTempPath(), "explicit.db");
        Assert.Equal(Path.GetFullPath(explicitPath), StateStoreLocation.Resolve(explicitPath, Path.Combine(Path.GetTempPath(), "env.db"), Repository, "o/r"));
    }

    [Fact]
    public void The_environment_takes_precedence_over_the_default()
    {
        var environmentPath = Path.Combine(Path.GetTempPath(), "env.db");
        Assert.Equal(Path.GetFullPath(environmentPath), StateStoreLocation.Resolve(null, environmentPath, Repository, "o/r"));
    }

    [Fact]
    public void The_default_is_a_per_repository_file_in_the_user_state_directory()
    {
        var path = StateStoreLocation.Resolve(null, null, Repository, "B-A-R-C/barc");
        Assert.Equal(Path.Combine(StateStoreLocation.DefaultDirectory(), "B-A-R-C_barc.db"), path);
        Assert.False(StateStoreLocation.IsInside(path, Path.GetFullPath(Repository)));
    }

    [Theory]
    [InlineData("state.db")]
    [InlineData(".barc/state/state.db")]
    [InlineData("deep/er/state.db")]
    [InlineData("sub/../state.db")]
    public void Paths_inside_the_repository_are_rejected(string relative)
    {
        var inside = Path.Combine(Repository, relative);
        Assert.Throws<StateStoreUnavailableException>(() => StateStoreLocation.Resolve(inside, null, Repository, "o/r"));
        Assert.Throws<StateStoreUnavailableException>(() => StateStoreLocation.Resolve(null, inside, Repository, "o/r"));
    }

    [Fact]
    public void Sibling_directories_with_a_common_prefix_are_not_inside() =>
        Assert.False(StateStoreLocation.IsInside(Path.GetFullPath(Repository + "-state/x.db"), Path.GetFullPath(Repository)));

    [Theory]
    [InlineData("../../etc/passwd", "_.._etc_passwd.db")]
    [InlineData("...", "repository.db")]
    [InlineData("owner/name", "owner_name.db")]
    public void Repository_ids_are_sanitized_into_file_names(string id, string expected) =>
        Assert.Equal(expected, StateStoreLocation.FileName(id));
}
