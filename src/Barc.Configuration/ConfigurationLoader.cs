using System.Text;
using Barc.Configuration.Diagnostics;
using Barc.Configuration.Model;
using Barc.Configuration.Validation;
using Barc.Configuration.Yaml;
using YamlDotNet.Core;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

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
    public const int MaxSizeBytes = 256 * 1024;

    private static readonly IDeserializer Deserializer = new DeserializerBuilder()
        .WithNamingConvention(UnderscoredNamingConvention.Instance)
        .WithDuplicateKeyChecking()
        .Build();

    /// <summary>Loads configuration from a file.</summary>
    /// <param name="path">Path of the configuration file.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    public static async Task<ConfigurationLoadResult> LoadFileAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists)
            {
                return Failure(DiagnosticCodes.SourceUnreadable, $"Configuration file '{path}' does not exist.");
            }

            if (info.Length > MaxSizeBytes)
            {
                return Failure(DiagnosticCodes.SourceTooLarge, $"Configuration file is {info.Length} bytes; the maximum is {MaxSizeBytes} bytes.");
            }

            var bytes = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
            return LoadBytes(bytes);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Failure(DiagnosticCodes.SourceUnreadable, $"Configuration file '{path}' cannot be read: {ex.Message}");
        }
    }

    /// <summary>Loads configuration from raw bytes, which must be UTF-8 encoded.</summary>
    /// <param name="bytes">The encoded configuration.</param>
    public static ConfigurationLoadResult LoadBytes(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length > MaxSizeBytes)
        {
            return Failure(DiagnosticCodes.SourceTooLarge, $"Configuration is {bytes.Length} bytes; the maximum is {MaxSizeBytes} bytes.");
        }

        string text;
        try
        {
            text = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            return Failure(DiagnosticCodes.SourceUnreadable, "Configuration must be valid UTF-8.");
        }

        return LoadText(text.TrimStart('﻿'));
    }

    /// <summary>Loads configuration from YAML text.</summary>
    /// <param name="text">The YAML document.</param>
    public static ConfigurationLoadResult LoadText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length > MaxSizeBytes)
        {
            return Failure(DiagnosticCodes.SourceTooLarge, $"Configuration exceeds the maximum size of {MaxSizeBytes} bytes.");
        }

        var scan = YamlSecurityScanner.Scan(text);
        if (scan.Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error))
        {
            return new ConfigurationLoadResult(null, scan.Diagnostics);
        }

        RawConfiguration? raw;
        try
        {
            raw = Deserializer.Deserialize<RawConfiguration>(text);
        }
        catch (YamlException ex)
        {
            return new ConfigurationLoadResult(null, [new ConfigurationDiagnostic(
                DiagnosticCodes.SchemaMismatch,
                DiagnosticSeverity.Error,
                DescribeSchemaError(ex),
                null,
                new SourceLocation(ex.Start.Line, ex.Start.Column))]);
        }

        if (raw is null)
        {
            return Failure(DiagnosticCodes.InvalidDocumentStructure, "Configuration is empty. At minimum, specify 'schema_version: 1'.");
        }

        var bag = new DiagnosticBag(scan.Locations);
        var configuration = new ConfigurationValidator(bag).Validate(raw);
        return new ConfigurationLoadResult(configuration, bag.Items);
    }

    private static string DescribeSchemaError(YamlException ex)
    {
        // YamlDotNet wraps the useful message (e.g. "Property 'x' not found on type 'y'") in inner exceptions.
        var message = ex.InnerException?.Message ?? ex.Message;
        if (message.Contains("not found on type", StringComparison.Ordinal))
        {
            var start = message.IndexOf('\'', StringComparison.Ordinal);
            var end = start >= 0 ? message.IndexOf('\'', start + 1) : -1;
            var key = end > start ? message[(start + 1)..end] : "?";
            return $"Unknown key '{key}'. Unknown keys are rejected so that misspelled settings cannot be silently ignored.";
        }

        return $"Value does not match the configuration schema: {message}";
    }

    private static ConfigurationLoadResult Failure(string code, string message) =>
        new(null, [new ConfigurationDiagnostic(code, DiagnosticSeverity.Error, message)]);
}
