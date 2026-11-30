using System.CommandLine;
using System.Text.Json;
using Barc.Configuration;
using Barc.Configuration.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Barc.Cli.Commands;

/// <summary><c>barc config …</c>: configuration commands.</summary>
internal static partial class ConfigCommand
{
    private static readonly Option<string> PathOption = new("--path", "-p")
    {
        Description = $"Configuration file to validate. Defaults to '{ConfigurationLoader.DefaultRelativePath}' in the current directory.",
    };

    private static readonly Option<bool> Json = new("--json") { Description = "Write machine-readable JSON to standard output." };

    public static Command Create(Func<LogLevel, CliContext> contextFactory)
    {
        var validate = new Command(
            "validate",
            "Validate a BARC configuration file. Exit code 0: valid; 1: invalid; 3: file not readable. Never executes anything.");
        validate.Options.Add(PathOption);
        validate.Options.Add(Json);
        validate.SetAction(async (parseResult, cancellationToken) =>
        {
            var context = contextFactory(parseResult.GetValue(BarcCli.Verbosity));
            return await ValidateAsync(context, parseResult.GetValue(PathOption), parseResult.GetValue(Json), cancellationToken).ConfigureAwait(false);
        });

        var config = new Command("config", "Inspect and validate repository configuration.");
        config.Subcommands.Add(validate);
        return config;
    }

    private static async Task<int> ValidateAsync(CliContext context, string? path, bool json, CancellationToken cancellationToken)
    {
        var logger = context.LoggerFactory.CreateLogger("barc.config");
        var fullPath = Path.GetFullPath(path ?? ConfigurationLoader.DefaultRelativePath, context.WorkingDirectory);
        LogValidating(logger, fullPath);

        var result = await ConfigurationLoader.LoadFileAsync(fullPath, cancellationToken).ConfigureAwait(false);
        var unreadable = result.Diagnostics.Any(d => d.Code is DiagnosticCodes.SourceUnreadable);
        var exitCode = result.IsValid ? ExitCodes.Success : unreadable ? ExitCodes.InputUnavailable : ExitCodes.ValidationFailed;

        if (json)
        {
            var report = new ValidationReport(
                SchemaVersion: 1,
                Path: fullPath,
                Valid: result.IsValid,
                ConfigurationSchemaVersion: result.Configuration?.SchemaVersion,
                Diagnostics: DiagnosticDto.From(result.Diagnostics));
            context.Output.WriteLine(JsonSerializer.Serialize(report, CliJsonContext.Output.ValidationReport));
            return exitCode;
        }

        WriteDiagnostics(context, fullPath, result.Diagnostics);

        context.Output.WriteLine(result.IsValid
            ? $"Configuration is valid (schema version {result.Configuration!.SchemaVersion}): {fullPath}"
            : unreadable ? $"Configuration could not be read: {fullPath}" : $"Configuration is invalid: {fullPath}");
        return exitCode;
    }

    /// <summary>Writes diagnostics to standard error as <c>file:line:column: severity CODE [path]: message</c>.</summary>
    internal static void WriteDiagnostics(CliContext context, string file, IEnumerable<ConfigurationDiagnostic> diagnostics)
    {
        foreach (var diagnostic in diagnostics)
        {
            var location = diagnostic.Location is { } l ? $":{l.Line}:{l.Column}" : string.Empty;
            var nodePath = diagnostic.Path is null ? string.Empty : $" [{diagnostic.Path}]";
            context.Error.WriteLine($"{file}{location}: {diagnostic.Severity.ToString().ToLowerInvariant()} {diagnostic.Code}{nodePath}: {diagnostic.Message}");
        }
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Validating configuration file {Path}")]
    private static partial void LogValidating(ILogger logger, string path);
}

/// <summary>Machine-readable output of <c>barc config validate --json</c>. Versioned independently of the configuration schema.</summary>
/// <param name="SchemaVersion">Version of this report format.</param>
/// <param name="Path">Absolute path of the validated file.</param>
/// <param name="Valid">Whether the configuration is valid.</param>
/// <param name="ConfigurationSchemaVersion">The configuration's schema version, if it was valid.</param>
/// <param name="Diagnostics">All diagnostics.</param>
internal sealed record ValidationReport(int SchemaVersion, string Path, bool Valid, int? ConfigurationSchemaVersion, IReadOnlyList<DiagnosticDto> Diagnostics);

/// <summary>A diagnostic in <see cref="ValidationReport"/>.</summary>
/// <param name="Code">Stable diagnostic code.</param>
/// <param name="Severity">info, warning or error.</param>
/// <param name="Message">Human-readable message.</param>
/// <param name="Path">Dotted node path, if applicable.</param>
/// <param name="Line">1-based line, if known.</param>
/// <param name="Column">1-based column, if known.</param>
internal sealed record DiagnosticDto(string Code, string Severity, string Message, string? Path, long? Line, long? Column)
{
    public static IReadOnlyList<DiagnosticDto> From(IEnumerable<ConfigurationDiagnostic> diagnostics) =>
        [.. diagnostics.Select(d => new DiagnosticDto(d.Code, d.Severity.ToString().ToLowerInvariant(), d.Message, d.Path, d.Location?.Line, d.Location?.Column))];
}
