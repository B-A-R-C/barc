using Barc.Core.Budget;

namespace Barc.Core.Tests.Budget;

public sealed class MoneyTests
{
    [Fact]
    public void Amounts_in_the_same_currency_add_up() =>
        Assert.Equal(new Money(3.75m, "USD"), new Money(1.25m, "USD") + new Money(2.50m, "USD"));

    [Fact]
    public void Currencies_are_never_converted_implicitly() =>
        Assert.Throws<InvalidOperationException>(() => new Money(1m, "USD") + new Money(1m, "EUR"));

    [Theory]
    [InlineData("usd")]
    [InlineData("US")]
    [InlineData("USDT")]
    [InlineData("")]
    public void Invalid_currency_codes_are_rejected(string currency) =>
        Assert.Throws<ArgumentException>(() => new Money(1m, currency));

    [Fact]
    public void Formatting_is_culture_invariant() =>
        Assert.Equal("1234.50 EUR", new Money(1234.5m, "EUR").ToString());
}
