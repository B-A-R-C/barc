namespace Barc.Cli;

/// <summary>
/// Process exit codes. They are part of the CLI contract (scripts and CI rely on them) and are documented in
/// docs/reference/cli.md. Never change the meaning of an existing code.
/// </summary>
internal static class ExitCodes
{
    /// <summary>The command completed successfully.</summary>
    public const int Success = 0;

    /// <summary>The command ran and found the input invalid (e.g. configuration validation errors).</summary>
    public const int ValidationFailed = 1;

    /// <summary>The command line was malformed. Emitted by the parser.</summary>
    public const int UsageError = 2;

    /// <summary>A required input could not be read.</summary>
    public const int InputUnavailable = 3;

    /// <summary>The requested functionality is not supported by this BARC version.</summary>
    public const int NotSupported = 4;

    /// <summary>An unexpected internal error occurred.</summary>
    public const int InternalError = 70;
}
