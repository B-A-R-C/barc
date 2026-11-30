using System.Text;
using Barc.Configuration.Diagnostics;
using YamlDotNet.Core;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace Barc.Configuration.Yaml;

/// <summary>The result of reading a strict YAML document into a raw DTO.</summary>
/// <typeparam name="T">The raw DTO type.</typeparam>
/// <param name="Raw">The deserialized document, or <see langword="null"/> if any error was reported.</param>
/// <param name="Locations">Source location of every node, keyed by dotted path.</param>
/// <param name="Diagnostics">Source-level diagnostics (<c>CFG00xx</c>).</param>
internal sealed record StrictYamlResult<T>(T? Raw, IReadOnlyDictionary<string, SourceLocation> Locations, IReadOnlyList<ConfigurationDiagnostic> Diagnostics)
    where T : class;

/// <summary>
/// The fail-closed reading pipeline shared by every BARC YAML file (repository configuration, central policy, …):
/// size limit, strict UTF-8, structural security scan (no anchors, aliases, tags, duplicate or complex keys,
/// multiple documents, excessive depth, credential-like values), then schema-bound deserialization that rejects
/// unknown keys. Source-level diagnostic codes (<c>CFG00xx</c>) are therefore identical for every file type.
/// </summary>
internal static class StrictYaml
{
    /// <summary>Maximum accepted document size in bytes.</summary>
    public const int MaxSizeBytes = 256 * 1024;

    private static readonly IDeserializer Deserializer = new DeserializerBuilder()
        .WithNamingConvention(UnderscoredNamingConvention.Instance)
        .WithDuplicateKeyChecking()
        .Build();

    /// <summary>Reads and decodes a file.</summary>
    /// <param name="path">The file.</param>
    /// <param name="label">"Configuration", "Policy", … used in messages.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <param name="maxBytes">Size limit; defaults to <see cref="MaxSizeBytes"/>.</param>
    public static async Task<(string? Text, ConfigurationDiagnostic? Error)> ReadFileAsync(string path, string label, CancellationToken cancellationToken, int maxBytes = MaxSizeBytes)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists)
            {
                return (null, Error(DiagnosticCodes.SourceUnreadable, $"{label} file '{path}' does not exist."));
            }

            if (info.Length > maxBytes)
            {
                return (null, Error(DiagnosticCodes.SourceTooLarge, $"{label} file is {info.Length} bytes; the maximum is {maxBytes} bytes."));
            }

            return Decode(await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false), label, maxBytes);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return (null, Error(DiagnosticCodes.SourceUnreadable, $"{label} file '{path}' cannot be read: {ex.Message}"));
        }
    }

    /// <summary>Decodes strict UTF-8 (a byte order mark is tolerated).</summary>
    /// <param name="bytes">The bytes.</param>
    /// <param name="label">"Configuration", "Policy", … used in messages.</param>
    /// <param name="maxBytes">Size limit; defaults to <see cref="MaxSizeBytes"/>.</param>
    public static (string? Text, ConfigurationDiagnostic? Error) Decode(ReadOnlySpan<byte> bytes, string label, int maxBytes = MaxSizeBytes)
    {
        if (bytes.Length > maxBytes)
        {
            return (null, Error(DiagnosticCodes.SourceTooLarge, $"{label} is {bytes.Length} bytes; the maximum is {maxBytes} bytes."));
        }

        try
        {
            return (new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(bytes).TrimStart('﻿'), null);
        }
        catch (DecoderFallbackException)
        {
            return (null, Error(DiagnosticCodes.SourceUnreadable, $"{label} must be valid UTF-8."));
        }
    }

    /// <summary>Scans and deserializes <paramref name="text"/> into <typeparamref name="T"/>.</summary>
    /// <typeparam name="T">The raw DTO type.</typeparam>
    /// <param name="text">The YAML text.</param>
    /// <param name="label">"Configuration", "Policy", … used in messages.</param>
    /// <param name="maxBytes">Size limit; defaults to <see cref="MaxSizeBytes"/>.</param>
    public static StrictYamlResult<T> Parse<T>(string text, string label, int maxBytes = MaxSizeBytes)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(text);
        var empty = new Dictionary<string, SourceLocation>();
        if (text.Length > maxBytes)
        {
            return new(null, empty, [Error(DiagnosticCodes.SourceTooLarge, $"{label} exceeds the maximum size of {maxBytes} bytes.")]);
        }

        var scan = YamlSecurityScanner.Scan(text);
        if (scan.Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error))
        {
            return new(null, scan.Locations, scan.Diagnostics);
        }

        T? raw;
        try
        {
            raw = Deserializer.Deserialize<T>(text);
        }
        catch (YamlException ex)
        {
            return new(null, scan.Locations, [new ConfigurationDiagnostic(
                DiagnosticCodes.SchemaMismatch,
                DiagnosticSeverity.Error,
                DescribeSchemaError(ex),
                null,
                new SourceLocation(ex.Start.Line, ex.Start.Column))]);
        }

        return raw is null
            ? new(null, scan.Locations, [Error(DiagnosticCodes.InvalidDocumentStructure, $"{label} is empty. At minimum, specify 'schema_version: 1'.")])
            : new(raw, scan.Locations, scan.Diagnostics);
    }

    public static ConfigurationDiagnostic Error(string code, string message) => new(code, DiagnosticSeverity.Error, message);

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

        return $"Value does not match the schema: {message}";
    }
}
