using System.Text.Json;
using Barc.Core.Findings;
using Barc.Core.Paths;

namespace Barc.Core.Tests.Findings;

public sealed class FingerprintTests
{
    private static readonly Lazy<JsonElement> Vectors = new(() =>
        JsonElement.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Findings", "FingerprintGoldenVectors.json"))));

    public static TheoryData<int> FingerprintVectors() => [.. Enumerable.Range(0, Vectors.Value.GetProperty("fingerprints").GetArrayLength())];

    public static TheoryData<int> ExcerptVectors() => [.. Enumerable.Range(0, Vectors.Value.GetProperty("code_excerpts").GetArrayLength())];

    public static TheoryData<int> PartsVectors() => [.. Enumerable.Range(0, Vectors.Value.GetProperty("parts").GetArrayLength())];

    [Fact]
    public void There_are_at_least_fifteen_fingerprint_vectors() => Assert.True(FingerprintVectors().Count >= 15);

    [Theory]
    [MemberData(nameof(FingerprintVectors))]
    public void Golden_fingerprint_vectors(int index)
    {
        var vector = Vectors.Value.GetProperty("fingerprints")[index];
        var input = new FingerprintInput(
            vector.GetProperty("producer").GetString()!,
            new FindingCategory(vector.GetProperty("category").GetString()!),
            RepositoryPath.Create(vector.GetProperty("path").GetString()!),
            vector.GetProperty("symbol").GetString(),
            vector.GetProperty("evidence").GetString()!);

        Assert.Equal(vector.GetProperty("canonical").GetString(), FindingFingerprinter.CanonicalJson(input));
        var fingerprint = FindingFingerprinter.Compute(input);
        Assert.Equal(vector.GetProperty("fingerprint").GetString(), fingerprint.Value);
        Assert.Equal(fingerprint, FindingFingerprint.Parse(fingerprint.Value));
    }

    [Theory]
    [MemberData(nameof(ExcerptVectors))]
    public void Golden_code_excerpt_keys(int index)
    {
        var vector = Vectors.Value.GetProperty("code_excerpts")[index];
        Assert.Equal(vector.GetProperty("key").GetString(), EvidenceKeys.FromCodeExcerpt(vector.GetProperty("excerpt").GetString()!));
    }

    [Theory]
    [MemberData(nameof(PartsVectors))]
    public void Golden_parts_keys(int index)
    {
        var vector = Vectors.Value.GetProperty("parts")[index];
        var parts = vector.GetProperty("parts").EnumerateArray().Select(p => p.GetString()!).ToArray();
        Assert.Equal(vector.GetProperty("key").GetString(), EvidenceKeys.FromParts(parts));
    }

    [Fact]
    public void Line_numbers_are_not_part_of_the_identity()
    {
        // FingerprintInput has no line component at all: the same finding observed at different lines of the same
        // file and symbol is built from identical inputs and therefore always has the same fingerprint.
        Assert.DoesNotContain(typeof(FingerprintInput).GetProperties(), p => p.Name.Contains("Line", StringComparison.Ordinal));
        var atLine10 = Input(symbol: "Parser.Parse", evidence: EvidenceKeys.FromCodeExcerpt("return int.Parse(s);"));
        var atLine42 = Input(symbol: "Parser.Parse", evidence: EvidenceKeys.FromCodeExcerpt("\n\n        return int.Parse(s);\r\n"));
        Assert.Equal(FindingFingerprinter.Compute(atLine10), FindingFingerprinter.Compute(atLine42));
    }

    [Fact]
    public void Every_component_changes_the_fingerprint()
    {
        var baseline = FindingFingerprinter.Compute(Input());
        FingerprintInput[] variants =
        [
            Input(producer: "barc.markers/fixme"),
            Input(category: FindingCategory.Maintainability),
            Input(path: "src/other.cs"),
            Input(path: "src/App.cs"),
            Input(symbol: "App.Run"),
            Input(evidence: "parts-v1:other"),
        ];
        var fingerprints = variants.Select(FindingFingerprinter.Compute).Append(baseline).ToList();
        Assert.Equal(fingerprints.Count, fingerprints.Distinct().Count());
    }

    [Theory]
    [InlineData("int x = 1;", "int x = 1;\r\n")]
    [InlineData("int x = 1;", "int x = 1;   ")]
    [InlineData("a();\nb();", "a();\r\n\r\nb();\r\n")]
    [InlineData("a();\nb();", "\ta();\r    b();")]
    [InlineData("x = a + b", "x  =\ta   +  b")]
    public void Formatting_differences_do_not_change_code_excerpt_keys(string left, string right) =>
        Assert.Equal(EvidenceKeys.FromCodeExcerpt(left), EvidenceKeys.FromCodeExcerpt(right));

    [Theory]
    [InlineData("x = a + b", "x = a - b")]
    [InlineData("a();\nb();", "a(); b();")]
    [InlineData("s = \"a b\"", "s = \"ab\"")]
    public void Code_changes_change_code_excerpt_keys(string left, string right) =>
        Assert.NotEqual(EvidenceKeys.FromCodeExcerpt(left), EvidenceKeys.FromCodeExcerpt(right));

    [Fact]
    public void Parts_keys_have_no_separator_ambiguity() =>
        Assert.NotEqual(EvidenceKeys.FromParts("a|b", "c"), EvidenceKeys.FromParts("a", "b|c"));

    [Fact]
    public void Composed_and_decomposed_paths_are_distinct_identities()
    {
        // Git (and BARC, which runs with invariant globalization) treats these as different paths, so they are
        // different findings. See the "Implementation notes" of BARC-020 for why no normalization is applied.
        Assert.NotEqual(
            FindingFingerprinter.Compute(Input(path: "café.cs")),
            FindingFingerprinter.Compute(Input(path: "café.cs")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t ")]
    public void Absent_symbols_are_equivalent(string? symbol) =>
        Assert.Equal(FindingFingerprinter.Compute(Input(symbol: null)), FindingFingerprinter.Compute(Input(symbol: symbol)));

    [Theory]
    [InlineData("", "k")]
    [InlineData("  ", "k")]
    [InlineData("p\nq", "k")]
    [InlineData("p", "")]
    [InlineData("p", "k\0")]
    public void Invalid_components_are_rejected(string producer, string evidence) =>
        Assert.ThrowsAny<ArgumentException>(() => Input(producer: producer, evidence: evidence));

    [Fact]
    public void Unpaired_surrogates_are_rejected_instead_of_collapsing() =>
        Assert.Throws<ArgumentException>(() => FindingFingerprinter.Compute(Input(evidence: "key\uD800")));

    [Fact]
    public void Empty_excerpts_and_parts_are_rejected()
    {
        Assert.Throws<ArgumentException>(() => EvidenceKeys.FromCodeExcerpt(" \r\n\t "));
        Assert.Throws<ArgumentException>(() => EvidenceKeys.FromParts());
    }

    private static FingerprintInput Input(
        string producer = "barc.markers/todo",
        FindingCategory? category = null,
        string path = "src/app.cs",
        string? symbol = null,
        string evidence = "parts-v1:abc") =>
        new(producer, category ?? FindingCategory.TechnicalDebt, RepositoryPath.Create(path), symbol, evidence);
}
