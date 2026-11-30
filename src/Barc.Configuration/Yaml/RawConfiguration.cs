// Mutable data-transfer objects that mirror the YAML document 1:1 (snake_case keys via the naming convention).
// They exist only between deserialization and validation; the rest of BARC consumes the immutable model in
// Barc.Configuration.Model. Enumerations and durations are kept as strings here so that the validator can
// report precise diagnostics instead of opaque deserialization errors.
#pragma warning disable CA1812 // Instantiated by YamlDotNet via reflection.
#pragma warning disable CA2227 // Collection properties must be settable for deserialization.
#pragma warning disable CA1002 // List<T> is required by the deserializer.

namespace Barc.Configuration.Yaml;

internal sealed class RawConfiguration
{
    public int? SchemaVersion { get; set; }

    public RawRepository? Repository { get; set; }

    public RawCapabilities? Capabilities { get; set; }

    public RawDiscovery? Discovery { get; set; }

    public RawTriggers? Triggers { get; set; }

    public List<RawProvider>? Providers { get; set; }

    public RawModels? Models { get; set; }

    public RawBudget? Budget { get; set; }

    public RawRisk? Risk { get; set; }

    public RawPaths? Paths { get; set; }

    public Dictionary<string, RawCommand>? Commands { get; set; }

    public RawValidation? Validation { get; set; }

    public RawPullRequests? PullRequests { get; set; }

    public RawReview? Review { get; set; }

    public RawRetry? Retry { get; set; }

    public RawLogging? Logging { get; set; }
}

internal sealed class RawRepository
{
    public string? Name { get; set; }

    public string? DefaultBranch { get; set; }

    public List<string>? Include { get; set; }

    public List<string>? Exclude { get; set; }
}

internal sealed class RawCapabilities
{
    public bool? Discovery { get; set; }

    public bool? Execution { get; set; }

    public bool? PullRequests { get; set; }
}

internal sealed class RawDiscovery
{
    public List<string>? Categories { get; set; }

    public int? MaxFindingsPerRun { get; set; }

    public string? MinConfidence { get; set; }

    public string? RejectionCooldown { get; set; }
}

internal sealed class RawTriggers
{
    public bool? Manual { get; set; }

    public bool? Schedule { get; set; }

    public List<RawEventTrigger>? Events { get; set; }
}

internal sealed class RawEventTrigger
{
    public string? Event { get; set; }

    public string? Action { get; set; }
}

internal sealed class RawProvider
{
    public string? Id { get; set; }

    public string? Kind { get; set; }

    public bool? Enabled { get; set; }

    public string? Billing { get; set; }
}

internal sealed class RawModels
{
    public RawModelSelection? Default { get; set; }

    public Dictionary<string, RawModelSelection>? Activities { get; set; }
}

internal sealed class RawModelSelection
{
    public string? Provider { get; set; }

    public string? Tier { get; set; }

    public string? Model { get; set; }

    public string? ReasoningEffort { get; set; }
}

internal sealed class RawBudget
{
    public string? Currency { get; set; }

    public RawMoneyLimits? Limits { get; set; }

    public RawTokenLimits? Tokens { get; set; }

    public RawExecutionLimits? Execution { get; set; }

    public decimal? ReserveFraction { get; set; }
}

internal sealed class RawMoneyLimits
{
    public decimal? PerTask { get; set; }

    public decimal? PerRun { get; set; }

    public decimal? Daily { get; set; }

    public decimal? Monthly { get; set; }
}

internal sealed class RawTokenLimits
{
    public long? PerTask { get; set; }

    public long? PerRun { get; set; }
}

internal sealed class RawExecutionLimits
{
    public string? TaskTimeout { get; set; }

    public string? RunTimeout { get; set; }

    public int? MaxConcurrentTasks { get; set; }
}

internal sealed class RawRisk
{
    public string? AutoAuthorizeMax { get; set; }

    public List<RawRiskRule>? Rules { get; set; }
}

internal sealed class RawRiskRule
{
    public List<string>? Paths { get; set; }

    public string? Minimum { get; set; }
}

internal sealed class RawPaths
{
    public List<string>? Allowed { get; set; }

    public List<string>? Forbidden { get; set; }
}

internal sealed class RawCommand
{
    public List<string>? Run { get; set; }

    public string? Timeout { get; set; }

    public string? WorkingDirectory { get; set; }

    public bool? Network { get; set; }
}

internal sealed class RawValidation
{
    public List<string>? Required { get; set; }

    public List<string>? Optional { get; set; }
}

internal sealed class RawPullRequests
{
    public bool? Draft { get; set; }

    public string? BranchPrefix { get; set; }

    public List<string>? Labels { get; set; }

    public int? MaxOpen { get; set; }
}

internal sealed class RawReview
{
    public int? RequiredApprovals { get; set; }

    public List<string>? Integrations { get; set; }
}

internal sealed class RawRetry
{
    public int? MaxAttempts { get; set; }

    public string? Backoff { get; set; }
}

internal sealed class RawLogging
{
    public string? Level { get; set; }

    public string? Retention { get; set; }
}
