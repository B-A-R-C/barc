using Microsoft.Extensions.Logging;

namespace Barc.Cli;

/// <summary>
/// Process-level services shared by commands. Standard output carries command results only (so it can be
/// piped and parsed); diagnostics and logs go to standard error.
/// </summary>
/// <param name="Output">Writer for command results.</param>
/// <param name="Error">Writer for human-facing diagnostics.</param>
/// <param name="LoggerFactory">Factory for structured logs (written to standard error).</param>
/// <param name="WorkingDirectory">The directory relative paths are resolved against.</param>
/// <param name="GetEnvironmentVariable">Reads an environment variable (injected so tests never depend on the real environment).</param>
internal sealed record CliContext(TextWriter Output, TextWriter Error, ILoggerFactory LoggerFactory, string WorkingDirectory, Func<string, string?> GetEnvironmentVariable);
