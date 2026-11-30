using Barc.Core.Providers;

namespace Barc.Core.Budget;

/// <summary>Why no price is available. Callers must treat every unknown as "no spend permitted".</summary>
public enum PriceUnknownReason
{
    /// <summary>The table has no entry for this provider, model and billing model.</summary>
    NoEntry = 0,

    /// <summary>Entries exist, but none is effective yet at the requested instant.</summary>
    NotYetEffective = 1,

    /// <summary>Entries exist, but all have expired at the requested instant.</summary>
    Expired = 2,

    /// <summary>The usage contains a non-zero quantity in a dimension the price does not cover.</summary>
    DimensionUnpriced = 3,

    /// <summary>The usage does not report a quantity needed to compute the cost.</summary>
    UsageUnknown = 4,
}

/// <summary>
/// The price of one model under one billing model during one half-open UTC interval <c>[EffectiveFrom, EffectiveUntil)</c>.
/// Token prices are per million tokens; absent dimensions are unpriced (never zero).
/// </summary>
public sealed record ModelPrice
{
    /// <summary>Gets the provider id.</summary>
    public required string Provider { get; init; }

    /// <summary>Gets the opaque model id (compared ordinally).</summary>
    public required string Model { get; init; }

    /// <summary>Gets the billing model the price applies to.</summary>
    public required BillingModel Billing { get; init; }

    /// <summary>Gets the inclusive start of the effective interval.</summary>
    public required DateTimeOffset EffectiveFrom { get; init; }

    /// <summary>Gets the exclusive end of the effective interval, or <see langword="null"/> if open-ended.</summary>
    public DateTimeOffset? EffectiveUntil { get; init; }

    /// <summary>Gets the currency.</summary>
    public required string Currency { get; init; }

    /// <summary>Gets prices per million tokens by dimension (<see cref="UsageDimension.Request"/> is not used here).</summary>
    public required IReadOnlyDictionary<UsageDimension, decimal> PerMillionTokens { get; init; }

    /// <summary>Gets the fixed charge per request.</summary>
    public decimal PerRequest { get; init; }

    /// <summary>Gets the operator-chosen version of the table the price comes from.</summary>
    public required string TableVersion { get; init; }

    /// <summary>Returns <see langword="true"/> if the price is effective at <paramref name="at"/>.</summary>
    /// <param name="at">The instant.</param>
    public bool IsEffectiveAt(DateTimeOffset at) => EffectiveFrom <= at && (EffectiveUntil is null || at < EffectiveUntil);
}

/// <summary>The result of a price lookup: a price, or a definite reason why there is none.</summary>
public abstract record PriceLookup
{
    /// <summary>A price was found.</summary>
    /// <param name="Price">The price.</param>
    public sealed record Found(ModelPrice Price) : PriceLookup;

    /// <summary>No price is available; spending must not proceed.</summary>
    /// <param name="Reason">Why.</param>
    public sealed record Unknown(PriceUnknownReason Reason) : PriceLookup;
}

/// <summary>An operator-supplied price table.</summary>
public interface IPriceTable
{
    /// <summary>Gets the operator-chosen table version, recorded on every estimate.</summary>
    string Version { get; }

    /// <summary>Gets the table currency.</summary>
    string Currency { get; }

    /// <summary>Returns the price in effect at <paramref name="at"/>, or why there is none.</summary>
    /// <param name="provider">The provider id.</param>
    /// <param name="model">The model id.</param>
    /// <param name="billing">The billing model.</param>
    /// <param name="at">The instant.</param>
    PriceLookup TryGetPrice(string provider, string model, BillingModel billing, DateTimeOffset at);
}

/// <summary>An immutable, validated price table. Rejects overlapping intervals for the same key and mixed currencies.</summary>
public sealed class PriceTable : IPriceTable
{
    private readonly Dictionary<(string Provider, string Model, BillingModel Billing), ModelPrice[]> _prices;

    /// <summary>Initializes the table.</summary>
    /// <param name="version">The operator-chosen version.</param>
    /// <param name="currency">The single currency of every price.</param>
    /// <param name="prices">The prices.</param>
    /// <param name="sourceHash">SHA-256 of the source file, for audit.</param>
    /// <exception cref="ArgumentException">Prices overlap, use another currency, or are negative.</exception>
    public PriceTable(string version, string currency, IEnumerable<ModelPrice> prices, string? sourceHash = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        ArgumentNullException.ThrowIfNull(prices);
        if (!Money.IsValidCurrency(currency))
        {
            throw new ArgumentException($"'{currency}' is not a valid currency.", nameof(currency));
        }

        var list = prices.ToList();
        foreach (var price in list)
        {
            if (price.Currency != currency)
            {
                throw new ArgumentException($"Price for {price.Provider}/{price.Model} is in {price.Currency}; the table is in {currency}.", nameof(prices));
            }

            if (price.PerRequest < 0 || price.PerMillionTokens.Values.Any(v => v < 0))
            {
                throw new ArgumentException($"Price for {price.Provider}/{price.Model} is negative.", nameof(prices));
            }

            if (price.EffectiveUntil is { } until && until <= price.EffectiveFrom)
            {
                throw new ArgumentException($"Price for {price.Provider}/{price.Model} has an empty or inverted interval.", nameof(prices));
            }
        }

        _prices = list
            .GroupBy(p => (p.Provider, p.Model, p.Billing))
            .ToDictionary(g => g.Key, g => g.OrderBy(p => p.EffectiveFrom).ToArray());
        foreach (var (key, entries) in _prices)
        {
            for (var i = 1; i < entries.Length; i++)
            {
                if (entries[i - 1].EffectiveUntil is not { } previousEnd || previousEnd > entries[i].EffectiveFrom)
                {
                    throw new ArgumentException($"Prices for {key.Provider}/{key.Model} ({key.Billing}) have overlapping effective intervals.", nameof(prices));
                }
            }
        }

        Version = version;
        Currency = currency;
        SourceHash = sourceHash;
    }

    /// <inheritdoc />
    public string Version { get; }

    /// <inheritdoc />
    public string Currency { get; }

    /// <summary>Gets the SHA-256 of the source file, if loaded from one.</summary>
    public string? SourceHash { get; }

    /// <summary>Gets every price, ordered by key and start.</summary>
    public IReadOnlyList<ModelPrice> Prices => [.. _prices.Values.SelectMany(p => p)];

    /// <inheritdoc />
    public PriceLookup TryGetPrice(string provider, string model, BillingModel billing, DateTimeOffset at)
    {
        if (!_prices.TryGetValue((provider, model, billing), out var entries))
        {
            return new PriceLookup.Unknown(PriceUnknownReason.NoEntry);
        }

        if (Array.Find(entries, p => p.IsEffectiveAt(at)) is { } price)
        {
            return new PriceLookup.Found(price);
        }

        // Between or after intervals: if anything has already ended, the price expired; otherwise it is not effective yet.
        return new PriceLookup.Unknown(Array.Exists(entries, p => p.EffectiveUntil is { } until && until <= at)
            ? PriceUnknownReason.Expired
            : PriceUnknownReason.NotYetEffective);
    }
}
