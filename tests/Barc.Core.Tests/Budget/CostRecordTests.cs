using System.Globalization;
using Barc.Core.Budget;

namespace Barc.Core.Tests.Budget;

public sealed class CostRecordTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    private static CostRecord Record(CostKind kind, decimal amount = 0.42m, string? priceTable = "2026-12-01", string? source = null) =>
        new(kind, new Money(amount, "USD"), new TokenUsage(1000, 200, 0, 0), "anthropic", "model-x", priceTable, Now, source);

    [Fact]
    public void Estimated_records_require_a_price_table_version() =>
        Assert.Throws<ArgumentException>(() => Record(CostKind.Estimated, priceTable: null));

    [Fact]
    public void Reported_records_do_not_need_a_price_table_version() =>
        Assert.Null(Record(CostKind.Reported, priceTable: null, source: "provider-response").PriceTableVersion);

    [Fact]
    public void Billed_records_require_a_billing_source()
    {
        Assert.Throws<ArgumentException>(() => Record(CostKind.Billed, priceTable: null));
        Assert.Equal("invoice-api", Record(CostKind.Billed, priceTable: null, source: "invoice-api").Source);
    }

    [Fact]
    public void Negative_amounts_are_rejected() =>
        Assert.Throws<ArgumentException>(() => Record(CostKind.Reported, amount: -0.01m));

    [Fact]
    public void Default_money_is_rejected() =>
        Assert.Throws<ArgumentException>(() => new CostRecord(CostKind.Reported, default, null, "p", "m", null, Now, null));

    [Theory]
    [InlineData("", "m")]
    [InlineData("p", " ")]
    public void Provider_and_model_are_required(string provider, string model) =>
        Assert.ThrowsAny<ArgumentException>(() => new CostRecord(CostKind.Reported, new Money(1m, "USD"), null, provider, model, null, Now, null));

    [Fact]
    public void Formatting_is_culture_invariant()
    {
        // BARC runs with invariant globalization (BARC-002), so no culture (de-DE, en-US, …) can be selected and
        // formatting cannot vary by machine. The assertions pin the invariant format.
        Assert.True(AppContext.TryGetSwitch("System.Globalization.Invariant", out var invariant) && invariant);
        Assert.Throws<CultureNotFoundException>(() => CultureInfo.GetCultureInfo("de-DE"));
        Assert.Equal("estimated 1234.50 USD anthropic/model-x price-table=2026-12-01", Record(CostKind.Estimated, amount: 1234.5m).ToString());
    }
}
