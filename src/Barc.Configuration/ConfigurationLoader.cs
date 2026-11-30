using Barc.Configuration.Diagnostics;
using Barc.Configuration.Model;
using Barc.Configuration.Validation;
using Barc.Configuration.Yaml;

namespace Barc.Configuration;

/// <summary>The outcome of loading a configuration source.</summary>
/// <param name="Configuration">The validated configuration, or <see langword="null"/> if any error was reported.</param>
/// <param name="Diagnostics">All diagnostics, in source order where possible.</param>
public sealed record ConfigurationLoadResult(BarcConfiguration? Configuration, IReadOnlyList<ConfigurationDiagnostic> Diagnostics)
{
    /// <summary>Gets a value indicating whether the configuration is valid (no error diagnostics).</summary>
    public bool IsValid => Configuration is not null && !Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error);
}

/// <summary>
/// Loads and validates BARC repository configuration (<c>.barc/config.yaml</c>).
/// </summary>
/// <remarks>
/// Configuration is untrusted input: it comes from the repository being maintained. Loading is a pipeline of
/// fail-closed stages — size limit, structural security scan, strict schema-bound deserialization, semantic
/// validation — and any error stops the configuration from being used. Loading never executes anything.
/// </remarks>
public static class ConfigurationLoader
{
    /// <summary>The conventional configuration path relative to the repository root.</summary>
    public const string DefaultRelativePath = ".barc/config.yaml";

    /// <summary>Gets the configuration schema versions this BARC version accepts.</summary>
    public static IReadOnlySet<int> SupportedSchemaVersions => ConfigurationValidator.SupportedSchemaVersions;

    /// <summary>Maximum accepted configuration size in bytes.</summary>
    public const int MaxSizeBytes = StrictYaml.MaxSizeBytes;

    private const string Label = "Configuration";

    /// <summary>Loads configuration from a file.</summary>
    /// <param name="path">Path of the configuration file.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    public static async Task<ConfigurationLoadResult> LoadFileAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var (text, error) = await StrictYaml.ReadFileAsync(path, Label, cancellationToken).ConfigureAwait(false);
        return error is not null ? new ConfigurationLoadResult(null, [error]) : LoadText(text!);
    }

    /// <summary>Loads configuration from raw bytes, which must be UTF-8 encoded.</summary>
    /// <param name="bytes">The encoded configuration.</param>
    public static ConfigurationLoadResult LoadBytes(ReadOnlySpan<byte> bytes)
    {
        var (text, error) = StrictYaml.Decode(bytes, Label);
        return error is not null ? new ConfigurationLoadResult(null, [error]) : LoadText(text!);
    }

    /// <summary>Loads configuration from YAML text.</summary>
    /// <param name="text">The YAML document.</param>
    public static ConfigurationLoadResult LoadText(string text)
    {
        var parsed = StrictYaml.Parse<RawConfiguration>(text, Label);
        if (parsed.Raw is null)
        {
            return new ConfigurationLoadResult(null, parsed.Diagnostics);
        }

        var bag = new DiagnosticBag(parsed.Locations);
        var configuration = new ConfigurationValidator(bag).Validate(parsed.Raw);
        return new ConfigurationLoadResult(configuration, bag.Items);
    }
}
