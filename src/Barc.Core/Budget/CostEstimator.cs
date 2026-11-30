namespace Barc.Core.Budget;

/// <summary>The result of an estimate: an <see cref="CostKind.Estimated"/> cost record, or why it cannot be computed.</summary>
public abstract record CostEstimate
{
    /// <summary>An estimate.</summary>
    /// <param name="Record">The estimated cost record.</param>
    public sealed record Known(CostRecord Record) : CostEstimate;

    /// <summary>No estimate is possible; spending must not proceed.</summary>
    /// <param name="Reason">Why.</param>
    public sealed record Unknown(PriceUnknownReason Reason) : CostEstimate;
}

/// <summary>
/// Turns token usage into an estimated cost. Biased against under-estimation: unknown quantities or unpriced
/// dimensions make the estimate unknown (never zero), and results are rounded <em>up</em> to 6 decimal places.
/// </summary>
/// <remarks>
/// Billable dimensions are input, cached input, cache write and output (<see cref="TokenUsage"/> contract). Reasoning
/// tokens are part of output: they are charged at the output price unless the table prices
/// <see cref="UsageDimension.Reasoning"/> separately, in which case reasoning tokens use that price and the remaining
/// output tokens the output price.
/// </remarks>
public static class CostEstimator
{
    private const decimal TokensPerPriceUnit = 1_000_000m;
    private const int Scale = 6;

    private static readonly UsageDimension[] Billable = [UsageDimension.Input, UsageDimension.CachedInput, UsageDimension.CacheWrite, UsageDimension.Output];

    /// <summary>Estimates the cost of <paramref name="usage"/> at <paramref name="price"/>.</summary>
    /// <param name="price">The price in effect.</param>
    /// <param name="usage">The usage.</param>
    /// <param name="requests">How many requests the usage covers (per-request charges).</param>
    /// <param name="observedAt">When the estimate is made.</param>
    public static CostEstimate Estimate(ModelPrice price, TokenUsage usage, int requests, DateTimeOffset observedAt)
    {
        ArgumentNullException.ThrowIfNull(price);
        ArgumentOutOfRangeException.ThrowIfNegative(requests);

        var total = price.PerRequest * requests;
        foreach (var dimension in Billable)
        {
            if (usage.Quantity(dimension) is not { } quantity)
            {
                return new CostEstimate.Unknown(PriceUnknownReason.UsageUnknown);
            }

            if (quantity == 0)
            {
                continue;
            }

            if (!price.PerMillionTokens.TryGetValue(dimension, out var perMillion))
            {
                return new CostEstimate.Unknown(PriceUnknownReason.DimensionUnpriced);
            }

            if (dimension == UsageDimension.Output && price.PerMillionTokens.TryGetValue(UsageDimension.Reasoning, out var reasoningPrice))
            {
                // Reasoning is a subset of output; with a separate reasoning price, split instead of double-charging.
                if (usage.ReasoningTokens is not { } reasoning)
                {
                    return new CostEstimate.Unknown(PriceUnknownReason.UsageUnknown);
                }

                total += ((quantity - reasoning) * perMillion / TokensPerPriceUnit) + (reasoning * reasoningPrice / TokensPerPriceUnit);
            }
            else
            {
                total += quantity * perMillion / TokensPerPriceUnit;
            }
        }

        var rounded = RoundUp(total);
        return new CostEstimate.Known(new CostRecord(
            CostKind.Estimated,
            new Money(rounded, price.Currency),
            usage,
            price.Provider,
            price.Model,
            price.TableVersion,
            observedAt,
            $"price-table:{price.TableVersion}"));
    }

    /// <summary>Rounds up (toward positive infinity) to 6 decimal places.</summary>
    /// <param name="value">A non-negative amount.</param>
    public static decimal RoundUp(decimal value) => decimal.Round(value, Scale, MidpointRounding.ToPositiveInfinity);
}
