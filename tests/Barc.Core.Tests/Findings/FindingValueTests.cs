using Barc.Core.Findings;

namespace Barc.Core.Tests.Findings;

public sealed class FindingValueTests
{
    [Theory]
    [InlineData("duplication")]
    [InlineData("technical-debt")]
    [InlineData("a1-b2")]
    public void Valid_categories_are_accepted(string value) =>
        Assert.Equal(value, new FindingCategory(value).Value);

    [Theory]
    [InlineData("")]
    [InlineData("Duplication")]
    [InlineData("tech_debt")]
    [InlineData("-leading")]
    [InlineData("trailing-")]
    [InlineData("double--dash")]
    [InlineData("1st")]
    public void Invalid_categories_are_rejected(string value) =>
        Assert.Throws<ArgumentException>(() => new FindingCategory(value));

    [Fact]
    public void Well_known_categories_are_unique() =>
        Assert.Equal(FindingCategory.WellKnown.Count, FindingCategory.WellKnown.Distinct().Count());

    [Fact]
    public void Fingerprints_round_trip()
    {
        var text = "fp1:" + new string('a', 64);
        Assert.Equal(text, FindingFingerprint.Parse(text).Value);
    }

    [Theory]
    [InlineData("fp0:aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData("fp1:AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("fp1:abc")]
    [InlineData("sha256:aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData("")]
    public void Malformed_fingerprints_are_rejected(string text)
    {
        Assert.False(FindingFingerprint.TryParse(text, out _));
        Assert.Throws<FormatException>(() => FindingFingerprint.Parse(text));
    }
}
