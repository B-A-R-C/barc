using Barc.Configuration.Diagnostics;
using Barc.Configuration.Policy;
using Barc.Configuration.Pricing;
using Barc.Core.Budget;
using Barc.Core.Providers;
using Json.Schema;
using static Barc.Configuration.Tests.TestSupport;

namespace Barc.Configuration.Tests.Pricing;

public sealed class PriceTableLoaderTests : IDisposable
{
    private static readonly Lazy<JsonSchema> Schema = new(() => JsonSchema.FromFile(Path.Combine(RepositoryRoot, "schemas", "barc-prices.v1.schema.json")));
    private readonly string _directory = Directory.CreateTempSubdirectory("barc-prices-").FullName;

    private static string ExamplePath => Path.Combine(RepositoryRoot, "examples", "policy", "prices.yaml");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private static string Table(string prices) => $"schema_version: 1\nversion: v1\ncurrency: USD\nprices:\n{prices}";

    private static string Entry(string model = "m", string from = "2026-12-01T00:00:00Z", string until = "null", string tokens = "{ input: 1, output: 2 }", string extra = "") =>
        $"  - {{ provider: p, model: {model}, billing: api-usage, effective_from: {from}, effective_until: {until}, per_million_tokens: {tokens}{extra} }}\n";

    private static ConfigurationDiagnostic SingleError(PriceTableLoadResult result, string code)
    {
        Assert.False(result.IsValid);
        return Assert.Single(result.Diagnostics, d => d.Code == code && d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public async Task The_example_table_loads_and_is_referenced_by_the_example_policy()
    {
        var policy = await CentralPolicyLoader.LoadAsync(new PolicySource(PolicySourceKind.CommandLine, Path.Combine(RepositoryRoot, "examples", "policy", "barc-policy.yaml")), null, Token);
        Assert.Equal(Path.GetFullPath(ExamplePath), policy.Policy!.PriceTablePath);

        var result = await PriceTableLoader.LoadFileAsync(policy.Policy.PriceTablePath!, repositoryRoot: null, Token);
        Assert.True(result.IsValid, string.Join("; ", result.Diagnostics.Select(d => $"{d.Code} {d.Path} {d.Message}")));
        var table = result.Table!;
        Assert.Equal(("example-2026-12-01", "USD", 4), (table.Version, table.Currency, table.Prices.Count));
        Assert.StartsWith("sha256:", table.SourceHash, StringComparison.Ordinal);

        var at = new DateTimeOffset(2026, 12, 15, 0, 0, 0, TimeSpan.Zero);
        var price = Assert.IsType<PriceLookup.Found>(table.TryGetPrice("anthropic", "example-anthropic-model-large", BillingModel.ApiUsage, at)).Price;
        Assert.Equal(3m, price.PerMillionTokens[UsageDimension.Input]);
    }

    [Fact]
    public async Task The_example_table_conforms_to_the_json_schema() =>
        Assert.True(Schema.Value.Evaluate(YamlJson.ToElement(await File.ReadAllTextAsync(ExamplePath, Token))).IsValid);

    [Fact]
    public void Overlapping_intervals_are_rejected_with_a_location()
    {
        var error = SingleError(
            PriceTableLoader.LoadText(Table(Entry(until: "2027-01-01T00:00:00Z") + Entry(from: "2026-12-15T00:00:00Z"))),
            DiagnosticCodes.PriceOverlap);
        Assert.Equal("prices[1]", error.Path);
        Assert.Equal(6, error.Location!.Value.Line);
    }

    [Fact]
    public void An_open_ended_price_overlaps_every_later_one() =>
        SingleError(PriceTableLoader.LoadText(Table(Entry() + Entry(from: "2027-06-01T00:00:00Z"))), DiagnosticCodes.PriceOverlap);

    [Fact]
    public void Adjacent_intervals_are_valid() =>
        Assert.True(PriceTableLoader.LoadText(Table(Entry(until: "2027-01-01T00:00:00Z") + Entry(from: "2027-01-01T00:00:00Z"))).IsValid);

    [Fact]
    public void Different_models_or_billing_models_never_overlap() =>
        Assert.True(PriceTableLoader.LoadText(Table(Entry(model: "a") + Entry(model: "b"))).IsValid);

    [Theory]
    [InlineData("{ input: -1, output: 2 }", DiagnosticCodes.PriceNegative)]
    [InlineData("{ input: 1 }", DiagnosticCodes.PriceRequiredValueMissing)]
    [InlineData("{ input: 1, output: 2, thinking: 3 }", DiagnosticCodes.SchemaMismatch)]
    public void Token_prices_are_validated(string tokens, string code) =>
        Assert.Contains(PriceTableLoader.LoadText(Table(Entry(tokens: tokens))).Diagnostics, d => d.Code == code);

    [Theory]
    [InlineData("2026-12-01T00:00:00")]          // no offset: machine-dependent
    [InlineData("2026-12-01")]
    [InlineData("1 December 2026")]
    public void Timestamps_need_an_explicit_offset(string from) =>
        SingleError(PriceTableLoader.LoadText(Table(Entry(from: $"'{from}'"))), DiagnosticCodes.PriceInvalidInterval);

    [Fact]
    public void Offsets_other_than_utc_are_accepted_and_normalized()
    {
        var table = PriceTableLoader.LoadText(Table(Entry(from: "'2026-12-01T01:00:00+01:00'"))).Table!;
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), table.Prices[0].EffectiveFrom);
    }

    [Fact]
    public void Inverted_intervals_are_rejected() =>
        SingleError(PriceTableLoader.LoadText(Table(Entry(until: "2026-11-01T00:00:00Z"))), DiagnosticCodes.PriceInvalidInterval);

    [Fact]
    public void A_table_has_one_currency_and_entries_cannot_override_it() =>
        SingleError(PriceTableLoader.LoadText(Table(Entry(extra: ", currency: EUR"))), DiagnosticCodes.SchemaMismatch);

    [Theory]
    [InlineData("schema_version: 1\nversion: v1\ncurrency: usd\nprices: []\n", DiagnosticCodes.PriceInvalidCurrency)]
    [InlineData("schema_version: 2\nversion: v1\ncurrency: USD\nprices: []\n", DiagnosticCodes.PriceSchemaVersion)]
    [InlineData("schema_version: 1\ncurrency: USD\nprices: []\n", DiagnosticCodes.PriceInvalidIdentifier)]
    [InlineData("schema_version: 1\nversion: v1\ncurrency: USD\nextra: 1\nprices: []\n", DiagnosticCodes.SchemaMismatch)]
    [InlineData("schema_version: 1\nversion: &v v1\ncurrency: USD\nprices: []\n", DiagnosticCodes.AnchorsNotPermitted)]
    public void Table_level_errors_are_reported(string yaml, string code) =>
        Assert.Contains(PriceTableLoader.LoadText(yaml).Diagnostics, d => d.Code == code);

    [Fact]
    public void Tables_up_to_one_mebibyte_are_accepted()
    {
        var padding = string.Concat(Enumerable.Repeat("# " + new string('x', 98) + "\n", 4000));   // ~400 KiB of comments
        Assert.True(PriceTableLoader.LoadText(padding + Table(Entry())).IsValid);
        Assert.Contains(PriceTableLoader.LoadText(padding + padding + padding + Table(Entry())).Diagnostics, d => d.Code == DiagnosticCodes.SourceTooLarge);
    }

    [Fact]
    public async Task A_price_table_inside_the_analyzed_repository_is_rejected()
    {
        var repository = Directory.CreateDirectory(Path.Combine(_directory, "repo")).FullName;
        var path = Path.Combine(repository, "prices.yaml");
        await File.WriteAllTextAsync(path, Table(Entry()), Token);
        SingleError(await PriceTableLoader.LoadFileAsync(path, repository, Token), DiagnosticCodes.PriceTableInsideRepository);
    }

    [Fact]
    public void No_price_literals_ship_in_production_code()
    {
        // Prices are operator data. Production budget and pricing code may only contain structural constants.
        var directories = new[] { Path.Combine(RepositoryRoot, "src", "Barc.Core", "Budget"), Path.Combine(RepositoryRoot, "src", "Barc.Configuration", "Pricing") };
        var literal = new System.Text.RegularExpressions.Regex(@"\b\d+\.\d+m\b");
        foreach (var file in directories.SelectMany(d => Directory.GetFiles(d, "*.cs")))
        {
            Assert.DoesNotMatch(literal, File.ReadAllText(file));
        }
    }
}
