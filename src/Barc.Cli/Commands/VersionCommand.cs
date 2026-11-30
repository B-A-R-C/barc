using System.CommandLine;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Barc.Cli.Commands;

/// <summary><c>barc version</c>: prints version and runtime information.</summary>
internal static class VersionCommand
{
    private static readonly Option<bool> Json = new("--json") { Description = "Write machine-readable JSON to standard output." };

    public static Command Create(Func<LogLevel, CliContext> contextFactory)
    {
        var command = new Command("version", "Show the BARC version and runtime information.");
        command.Options.Add(Json);
        command.SetAction(parseResult =>
        {
            var context = contextFactory(parseResult.GetValue(BarcCli.Verbosity));
            var info = Describe();
            if (parseResult.GetValue(Json))
            {
                context.Output.WriteLine(JsonSerializer.Serialize(info, CliJsonContext.Output.VersionInfo));
            }
            else
            {
                context.Output.WriteLine($"barc {info.Version}");
                context.Output.WriteLine($"runtime: {info.Runtime} ({info.Platform})");
                context.Output.WriteLine($"supported configuration schema versions: {string.Join(", ", info.SupportedSchemaVersions)}");
            }

            return ExitCodes.Success;
        });
        return command;
    }

    internal static VersionInfo Describe()
    {
        var assembly = typeof(VersionCommand).Assembly;
        var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
        return new VersionInfo(
            1,
            informational,
            RuntimeInformation.FrameworkDescription,
            $"{RuntimeInformation.OSDescription.Trim()} {RuntimeInformation.ProcessArchitecture}".ToLowerInvariant(),
            [.. Barc.Configuration.ConfigurationLoader.SupportedSchemaVersions.Order()]);
    }
}

/// <summary>Machine-readable output of <c>barc version --json</c>.</summary>
/// <param name="SchemaVersion">Version of this output format.</param>
/// <param name="Version">Semantic version, including build metadata (source revision) when available.</param>
/// <param name="Runtime">The .NET runtime description.</param>
/// <param name="Platform">Operating system and architecture.</param>
/// <param name="SupportedSchemaVersions">Configuration schema versions this build accepts.</param>
internal sealed record VersionInfo(int SchemaVersion, string Version, string Runtime, string Platform, IReadOnlyList<int> SupportedSchemaVersions);
