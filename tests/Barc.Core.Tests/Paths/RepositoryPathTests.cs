using Barc.Core.Paths;

namespace Barc.Core.Tests.Paths;

public sealed class RepositoryPathTests
{
    [Theory]
    [InlineData("src/app.cs", 2)]
    [InlineData("README.md", 1)]
    [InlineData(".github/workflows/ci.yml", 3)]
    [InlineData("caf\u00e9/na\u00efve.txt", 2)]
    [InlineData("with space/x", 2)]
    public void Valid_paths_are_accepted(string value, int segments)
    {
        var path = RepositoryPath.Create(value);
        Assert.Equal(value, path.Value);
        Assert.Equal(segments, path.Segments.Count);
    }

    [Theory]
    [InlineData("../x")]
    [InlineData("a/../b")]
    [InlineData("a/./b")]
    [InlineData("./a")]
    [InlineData("/etc")]
    [InlineData("C:/x")]
    [InlineData("a\\b")]
    [InlineData("a\0b")]
    [InlineData("a\nb")]
    [InlineData("a//b")]
    [InlineData("a/")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("src/\u212Auth")]
    [InlineData("a\u037Eb")]
    [InlineData("a\u1FEFb")]
    public void Unsafe_or_ambiguous_paths_are_rejected(string? value)
    {
        Assert.False(RepositoryPath.TryCreate(value, out var path, out var error));
        Assert.Null(path);
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Fact]
    public void Overlong_paths_are_rejected() =>
        Assert.False(RepositoryPath.TryCreate(new string('a', RepositoryPath.MaxLength + 1), out _, out _));

    [Fact]
    public void Equality_is_ordinal()
    {
        Assert.Equal(RepositoryPath.Create("src/a"), RepositoryPath.Create("src/a"));
        Assert.NotEqual(RepositoryPath.Create("src/a"), RepositoryPath.Create("Src/a"));
        Assert.NotEqual(RepositoryPath.Create("caf\u00e9"), RepositoryPath.Create("cafe\u0301"));
    }
}
