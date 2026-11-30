using System.Text;
using Barc.Configuration.Diagnostics;
using static Barc.Configuration.Tests.TestSupport;

namespace Barc.Configuration.Tests;

/// <summary>Configuration is untrusted repository content; these tests pin the hostile-input defenses.</summary>
public sealed class YamlSecurityTests
{
    [Fact]
    public void Anchors_are_rejected() =>
        SingleError(Load("schema_version: 1\nrepository: &r { name: x }\n"), DiagnosticCodes.AnchorsNotPermitted);

    [Fact]
    public void Aliases_are_rejected_before_expansion()
    {
        // A "billion laughs" style document must be rejected by the scanner, not expanded by the deserializer.
        var yaml = new StringBuilder("schema_version: 1\na: &a [x, x, x, x, x, x, x, x, x]\n");
        for (var i = 1; i < 9; i++)
        {
            yaml.Append($"a{i}: &a{i} [*a{(i == 1 ? string.Empty : (i - 1).ToString(System.Globalization.CultureInfo.InvariantCulture))}, *a]\n");
        }

        var result = Load(yaml.ToString());
        Assert.False(result.IsValid);
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.AnchorsNotPermitted);
    }

    [Fact]
    public void Merge_keys_are_rejected() =>
        SingleError(Load("schema_version: 1\nrepository:\n  <<: { name: x }\n"), DiagnosticCodes.AnchorsNotPermitted);

    [Theory]
    [InlineData("schema_version: !!int 1\n")]
    [InlineData("schema_version: 1\nrepository: !custom { name: x }\n")]
    public void Explicit_tags_are_rejected(string yaml) =>
        SingleError(Load(yaml), DiagnosticCodes.TagsNotPermitted);

    [Fact]
    public void Duplicate_keys_are_rejected_with_location()
    {
        var error = SingleError(Load("schema_version: 1\ncapabilities:\n  execution: false\n  execution: true\n"), DiagnosticCodes.DuplicateKey);
        Assert.Equal("capabilities.execution", error.Path);
        Assert.Equal(new SourceLocation(4, 3), error.Location);
    }

    [Fact]
    public void Excessive_nesting_is_rejected()
    {
        var yaml = "schema_version: 1\nrepository:\n  name: " + new string('[', 40) + new string(']', 40) + "\n";
        SingleError(Load(yaml), DiagnosticCodes.NestingTooDeep);
    }

    [Fact]
    public void Multiple_documents_are_rejected() =>
        SingleError(Load("schema_version: 1\n---\nschema_version: 1\n"), DiagnosticCodes.InvalidDocumentStructure);

    [Theory]
    [InlineData("- schema_version\n")]
    [InlineData("just a string\n")]
    public void Non_mapping_roots_are_rejected(string yaml) =>
        SingleError(Load(yaml), DiagnosticCodes.InvalidDocumentStructure);

    [Theory]
    [InlineData("")]
    [InlineData("# only a comment\n")]
    public void Empty_documents_are_rejected(string yaml) =>
        SingleError(Load(yaml), DiagnosticCodes.InvalidDocumentStructure);

    [Fact]
    public void Complex_keys_are_rejected() =>
        SingleError(Load("schema_version: 1\n? [a, b]\n: c\n"), DiagnosticCodes.SchemaMismatch);

    [Theory]
    [InlineData("sk-ant-api03-AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("ghp_AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("github_pat_AAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("AKIAAAAAAAAAAAAAAAAA")]
    public void Values_that_look_like_credentials_are_rejected(string secret)
    {
        var error = SingleError(Load($"schema_version: 1\nrepository:\n  name: \"{secret}\"\n"), DiagnosticCodes.PossibleSecret);
        Assert.Equal("repository.name", error.Path);
        Assert.DoesNotContain(secret, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Oversized_sources_are_rejected_before_parsing()
    {
        var bytes = new byte[ConfigurationLoader.MaxSizeBytes + 1];
        bytes.AsSpan().Fill((byte)'#');
        SingleError(ConfigurationLoader.LoadBytes(bytes), DiagnosticCodes.SourceTooLarge);
    }

    [Fact]
    public void Invalid_utf8_is_rejected() =>
        SingleError(ConfigurationLoader.LoadBytes([0x73, 0x3A, 0x20, 0xC3, 0x28]), DiagnosticCodes.SourceUnreadable);

    [Fact]
    public void A_utf8_byte_order_mark_is_tolerated() =>
        AssertValid(ConfigurationLoader.LoadBytes([0xEF, 0xBB, 0xBF, .. "schema_version: 1\n"u8]));

    [Fact]
    public void Syntax_errors_report_a_location()
    {
        var error = SingleError(Load("schema_version: 1\nrepository: [unclosed\n"), DiagnosticCodes.YamlSyntax);
        Assert.NotNull(error.Location);
    }
}
