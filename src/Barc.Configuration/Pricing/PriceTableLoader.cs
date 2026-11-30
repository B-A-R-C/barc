using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Barc.Configuration.Diagnostics;
using Barc.Configuration.Yaml;
using Barc.Core.Budget;
using Barc.Core.Findings;
using Barc.Core.Paths;
using Barc.Core.Providers;
using Barc.Core.Text;

namespace Barc.Configuration.Pricing;

/// <summary>The outcome of loading a price table.</summary>
/// <param name="Table">The table, or <see langword="null"/> if any error was reported.</param>
/// <param name="Diagnostics">All diagnostics.</param>
public sealed record PriceTableLoadResult(PriceTable? Table, IReadOnlyList<ConfigurationDiagnostic> Diagnostics)
{
    /// <summary>Gets a value indicating whether the table is valid.</summary>
    public bool IsValid => Table is not null && !Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error);
}

/// <summary>
/// Loads the operator's price table (schema version 1). Prices are operator-only input: the file is referenced by the
/// central policy (<c>price_table</c>), never read from the analyzed repository, and parsed with the same hardened
/// pipeline as every BARC YAML file. No prices ship with BARC.
/// </summary>
public static class PriceTableLoader
{
    /// <summary>Maximum price table size in bytes.</summary>
    public const int MaxSizeBytes = 1024 * 1024;

    private const string Label = "Price table";

    /// <summary>Loads a price table file.</summary>
    /// <param name="path">The file (normally <c>CentralPolicy.PriceTablePath</c>).</param>
    /// <param name="repositoryRoot">The analyzed repository, if any; a table inside it is rejected.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    public static async Task<PriceTableLoadResult> LoadFileAsync(string path, string? repositoryRoot, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (repositoryRoot is not null && FileSystemPaths.IsInside(path, repositoryRoot))
        {
            return new PriceTableLoadResult(null, [StrictYaml.Error(
                DiagnosticCodes.PriceTableInsideRepository,
                $"The price table '{path}' is inside the analyzed repository '{repositoryRoot}'. Prices are operator-only input.")]);
        }

        var (text, error) = await StrictYaml.ReadFileAsync(path, Label, cancellationToken, MaxSizeBytes).ConfigureAwait(false);
        return error is not null ? new PriceTableLoadResult(null, [error]) : LoadText(text!);
    }

    /// <summary>Loads a price table from YAML text.</summary>
    /// <param name="text">The YAML text.</param>
    public static PriceTableLoadResult LoadText(string text)
    {
        var parsed = StrictYaml.Parse<RawPriceTable>(text, Label, MaxSizeBytes);
        if (parsed.Raw is null)
        {
            return new PriceTableLoadResult(null, parsed.Diagnostics);
        }

        var bag = new DiagnosticBag(parsed.Locations);
        var hash = "sha256:" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
        return new PriceTableLoadResult(Validate(parsed.Raw, bag, hash), bag.Items);
    }

    private static PriceTable? Validate(RawPriceTable raw, DiagnosticBag diagnostics, string hash)
    {
        if (raw.SchemaVersion != 1)
        {
            diagnostics.Error(DiagnosticCodes.PriceSchemaVersion, "schema_version", raw.SchemaVersion is null
                ? "The 'schema_version' key is required. Use 'schema_version: 1'."
                : $"Price table schema version {raw.SchemaVersion} is not supported (supported: 1).");
            return null;
        }

        if (string.IsNullOrWhiteSpace(raw.Version) || raw.Version.Length > 100 || raw.Version.Any(char.IsControl))
        {
            diagnostics.Error(DiagnosticCodes.PriceInvalidIdentifier, "version", "A 'version' of 1-100 characters is required; it is recorded on every estimate.");
        }

        var currency = raw.Currency ?? string.Empty;
        if (!Money.IsValidCurrency(currency))
        {
            diagnostics.Error(DiagnosticCodes.PriceInvalidCurrency, "currency", $"'{raw.Currency}' is not a three-letter uppercase ISO 4217 currency code. A table has exactly one currency.");
        }

        var prices = new List<(ModelPrice Price, string Path)>();
        for (var i = 0; i < (raw.Prices?.Count ?? 0); i++)
        {
            if (Entry(raw.Prices![i], $"prices[{i}]", currency, raw.Version ?? string.Empty, diagnostics) is { } price)
            {
                prices.Add((price, $"prices[{i}]"));
            }
        }

        foreach (var group in prices.GroupBy(p => (p.Price.Provider, p.Price.Model, p.Price.Billing)))
        {
            var ordered = group.OrderBy(p => p.Price.EffectiveFrom).ToList();
            for (var i = 1; i < ordered.Count; i++)
            {
                var previous = ordered[i - 1].Price;
                if (previous.EffectiveUntil is not { } end || end > ordered[i].Price.EffectiveFrom)
                {
                    diagnostics.Error(
                        DiagnosticCodes.PriceOverlap,
                        ordered[i].Path,
                        $"The effective interval overlaps {ordered[i - 1].Path} for {group.Key.Provider}/{group.Key.Model} ({KebabCase.Format(group.Key.Billing)}). Intervals are half-open [effective_from, effective_until).");
                }
            }
        }

        return diagnostics.HasErrors ? null : new PriceTable(raw.Version!, currency, prices.Select(p => p.Price), hash);
    }

    private static ModelPrice? Entry(RawPrice raw, string path, string currency, string version, DiagnosticBag diagnostics)
    {
        var valid = true;
        if (raw.Provider is null || !FindingCategory.IsValid(raw.Provider))
        {
            diagnostics.Error(DiagnosticCodes.PriceInvalidIdentifier, $"{path}.provider", "A kebab-case provider id is required.");
            valid = false;
        }

        if (raw.Model is not { Length: > 0 and <= 128 } model || model.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)))
        {
            diagnostics.Error(DiagnosticCodes.PriceInvalidIdentifier, $"{path}.model", "A model id of 1-128 characters without whitespace is required.");
            valid = false;
        }

        BillingModel billing = default;
        if (!KebabCase.TryParse(raw.Billing, out billing))
        {
            diagnostics.Error(
                raw.Billing is null ? DiagnosticCodes.PriceRequiredValueMissing : DiagnosticCodes.PriceInvalidEnumValue,
                $"{path}.billing",
                $"'billing' must be one of: {string.Join(", ", KebabCase.Names<BillingModel>())}. Prices are per billing model.");
            valid = false;
        }

        var from = Timestamp(raw.EffectiveFrom, $"{path}.effective_from", required: true, diagnostics);
        var until = Timestamp(raw.EffectiveUntil, $"{path}.effective_until", required: false, diagnostics);
        if (from is { } f && until is { } u && u <= f)
        {
            diagnostics.Error(DiagnosticCodes.PriceInvalidInterval, $"{path}.effective_until", "'effective_until' must be later than 'effective_from'.");
            valid = false;
        }

        var tokens = new Dictionary<UsageDimension, decimal>();
        void Add(UsageDimension dimension, decimal? value, string key)
        {
            if (value is null)
            {
                return;
            }

            if (value < 0)
            {
                diagnostics.Error(DiagnosticCodes.PriceNegative, $"{path}.per_million_tokens.{key}", "Prices must not be negative.");
                valid = false;
                return;
            }

            tokens[dimension] = value.Value;
        }

        Add(UsageDimension.Input, raw.PerMillionTokens?.Input, "input");
        Add(UsageDimension.Output, raw.PerMillionTokens?.Output, "output");
        Add(UsageDimension.CachedInput, raw.PerMillionTokens?.CachedInput, "cached_input");
        Add(UsageDimension.CacheWrite, raw.PerMillionTokens?.CacheWrite, "cache_write");
        Add(UsageDimension.Reasoning, raw.PerMillionTokens?.Reasoning, "reasoning");
        if (!tokens.ContainsKey(UsageDimension.Input) || !tokens.ContainsKey(UsageDimension.Output))
        {
            diagnostics.Error(DiagnosticCodes.PriceRequiredValueMissing, $"{path}.per_million_tokens", "Input and output prices per million tokens are required.");
            valid = false;
        }

        if (raw.PerRequest is < 0)
        {
            diagnostics.Error(DiagnosticCodes.PriceNegative, $"{path}.per_request", "Prices must not be negative.");
            valid = false;
        }

        return valid && from is not null && Money.IsValidCurrency(currency)
            ? new ModelPrice
            {
                Provider = raw.Provider!,
                Model = raw.Model!,
                Billing = billing,
                EffectiveFrom = from.Value,
                EffectiveUntil = until,
                Currency = currency,
                PerMillionTokens = tokens,
                PerRequest = raw.PerRequest ?? 0m,
                TableVersion = version,
            }
            : null;
    }

    private static DateTimeOffset? Timestamp(string? text, string path, bool required, DiagnosticBag diagnostics)
    {
        if (text is null)
        {
            if (required)
            {
                diagnostics.Error(DiagnosticCodes.PriceRequiredValueMissing, path, "A timestamp with an explicit UTC offset is required, e.g. 2026-12-01T00:00:00Z.");
            }

            return null;
        }

        // An explicit offset ('Z' or ±hh:mm) is required: a local time would make the interval machine-dependent.
        string[] formats = ["yyyy-MM-dd'T'HH:mm:ssK", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK"];
        if (DateTimeOffset.TryParseExact(text, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var value)
            && (text.EndsWith('Z') || text.Length > 6 && text[^6] is '+' or '-'))
        {
            return value.ToUniversalTime();
        }

        diagnostics.Error(DiagnosticCodes.PriceInvalidInterval, path, $"'{text}' is not a timestamp with an explicit UTC offset (e.g. 2026-12-01T00:00:00Z).");
        return null;
    }
}
