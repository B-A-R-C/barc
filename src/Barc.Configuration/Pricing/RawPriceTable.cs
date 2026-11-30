#pragma warning disable CA1812 // Instantiated by YamlDotNet via reflection.
#pragma warning disable CA2227 // Collection properties must be settable for deserialization.
#pragma warning disable CA1002 // List<T> is required by the deserializer.

namespace Barc.Configuration.Pricing;

internal sealed class RawPriceTable
{
    public int? SchemaVersion { get; set; }

    public string? Version { get; set; }

    public string? Currency { get; set; }

    public List<RawPrice>? Prices { get; set; }
}

internal sealed class RawPrice
{
    public string? Provider { get; set; }

    public string? Model { get; set; }

    public string? Billing { get; set; }

    public string? EffectiveFrom { get; set; }

    public string? EffectiveUntil { get; set; }

    public RawTokenPrices? PerMillionTokens { get; set; }

    public decimal? PerRequest { get; set; }
}

internal sealed class RawTokenPrices
{
    public decimal? Input { get; set; }

    public decimal? Output { get; set; }

    public decimal? CachedInput { get; set; }

    public decimal? CacheWrite { get; set; }

    public decimal? Reasoning { get; set; }
}
