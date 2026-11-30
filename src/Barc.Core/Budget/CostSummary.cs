namespace Barc.Core.Budget;

/// <summary>Total cost of one kind in one currency.</summary>
/// <param name="Kind">The cost kind.</param>
/// <param name="Total">The total amount.</param>
/// <param name="RecordCount">How many records contributed.</param>
public sealed record CostBucket(CostKind Kind, Money Total, int RecordCount);

/// <summary>
/// A read model that totals cost records per (<see cref="CostKind"/>, currency). It deliberately offers no total across
/// kinds or currencies: an estimate plus a reported charge is not a meaningful number, and currencies are never converted.
/// </summary>
public sealed class CostSummary
{
    private readonly Dictionary<(CostKind Kind, string Currency), CostBucket> _buckets = [];

    /// <summary>Builds a summary from records.</summary>
    /// <param name="records">The records to total.</param>
    public CostSummary(IEnumerable<CostRecord> records)
    {
        ArgumentNullException.ThrowIfNull(records);
        foreach (var record in records)
        {
            ArgumentNullException.ThrowIfNull(record, nameof(records));
            var key = (record.Kind, record.Amount.Currency);
            _buckets[key] = _buckets.TryGetValue(key, out var bucket)
                ? bucket with { Total = bucket.Total + record.Amount, RecordCount = bucket.RecordCount + 1 }
                : new CostBucket(record.Kind, record.Amount, 1);
        }
    }

    /// <summary>Gets every (kind, currency) bucket, ordered by kind then currency.</summary>
    public IReadOnlyList<CostBucket> Buckets =>
        [.. _buckets.Values.OrderBy(b => b.Kind).ThenBy(b => b.Total.Currency, StringComparer.Ordinal)];

    /// <summary>Returns the total for one kind and currency, or <see langword="null"/> if there were no such records.</summary>
    /// <param name="kind">The cost kind.</param>
    /// <param name="currency">The ISO 4217 currency.</param>
    public Money? Total(CostKind kind, string currency) =>
        _buckets.TryGetValue((kind, currency), out var bucket) ? bucket.Total : null;
}
