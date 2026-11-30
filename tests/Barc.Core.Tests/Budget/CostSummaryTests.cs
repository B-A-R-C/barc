using Barc.Core.Budget;

namespace Barc.Core.Tests.Budget;

public sealed class CostSummaryTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    private static CostRecord Record(CostKind kind, decimal amount, string currency) =>
        new(kind, new Money(amount, currency), null, "p", "m", kind == CostKind.Estimated ? "v1" : null, Now, kind == CostKind.Billed ? "invoice" : null);

    [Fact]
    public void Kinds_and_currencies_are_never_mixed()
    {
        var summary = new CostSummary(
        [
            Record(CostKind.Estimated, 1.00m, "USD"),
            Record(CostKind.Reported, 0.75m, "USD"),
            Record(CostKind.Reported, 0.40m, "EUR"),
            Record(CostKind.Estimated, 2.00m, "USD"),
        ]);

        Assert.Equal(
        [
            new CostBucket(CostKind.Estimated, new Money(3.00m, "USD"), 2),
            new CostBucket(CostKind.Reported, new Money(0.40m, "EUR"), 1),
            new CostBucket(CostKind.Reported, new Money(0.75m, "USD"), 1),
        ],
            summary.Buckets);
        Assert.Equal(new Money(3.00m, "USD"), summary.Total(CostKind.Estimated, "USD"));
        Assert.Null(summary.Total(CostKind.Billed, "USD"));
        Assert.Null(summary.Total(CostKind.Estimated, "EUR"));
    }

    [Fact]
    public void The_api_offers_no_cross_kind_or_cross_currency_total()
    {
        var totals = typeof(CostSummary).GetMethods().Where(m => m.ReturnType == typeof(Money) || m.ReturnType == typeof(Money?)).ToList();
        var total = Assert.Single(totals);
        Assert.Equal([typeof(CostKind), typeof(string)], total.GetParameters().Select(p => p.ParameterType));
    }

    [Fact]
    public void Summing_money_across_currencies_throws() =>
        Assert.Throws<InvalidOperationException>(() => new Money(1m, "USD") + new Money(1m, "EUR"));

    [Fact]
    public void An_empty_summary_has_no_buckets() => Assert.Empty(new CostSummary([]).Buckets);
}
