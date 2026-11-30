using Barc.Core.Paths;
using Barc.Core.Repositories;
using static Barc.Core.Tests.Repositories.RepositorySnapshotTests;

namespace Barc.Core.Tests.Repositories;

public sealed class StalenessEvaluatorTests
{
    private const string Head = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
    private static readonly PathPatternSet Scope = PathPatternSet.Compile(["src/Payments/**", "tests/Payments/**"]);

    public static TheoryData<string, string[]?, Staleness> Cases() => new()
    {
        // current head, changed paths (null = unknown), expected
        { "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", [], Staleness.Fresh },
        { "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", null, Staleness.Fresh },
        { Head, [], Staleness.StaleButCompatible },
        { Head, ["README.md"], Staleness.StaleButCompatible },
        { Head, ["src/Orders/Order.cs", "docs/x.md"], Staleness.StaleButCompatible },
        { Head, ["src/PaymentsX/a.cs"], Staleness.StaleButCompatible },
        { Head, ["src/Payments/Gateway.cs"], Staleness.Stale },
        { Head, ["README.md", "tests/Payments/deep/GatewayTests.cs"], Staleness.Stale },
        { Head, null, Staleness.Stale },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void Head_movement_is_classified_by_scope(string head, string[]? changed, Staleness expected)
    {
        var result = StalenessEvaluator.Evaluate(Snapshot(), Snapshot(commit: head), changed?.Select(RepositoryPath.Create).ToList(), Scope);
        Assert.Equal(expected, result.Staleness);
        Assert.Equal(expected != Staleness.Stale, result.PermitsExecution);
        Assert.False(string.IsNullOrWhiteSpace(result.Reason));
    }

    public static TheoryData<string> DifferentIdentities() => ["configuration", "policy", "branch", "repository"];

    [Theory]
    [MemberData(nameof(DifferentIdentities))]
    public void Configuration_policy_branch_or_repository_changes_are_always_stale(string field)
    {
        var other = "sha256:" + new string('0', 64);
        var current = field switch
        {
            "configuration" => Snapshot(configuration: other),
            "policy" => Snapshot(policy: other),
            "branch" => Snapshot(branch: "develop"),
            _ => Snapshot(repository: "b-a-r-c/other"),
        };

        // Even on the same commit with no changed paths at all.
        var result = StalenessEvaluator.Evaluate(Snapshot(), current, [], Scope);
        Assert.Equal(Staleness.Stale, result.Staleness);
        Assert.False(result.PermitsExecution);
    }

    [Fact]
    public void Configuration_change_wins_over_compatible_head_movement()
    {
        var current = Snapshot(commit: Head, configuration: "sha256:" + new string('1', 64));
        Assert.Equal(Staleness.Stale, StalenessEvaluator.Evaluate(Snapshot(), current, [RepositoryPath.Create("README.md")], Scope).Staleness);
    }

    [Fact]
    public void Empty_scope_never_conflicts()
    {
        var result = StalenessEvaluator.Evaluate(Snapshot(), Snapshot(commit: Head), [RepositoryPath.Create("src/Payments/Gateway.cs")], PathPatternSet.Empty);
        Assert.Equal(Staleness.StaleButCompatible, result.Staleness);
    }

    [Fact]
    public void Stale_reason_names_the_conflicting_path()
    {
        var result = StalenessEvaluator.Evaluate(Snapshot(), Snapshot(commit: Head), [RepositoryPath.Create("src/Payments/Gateway.cs")], Scope);
        Assert.Contains("src/Payments/Gateway.cs", result.Reason, StringComparison.Ordinal);
    }
}
