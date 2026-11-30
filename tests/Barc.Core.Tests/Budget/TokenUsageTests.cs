using Barc.Core.Budget;

namespace Barc.Core.Tests.Budget;

public sealed class TokenUsageTests
{
    [Fact]
    public void Total_sums_the_non_overlapping_components() =>
        Assert.Equal(1000 + 200 + 50 + 300, new TokenUsage(1000, 300, cachedInputTokens: 200, cacheWriteTokens: 50, reasoningTokens: 120).Total);

    [Fact]
    public void Reasoning_tokens_are_part_of_output_and_not_added_again() =>
        Assert.Equal(new TokenUsage(10, 100, 0, 0, reasoningTokens: 0).Total, new TokenUsage(10, 100, 0, 0, reasoningTokens: 90).Total);

    [Theory]
    [InlineData(null, 300L, 0L, 0L)]
    [InlineData(1000L, null, 0L, 0L)]
    [InlineData(1000L, 300L, null, 0L)]
    [InlineData(1000L, 300L, 0L, null)]
    public void Total_is_unknown_when_any_component_is_unknown(long? input, long? output, long? cached, long? cacheWrite) =>
        Assert.Null(new TokenUsage(input, output, cached, cacheWrite).Total);

    [Fact]
    public void Unknown_is_never_treated_as_zero()
    {
        var unknownOutput = new TokenUsage(100, null, 0, 0);
        Assert.Null(unknownOutput.OutputTokens);
        Assert.Null(unknownOutput.Quantity(UsageDimension.Output));
        Assert.Null((unknownOutput + new TokenUsage(1, 1, 0, 0)).OutputTokens);
    }

    [Theory]
    [InlineData(-1L, 0L, 0L, 0L, 0L)]
    [InlineData(0L, -1L, 0L, 0L, 0L)]
    [InlineData(0L, 0L, -1L, 0L, 0L)]
    [InlineData(0L, 0L, 0L, -1L, 0L)]
    [InlineData(0L, 0L, 0L, 0L, -1L)]
    public void Negative_counts_are_rejected(long input, long output, long cached, long cacheWrite, long reasoning) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new TokenUsage(input, output, cached, cacheWrite, reasoning));

    [Fact]
    public void Reasoning_cannot_exceed_output() =>
        Assert.Throws<ArgumentException>(() => new TokenUsage(0, 10, 0, 0, reasoningTokens: 11));

    [Fact]
    public void Usages_add_component_wise() =>
        Assert.Equal(new TokenUsage(3, 30, 5, 7, 9), new TokenUsage(1, 10, 2, 3, 4) + new TokenUsage(2, 20, 3, 4, 5));

    [Theory]
    [InlineData(UsageDimension.Input, 1L)]
    [InlineData(UsageDimension.Output, 2L)]
    [InlineData(UsageDimension.CachedInput, 3L)]
    [InlineData(UsageDimension.CacheWrite, 4L)]
    [InlineData(UsageDimension.Reasoning, 2L)]
    [InlineData(UsageDimension.Request, 1L)]
    public void Every_priceable_dimension_has_a_quantity(UsageDimension dimension, long expected) =>
        Assert.Equal(expected, new TokenUsage(1, 2, 3, 4, 2).Quantity(dimension));

    [Fact]
    public void Formatting_is_culture_invariant_and_shows_unknowns() =>
        Assert.Equal("input=1000000 cached_input=0 cache_write=unknown output=2500 reasoning=unknown", new TokenUsage(1_000_000, 2500, 0).ToString());
}
