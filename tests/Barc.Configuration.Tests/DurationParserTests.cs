using Barc.Configuration.Validation;

namespace Barc.Configuration.Tests;

public sealed class DurationParserTests
{
    [Theory]
    [InlineData("45s", 45)]
    [InlineData("30m", 1800)]
    [InlineData("2h", 7200)]
    [InlineData("366d", 31622400)]
    public void Valid_durations_parse(string text, long seconds)
    {
        Assert.True(DurationParser.TryParse(text, out var duration));
        Assert.Equal(TimeSpan.FromSeconds(seconds), duration);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("m")]
    [InlineData("10")]
    [InlineData("10 m")]
    [InlineData("10M")]
    [InlineData("1w")]
    [InlineData("367d")]
    [InlineData("9999999999s")]
    public void Invalid_durations_do_not_parse(string? text) =>
        Assert.False(DurationParser.TryParse(text, out _));
}
