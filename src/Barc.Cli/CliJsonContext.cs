using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Barc.Cli.Commands;

namespace Barc.Cli;

/// <summary>Source-generated JSON serialization for CLI output (no reflection; stable snake_case keys).</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower,
    WriteIndented = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.Never)]
[JsonSerializable(typeof(VersionInfo))]
[JsonSerializable(typeof(ValidationReport))]
[JsonSerializable(typeof(PolicyValidationReport))]
internal sealed partial class CliJsonContext : JsonSerializerContext
{
    /// <summary>
    /// Gets a context that escapes only what JSON requires. CLI output is consumed by terminals and JSON
    /// parsers, never embedded in HTML, so HTML-sensitive characters such as <c>+</c> and <c>'</c> stay readable.
    /// </summary>
    public static CliJsonContext Output { get; } = new(new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    });
}
