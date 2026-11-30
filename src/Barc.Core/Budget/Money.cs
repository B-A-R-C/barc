using System.Globalization;

namespace Barc.Core.Budget;

/// <summary>An amount of money in a specific ISO 4217 currency.</summary>
/// <remarks>Arithmetic across currencies is deliberately unsupported; currency conversion is never implicit.</remarks>
public readonly record struct Money
{
    /// <summary>Initializes a new amount.</summary>
    /// <param name="amount">The amount.</param>
    /// <param name="currency">A three-letter uppercase ISO 4217 code.</param>
    public Money(decimal amount, string currency)
    {
        if (!IsValidCurrency(currency))
        {
            throw new ArgumentException($"'{currency}' is not a three-letter uppercase ISO 4217 currency code.", nameof(currency));
        }

        Amount = amount;
        Currency = currency;
    }

    /// <summary>Gets the amount.</summary>
    public decimal Amount { get; }

    /// <summary>Gets the ISO 4217 currency code.</summary>
    public string Currency { get; }

    /// <summary>Returns <see langword="true"/> if <paramref name="currency"/> has the shape of an ISO 4217 code.</summary>
    /// <param name="currency">The candidate code.</param>
    public static bool IsValidCurrency(string? currency) =>
        currency is { Length: 3 } && currency.All(char.IsAsciiLetterUpper);

    /// <summary>Adds two amounts of the same currency.</summary>
    /// <param name="left">The first amount.</param>
    /// <param name="right">The second amount.</param>
    /// <exception cref="InvalidOperationException">The currencies differ.</exception>
    public static Money operator +(Money left, Money right)
    {
        EnsureSameCurrency(left, right);
        return new Money(left.Amount + right.Amount, left.Currency);
    }

    /// <summary>Adds two amounts of the same currency.</summary>
    /// <param name="left">The first amount.</param>
    /// <param name="right">The second amount.</param>
    public static Money Add(Money left, Money right) => left + right;

    /// <inheritdoc />
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Amount:0.00####} {Currency}");

    private static void EnsureSameCurrency(Money left, Money right)
    {
        if (!string.Equals(left.Currency, right.Currency, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Cannot combine amounts in {left.Currency} and {right.Currency}; currency conversion is never implicit.");
        }
    }
}

/// <summary>
/// Distinguishes how trustworthy a cost figure is. Budget enforcement treats these kinds differently and
/// never presents an estimate as an actual charge.
/// </summary>
public enum CostKind
{
    /// <summary>Computed by BARC before or during work from token counts and an operator-supplied price table.</summary>
    Estimated = 0,

    /// <summary>Derived from usage reported by the provider for a request (e.g. token counts in a response).</summary>
    Reported = 1,

    /// <summary>Confirmed by a provider billing record or invoice through a documented integration.</summary>
    Billed = 2,
}
