using System.Globalization;
using Barc.Core.Text;

namespace Barc.Core.Budget;

/// <summary>
/// One cost observation. The <see cref="Kind"/> is mandatory and determines how far the figure can be trusted:
/// an <see cref="CostKind.Estimated"/> amount is never presented or summed as an actual charge.
/// </summary>
public sealed record CostRecord
{
    /// <summary>Initializes a cost record and validates its invariants.</summary>
    /// <param name="kind">How the amount was obtained.</param>
    /// <param name="amount">The amount; never negative.</param>
    /// <param name="usage">The usage the amount refers to, if known.</param>
    /// <param name="providerId">The provider, e.g. <c>anthropic</c>.</param>
    /// <param name="modelId">The model as identified by the provider.</param>
    /// <param name="priceTableVersion">The price table used; required for <see cref="CostKind.Estimated"/> records.</param>
    /// <param name="observedAt">When the cost was observed.</param>
    /// <param name="source">Where the figure came from, e.g. <c>price-table:2026-12-01</c> or <c>provider-response</c>;
    /// required for <see cref="CostKind.Billed"/> records, where it names the billing integration.</param>
    /// <exception cref="ArgumentException">An invariant is violated.</exception>
    public CostRecord(CostKind kind, Money amount, TokenUsage? usage, string providerId, string modelId, string? priceTableVersion, DateTimeOffset observedAt, string? source)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown cost kind.");
        }

        if (amount.Currency is null)
        {
            throw new ArgumentException("An amount with a currency is required.", nameof(amount));
        }

        if (amount.Amount < 0)
        {
            throw new ArgumentException("Cost amounts must not be negative.", nameof(amount));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(providerId);
        ArgumentException.ThrowIfNullOrWhiteSpace(modelId);
        if (kind == CostKind.Estimated && string.IsNullOrWhiteSpace(priceTableVersion))
        {
            throw new ArgumentException("Estimated costs must name the price table version they were computed from.", nameof(priceTableVersion));
        }

        if (kind == CostKind.Billed && string.IsNullOrWhiteSpace(source))
        {
            throw new ArgumentException("Billed costs must name the billing integration they came from.", nameof(source));
        }

        Kind = kind;
        Amount = amount;
        Usage = usage;
        ProviderId = providerId;
        ModelId = modelId;
        PriceTableVersion = priceTableVersion;
        ObservedAt = observedAt;
        Source = source;
    }

    /// <summary>Gets how the amount was obtained.</summary>
    public CostKind Kind { get; }

    /// <summary>Gets the amount.</summary>
    public Money Amount { get; }

    /// <summary>Gets the usage the amount refers to, if known.</summary>
    public TokenUsage? Usage { get; }

    /// <summary>Gets the provider id.</summary>
    public string ProviderId { get; }

    /// <summary>Gets the model id.</summary>
    public string ModelId { get; }

    /// <summary>Gets the price table version, if any.</summary>
    public string? PriceTableVersion { get; }

    /// <summary>Gets when the cost was observed.</summary>
    public DateTimeOffset ObservedAt { get; }

    /// <summary>Gets where the figure came from.</summary>
    public string? Source { get; }

    /// <inheritdoc />
    public override string ToString() => string.Create(
        CultureInfo.InvariantCulture,
        $"{KebabCase.Format(Kind)} {Amount} {ProviderId}/{ModelId}{(PriceTableVersion is null ? string.Empty : $" price-table={PriceTableVersion}")}{(Source is null ? string.Empty : $" source={Source}")}");
}
