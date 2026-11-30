using Barc.Core.Budget;
using Barc.Core.Providers;

namespace Barc.Core.Tests.Budget;

public sealed class PricingTests
{
    private static readonly DateTimeOffset From = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Until = new(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static ModelPrice Price(DateTimeOffset from, DateTimeOffset? until, params (UsageDimension Dimension, decimal PerMillion)[] tokens) => new()
    {
        Provider = "anthropic",
        Model = "test-model",
        Billing = BillingModel.ApiUsage,
        EffectiveFrom = from,
        EffectiveUntil = until,
        Currency = "USD",
        PerMillionTokens = tokens.ToDictionary(t => t.Dimension, t => t.PerMillion),
        TableVersion = "test-v1",
    };

    private static ModelPrice Standard => Price(From, Until, (UsageDimension.Input, 3m), (UsageDimension.Output, 15m), (UsageDimension.CachedInput, 0.3m));

    private static decimal Amount(CostEstimate estimate) => Assert.IsType<CostEstimate.Known>(estimate).Record.Amount.Amount;

    // ---- lookup ------------------------------------------------------------------------------------------------

    [Fact]
    public void Intervals_are_half_open()
    {
        var table = new PriceTable("v1", "USD", [Standard]);
        Assert.IsType<PriceLookup.Found>(table.TryGetPrice("anthropic", "test-model", BillingModel.ApiUsage, From));
        Assert.IsType<PriceLookup.Found>(table.TryGetPrice("anthropic", "test-model", BillingModel.ApiUsage, Until.AddTicks(-1)));
        Assert.Equal(new PriceLookup.Unknown(PriceUnknownReason.Expired), table.TryGetPrice("anthropic", "test-model", BillingModel.ApiUsage, Until));
        Assert.Equal(new PriceLookup.Unknown(PriceUnknownReason.NotYetEffective), table.TryGetPrice("anthropic", "test-model", BillingModel.ApiUsage, From.AddTicks(-1)));
    }

    [Fact]
    public void Adjacent_intervals_hand_over_exactly_at_the_boundary()
    {
        var first = Price(From, Until, (UsageDimension.Input, 3m), (UsageDimension.Output, 15m));
        var second = Price(Until, null, (UsageDimension.Input, 2m), (UsageDimension.Output, 10m));
        var table = new PriceTable("v1", "USD", [second, first]);
        var found = Assert.IsType<PriceLookup.Found>(table.TryGetPrice("anthropic", "test-model", BillingModel.ApiUsage, Until));
        Assert.Equal(2m, found.Price.PerMillionTokens[UsageDimension.Input]);
    }

    [Fact]
    public void Missing_keys_are_unknown_and_matching_is_exact()
    {
        var table = new PriceTable("v1", "USD", [Standard]);
        Assert.Equal(new PriceLookup.Unknown(PriceUnknownReason.NoEntry), table.TryGetPrice("anthropic", "Test-Model", BillingModel.ApiUsage, From));
        Assert.Equal(new PriceLookup.Unknown(PriceUnknownReason.NoEntry), table.TryGetPrice("anthropic", "test-model", BillingModel.Subscription, From));
    }

    [Fact]
    public void Overlapping_and_inconsistent_prices_are_rejected()
    {
        Assert.Throws<ArgumentException>(() => new PriceTable("v1", "USD", [Price(From, null), Price(Until, null)]));
        Assert.Throws<ArgumentException>(() => new PriceTable("v1", "EUR", [Standard]));
        Assert.Throws<ArgumentException>(() => new PriceTable("v1", "USD", [Price(Until, From)]));
        Assert.Throws<ArgumentException>(() => new PriceTable("v1", "USD", [Price(From, null, (UsageDimension.Input, -1m))]));
    }

    // ---- estimation --------------------------------------------------------------------------------------------

    [Fact]
    public void Estimates_carry_the_table_version_and_are_estimated()
    {
        var record = Assert.IsType<CostEstimate.Known>(CostEstimator.Estimate(Standard, new TokenUsage(1_000_000, 1_000_000, 0, 0), 1, From)).Record;
        Assert.Equal((CostKind.Estimated, "test-v1", 18m, "USD"), (record.Kind, record.PriceTableVersion, record.Amount.Amount, record.Amount.Currency));
        Assert.Equal("price-table:test-v1", record.Source);
    }

    [Fact]
    public void One_token_rounds_up_to_the_next_micro_unit() =>
        Assert.Equal(0.000003m, Amount(CostEstimator.Estimate(Standard, new TokenUsage(1, 0, 0, 0), 1, From)));

    [Fact]
    public void Sub_micro_amounts_round_up_never_down()
    {
        Assert.Equal(0.000001m, Amount(CostEstimator.Estimate(Standard, new TokenUsage(0, 0, cachedInputTokens: 1, cacheWriteTokens: 0), 1, From)));   // 0.0000003
        Assert.Equal(0.000001m, CostEstimator.RoundUp(0.0000000001m));
        Assert.Equal(0.000002m, CostEstimator.RoundUp(0.0000010001m));
        Assert.Equal(0m, CostEstimator.RoundUp(0m));
    }

    [Fact]
    public void Very_large_counts_do_not_overflow()
    {
        var huge = long.MaxValue / 4;
        var amount = Amount(CostEstimator.Estimate(Standard, new TokenUsage(huge, huge, 0, 0), 1, From));
        Assert.Equal(CostEstimator.RoundUp(huge * 18m / 1_000_000m), amount);
    }

    [Fact]
    public void Unpriced_dimensions_with_usage_make_the_estimate_unknown_not_zero()
    {
        var noCache = Price(From, null, (UsageDimension.Input, 3m), (UsageDimension.Output, 15m));
        Assert.Equal(new CostEstimate.Unknown(PriceUnknownReason.DimensionUnpriced), CostEstimator.Estimate(noCache, new TokenUsage(10, 10, cachedInputTokens: 5, cacheWriteTokens: 0), 1, From));
        Assert.IsType<CostEstimate.Known>(CostEstimator.Estimate(noCache, new TokenUsage(10, 10, 0, 0), 1, From));   // zero usage needs no price
    }

    [Theory]
    [InlineData(null, 10L, 0L, 0L)]
    [InlineData(10L, null, 0L, 0L)]
    [InlineData(10L, 10L, null, 0L)]
    [InlineData(10L, 10L, 0L, null)]
    public void Unknown_quantities_make_the_estimate_unknown(long? input, long? output, long? cached, long? cacheWrite) =>
        Assert.Equal(new CostEstimate.Unknown(PriceUnknownReason.UsageUnknown), CostEstimator.Estimate(Standard, new TokenUsage(input, output, cached, cacheWrite), 1, From));

    [Fact]
    public void Reasoning_tokens_are_output_unless_priced_separately()
    {
        var usage = new TokenUsage(0, 1000, 0, 0, reasoningTokens: 400);
        Assert.Equal(0.015m, Amount(CostEstimator.Estimate(Standard, usage, 1, From)));   // 1000 × 15 / 1M

        var split = Price(From, null, (UsageDimension.Input, 3m), (UsageDimension.Output, 10m), (UsageDimension.Reasoning, 20m));
        Assert.Equal(0.014m, Amount(CostEstimator.Estimate(split, usage, 1, From)));       // 600 × 10 + 400 × 20, per 1M
        Assert.Equal(new CostEstimate.Unknown(PriceUnknownReason.UsageUnknown), CostEstimator.Estimate(split, new TokenUsage(0, 1000, 0, 0), 1, From));
    }

    [Fact]
    public void Per_request_charges_are_added_per_request()
    {
        var withRequest = Standard with { PerRequest = 0.01m };
        Assert.Equal(0.03m, Amount(CostEstimator.Estimate(withRequest, new TokenUsage(0, 0, 0, 0), 3, From)));
    }
}
