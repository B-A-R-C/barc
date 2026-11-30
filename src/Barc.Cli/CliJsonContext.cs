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
internal sealed partial class CliJsonContext : JsonSerializerContext;
