using System.CommandLine;
using System.Text.Json;
using Barc.Configuration.Diagnostics;
using Barc.Configuration.Policy;
using Barc.Core.Text;
using Microsoft.Extensions.Logging;

namespace Barc.Cli.Commands;

/// <summary><c>barc policy …</c>: central operator policy commands.</summary>
internal static partial class PolicyCommand
{
    private static readonly Option<string> PathOption = new("--path", "-p")
    {
        Description = "Policy file to validate. Defaults to the global --policy option, then BARC_POLICY_FILE.",
    };

    private static readonly Option<string> RepositoryOption = new("--repository")
    {
        Description = "Repository the policy will be used with; a policy file inside it is rejected.",
    };

    private static readonly Option<bool> Json = new("--json") { Description = "Write machine-readable JSON to standard output." };

    public static Command Create(Func<LogLevel, CliContext> contextFactory)
    {
        var validate = new Command(
            "validate",
            "Validate a central policy file. Exit code 0: valid (or no policy given: the built-in policy applies); 1: invalid; 3: file not readable.");
        validate.Options.Add(PathOption);
        validate.Options.Add(RepositoryOption);
        validate.Options.Add(Json);
        validate.SetAction(async (parseResult, cancellationToken) =>
        {
            var context = contextFactory(parseResult.GetValue(BarcCli.Verbosity));
            var explicitPath = parseResult.GetValue(PathOption) ?? parseResult.GetValue(BarcCli.Policy);
            var source = CentralPolicyLoader.ResolveSource(explicitPath, context.GetEnvironmentVariable(CentralPolicyLoader.EnvironmentVariable), context.WorkingDirectory);
            var repository = parseResult.GetValue(RepositoryOption) is { } r ? Path.GetFullPath(r, context.WorkingDirectory) : null;
            return await ValidateAsync(context, source, repository, parseResult.GetValue(Json), cancellationToken).ConfigureAwait(false);
        });

        var policy = new Command("policy", "Inspect and validate the central operator policy.");
        policy.Subcommands.Add(validate);
        return policy;
    }

    private static async Task<int> ValidateAsync(CliContext context, PolicySource source, string? repository, bool json, CancellationToken cancellationToken)
    {
        var logger = context.LoggerFactory.CreateLogger("barc.policy");
        if (source.Kind == PolicySourceKind.BuiltIn)
        {
            LogBuiltIn(logger);
        }

        var result = await CentralPolicyLoader.LoadAsync(source, repository, cancellationToken).ConfigureAwait(false);
        var unreadable = result.Diagnostics.Any(d => d.Code is DiagnosticCodes.SourceUnreadable);
        var exitCode = result.IsValid ? ExitCodes.Success : unreadable ? ExitCodes.InputUnavailable : ExitCodes.ValidationFailed;

        if (json)
        {
            var report = new PolicyValidationReport(1, KebabCase.Format(source.Kind), source.Path, result.IsValid, result.Policy?.ContentHash, DiagnosticDto.From(result.Diagnostics));
            context.Output.WriteLine(JsonSerializer.Serialize(report, CliJsonContext.Output.PolicyValidationReport));
            return exitCode;
        }

        ConfigCommand.WriteDiagnostics(context, source.Path ?? "(built-in policy)", result.Diagnostics);
        context.Output.WriteLine(source.Kind == PolicySourceKind.BuiltIn
            ? $"No policy file given (--policy or {CentralPolicyLoader.EnvironmentVariable}); the built-in conservative policy applies: no providers, no network, no execution. ({result.Policy!.ContentHash})"
            : result.IsValid
                ? $"Policy is valid ({result.Policy!.ContentHash}): {source.Path}"
                : unreadable ? $"Policy could not be read: {source.Path}" : $"Policy is invalid: {source.Path}");
        return exitCode;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "No policy file given (--policy or BARC_POLICY_FILE); using the built-in conservative policy")]
    private static partial void LogBuiltIn(ILogger logger);
}

/// <summary>Machine-readable output of <c>barc policy validate --json</c>.</summary>
/// <param name="SchemaVersion">Version of this report format.</param>
/// <param name="Source">built-in, command-line or environment.</param>
/// <param name="Path">Absolute path of the validated file, or <see langword="null"/> for the built-in policy.</param>
/// <param name="Valid">Whether the policy is valid.</param>
/// <param name="ContentHash">The policy content hash, if valid.</param>
/// <param name="Diagnostics">All diagnostics.</param>
internal sealed record PolicyValidationReport(int SchemaVersion, string Source, string? Path, bool Valid, string? ContentHash, IReadOnlyList<DiagnosticDto> Diagnostics);
