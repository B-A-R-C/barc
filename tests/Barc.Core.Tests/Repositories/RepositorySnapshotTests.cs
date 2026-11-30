using System.Text;
using Barc.Core.Paths;
using Barc.Core.Repositories;

namespace Barc.Core.Tests.Repositories;

public sealed class RepositorySnapshotTests
{
    internal const string ConfigHash = "sha256:2368e3ac699ea2db90fa471e3dbb93160ac65979af2bd9592fdc3e20672d89ea";
    internal const string PolicyHash = "sha256:823412d1eacb67956220e532959f0104603057c88704863ca38e7cd188fda812";
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    internal static RepositorySnapshot Snapshot(string commit = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", string branch = "main", string configuration = ConfigHash, string policy = PolicyHash, string repository = "b-a-r-c/barc") =>
        new(RepositoryPath.Create(repository), branch, CommitId.Parse(commit), configuration, policy, Now);

    [Theory]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", "main", "snap1:ab8535aff4ae6035645863edbabea342df380367c3217b23551559fd4902dfb5")]
    [InlineData("0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef", "feature/é-ü", "snap1:5dc3e45918a2c8013469560fe019018ba0219f585a0244bbe54632685c42cd4a")]
    public void Golden_snapshot_ids(string commit, string branch, string expected) =>
        Assert.Equal(expected, Snapshot(commit, branch).Id.Value);

    [Fact]
    public void Capture_time_is_not_part_of_the_identity()
    {
        var a = Snapshot();
        var b = new RepositorySnapshot(a.Repository, a.Branch, a.Commit, a.ConfigurationHash, a.PolicyHash, a.CapturedAt.AddDays(3));
        Assert.Equal(a.Id, b.Id);
    }

    [Fact]
    public void Every_identity_field_changes_the_id()
    {
        var baseline = Snapshot().Id;
        var other = "sha256:" + new string('0', 64);
        Assert.NotEqual(baseline, Snapshot(commit: new string('b', 40)).Id);
        Assert.NotEqual(baseline, Snapshot(branch: "develop").Id);
        Assert.NotEqual(baseline, Snapshot(configuration: other).Id);
        Assert.NotEqual(baseline, Snapshot(policy: other).Id);
        Assert.NotEqual(baseline, Snapshot(repository: "b-a-r-c/other").Id);
    }

    [Fact]
    public void Uppercase_commits_normalize_to_the_same_snapshot() =>
        Assert.Equal(Snapshot().Id, Snapshot(commit: new string('A', 40)).Id);

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]       // 39
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]     // 41
    [InlineData("gaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData("--upload-pack=xaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData("HEAD")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa\n")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa ")]
    [InlineData("ａaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]       // full-width
    public void Invalid_commit_ids_are_rejected(string text)
    {
        Assert.False(CommitId.TryParse(text, out _));
        Assert.Throws<FormatException>(() => CommitId.Parse(text));
    }

    [Fact]
    public void Default_commit_is_rejected() =>
        Assert.Throws<ArgumentException>(() => new RepositorySnapshot(RepositoryPath.Create("o/r"), "main", default, ConfigHash, PolicyHash, Now));

    [Theory]
    [InlineData("")]
    [InlineData("-main")]
    [InlineData("/main")]
    [InlineData("main/")]
    [InlineData("a..b")]
    [InlineData("a//b")]
    [InlineData("a b")]
    [InlineData("a\tb")]
    [InlineData("a~1")]
    [InlineData("a^")]
    [InlineData("a:b")]
    [InlineData("a?")]
    [InlineData("a*")]
    [InlineData("a[b")]
    [InlineData("a\\b")]
    [InlineData("a@{1}")]
    [InlineData("main.lock")]
    [InlineData(".hidden")]
    [InlineData("main.")]
    public void Invalid_branches_are_rejected(string branch)
    {
        Assert.False(RepositorySnapshot.IsValidBranch(branch));
        Assert.Throws<ArgumentException>(() => Snapshot(branch: branch));
    }

    [Theory]
    [InlineData("main")]
    [InlineData("release/1.2")]
    [InlineData("claude/upbeat-cannon-3lnoby")]
    [InlineData("feature/é")]
    public void Valid_branches_are_accepted(string branch) => Assert.True(RepositorySnapshot.IsValidBranch(branch));

    [Theory]
    [InlineData("")]
    [InlineData("sha256:")]
    [InlineData("sha1:aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData("sha256:AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("sha256:aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public void Malformed_hashes_are_rejected(string hash)
    {
        Assert.Throws<ArgumentException>(() => Snapshot(configuration: hash));
        Assert.Throws<ArgumentException>(() => Snapshot(policy: hash));
    }

    [Fact]
    public void Snapshot_ids_round_trip_and_reject_other_text()
    {
        var id = Snapshot().Id;
        Assert.Equal(id, SnapshotId.Parse(id.Value));
        Assert.False(SnapshotId.TryParse("snap-1", out _));
        Assert.False(SnapshotId.TryParse(null, out _));
        Assert.False(SnapshotId.TryParse(id.Value.ToUpperInvariant(), out _));
        Assert.False(SnapshotId.TryParse("snap2:" + id.Value[6..], out _));
        Assert.False(SnapshotId.TryParse(id.Value + "0", out _));
        Assert.Throws<FormatException>(() => SnapshotId.Parse("sha256:" + new string('a', 64)));
    }

    [Fact]
    public void Configuration_hash_golden_vector_is_order_independent()
    {
        var files = new (RepositoryPath, ReadOnlyMemory<byte>)[]
        {
            (RepositoryPath.Create(".barc/tasks/b.yaml"), Encoding.UTF8.GetBytes("b: 2\n")),
            (RepositoryPath.Create(".barc/config.yaml"), Encoding.UTF8.GetBytes("version: 1\n")),
        };
        Assert.Equal(ConfigHash, ConfigurationHash.Compute(files));
        Assert.Equal(ConfigHash, ConfigurationHash.Compute(files.Reverse()));
    }

    [Fact]
    public void Configuration_hash_of_no_files_is_well_defined() =>
        Assert.Equal("sha256:e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", ConfigurationHash.Compute([]));

    [Fact]
    public void Configuration_hash_changes_with_any_byte_or_path()
    {
        var a = ConfigurationHash.Compute([(RepositoryPath.Create(".barc/config.yaml"), Encoding.UTF8.GetBytes("version: 1\n"))]);
        var b = ConfigurationHash.Compute([(RepositoryPath.Create(".barc/config.yaml"), Encoding.UTF8.GetBytes("version: 1\r\n"))]);
        var c = ConfigurationHash.Compute([(RepositoryPath.Create(".barc/tasks/config.yaml"), Encoding.UTF8.GetBytes("version: 1\n"))]);
        Assert.Equal(3, new[] { a, b, c }.Distinct().Count());
    }

    [Theory]
    [InlineData("src/a.cs")]
    [InlineData(".barc/policy.yaml")]
    [InlineData(".barc/config.yml")]
    public void Configuration_hash_refuses_other_files(string path) =>
        Assert.Throws<ArgumentException>(() => ConfigurationHash.Compute([(RepositoryPath.Create(path), ReadOnlyMemory<byte>.Empty)]));

    [Fact]
    public void Configuration_hash_refuses_duplicates()
    {
        var path = RepositoryPath.Create(".barc/config.yaml");
        Assert.Throws<ArgumentException>(() => ConfigurationHash.Compute([(path, ReadOnlyMemory<byte>.Empty), (path, ReadOnlyMemory<byte>.Empty)]));
    }
}
