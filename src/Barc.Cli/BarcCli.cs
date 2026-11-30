using System.CommandLine;
using Barc.Cli.Commands;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;

namespace Barc.Cli;

/// <summary>Builds the command tree and runs it. Kept separate from <c>Program</c> so tests can run the real CLI in-process.</summary>
internal static class BarcCli
{
    /// <summary>Global option controlling log verbosity on standard error.</summary>
    public static readonly Option<LogLevel> Verbosity = new("--verbosity", "-v")
    {
        Description = "Minimum level of log messages written to standard error.",
        DefaultValueFactory = _ => LogLevel.Warning,
        Recursive = true,
    };

    /// <summary>Global option naming the central policy file (ADR-0006). Never searched for implicitly.</summary>
    public static readonly Option<string> Policy = new("--policy")
    {
        Description = "Central operator policy file. Overrides BARC_POLICY_FILE. Without either, the built-in conservative policy applies.",
        Recursive = true,
    };

    public static RootCommand Build(Func<LogLevel, CliContext> contextFactory)
    {
        var root = new RootCommand(
            "BARC — Broad Autonomous Repository Care.\n" +
            "This is a bootstrap release: it validates configuration but does not analyze, modify or publish anything.");
        root.Options.Add(Verbosity);
        root.Options.Add(Policy);
        root.Subcommands.Add(VersionCommand.Create(contextFactory));
        root.Subcommands.Add(ConfigCommand.Create(contextFactory));
        root.Subcommands.Add(PolicyCommand.Create(contextFactory));
        return root;
    }

    public static async Task<int> RunAsync(string[] args, TextWriter output, TextWriter error, string workingDirectory, Func<string, string?>? environment = null, CancellationToken cancellationToken = default)
    {
        environment ??= Environment.GetEnvironmentVariable;
        var loggerFactories = new List<ILoggerFactory>();
        try
        {
            CliContext CreateContext(LogLevel level)
            {
                var factory = LoggerFactory.Create(builder => builder
                    .SetMinimumLevel(level)
                    .AddSimpleConsole(options =>
                    {
                        options.SingleLine = true;
                        options.TimestampFormat = "HH:mm:ss ";
                        options.ColorBehavior = LoggerColorBehavior.Disabled;
                    })
                    .AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace));
                loggerFactories.Add(factory);
                return new CliContext(output, error, factory, workingDirectory, environment);
            }

            var parseResult = Build(CreateContext).Parse(args);
            if (parseResult.Errors.Count > 0)
            {
                foreach (var parseError in parseResult.Errors)
                {
                    error.WriteLine($"error: {parseError.Message}");
                }

                error.WriteLine("Run 'barc --help' for usage.");
                return ExitCodes.UsageError;
            }

            return await parseResult.InvokeAsync(
                new InvocationConfiguration { Output = output, Error = error, EnableDefaultExceptionHandler = false },
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            error.WriteLine("Cancelled.");
            return ExitCodes.InternalError;
        }
#pragma warning disable CA1031 // Top-level boundary: every unexpected failure must map to the documented exit code.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            error.WriteLine($"internal error: {ex.GetType().Name}: {ex.Message}");
            error.WriteLine("This is a bug in BARC. Please report it with the output of 'barc version' and '--verbosity Debug'.");
            return ExitCodes.InternalError;
        }
        finally
        {
            foreach (var factory in loggerFactories)
            {
                factory.Dispose();
            }
        }
    }
}
