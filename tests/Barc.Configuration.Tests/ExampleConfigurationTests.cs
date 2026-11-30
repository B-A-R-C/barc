using Json.Schema;
using static Barc.Configuration.Tests.TestSupport;

namespace Barc.Configuration.Tests;

/// <summary>
/// Keeps the shipped examples, the published JSON Schema and the validator consistent with each other.
/// </summary>
public sealed class ExampleConfigurationTests
{
    private static readonly Lazy<JsonSchema> Schema = new(() =>
        JsonSchema.FromFile(Path.Combine(RepositoryRoot, "schemas", "barc-config.v1.schema.json")));

    public static TheoryData<string> ConfigurationFiles()
    {
        var files = Directory.GetFiles(Path.Combine(RepositoryRoot, "examples"), "config.yaml", SearchOption.AllDirectories)
            .Append(Path.Combine(RepositoryRoot, ".barc", "config.yaml"))
            .Select(path => Path.GetRelativePath(RepositoryRoot, path).Replace('\\', '/'))
            .Order(StringComparer.Ordinal);
        return [.. files];
    }

    /// <summary>Documents that both the validator and the schema must reject.</summary>
    public static TheoryData<string> InvalidDocuments() =>
    [
        "repository: { name: x }\n",
        "schema_version: 2\n",
        "schema_version: 1\nunknown_section: {}\n",
        "schema_version: 1\ncapabilities: { execution: 1 }\n",
        "schema_version: 1\ndiscovery: { min_confidence: certain }\n",
        "schema_version: 1\nproviders:\n  - { id: x, kind: telepathy, billing: api-usage }\n",
        "schema_version: 1\nrisk: { auto_authorize_max: critical }\n",
        "schema_version: 1\nretry: { backoff: 1h30m }\n",
        "schema_version: 1\ncommands:\n  build: { run: [] }\n",
        "schema_version: 1\ncommands:\n  Build: { run: [make] }\n",
        "schema_version: 1\npull_requests: { max_open: 0 }\n",
        "schema_version: 1\nbudget: { currency: usd }\n",
        "schema_version: 1\npaths: { allowed: [\"src/[ab]/**\"] }\n",
        "schema_version: 1\npaths: { forbidden: [\"{a,b}/**\"] }\n",
        "schema_version: 1\nrepository: { exclude: [\"dir/\"] }\n",
    ];

    [Fact]
    public void Examples_exist() => Assert.True(ConfigurationFiles().Count >= 4);

    [Theory]
    [MemberData(nameof(ConfigurationFiles))]
    public async Task Configuration_files_are_valid(string relativePath)
    {
        var result = await ConfigurationLoader.LoadFileAsync(Path.Combine(RepositoryRoot, relativePath), TestContext.Current.CancellationToken);
        AssertValid(result);
    }

    [Theory]
    [MemberData(nameof(ConfigurationFiles))]
    public async Task Configuration_files_conform_to_the_json_schema(string relativePath)
    {
        var yaml = await File.ReadAllTextAsync(Path.Combine(RepositoryRoot, relativePath), TestContext.Current.CancellationToken);
        var evaluation = Schema.Value.Evaluate(YamlJson.ToElement(yaml), new EvaluationOptions { OutputFormat = OutputFormat.List });
        Assert.True(evaluation.IsValid, string.Join("; ", Errors(evaluation)));
    }

    [Theory]
    [MemberData(nameof(InvalidDocuments))]
    public void Schema_and_validator_agree_on_invalid_documents(string yaml)
    {
        Assert.False(ConfigurationLoader.LoadText(yaml).IsValid, "validator accepted the document");
        Assert.False(Schema.Value.Evaluate(YamlJson.ToElement(yaml)).IsValid, "schema accepted the document");
    }

    private static IEnumerable<string> Errors(EvaluationResults results) =>
        (results.Details ?? []).Where(d => d.Errors is { Count: > 0 }).SelectMany(d => d.Errors!.Select(e => $"{d.InstanceLocation}: {e.Value}"));
}
