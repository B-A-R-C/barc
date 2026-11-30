// Mutable DTOs mirroring barc-policy.yaml (snake_case via the naming convention). Validation and the immutable
// model live in PolicyValidator and CentralPolicy.
#pragma warning disable CA1812 // Instantiated by YamlDotNet via reflection.
#pragma warning disable CA2227 // Collection properties must be settable for deserialization.
#pragma warning disable CA1002 // List<T> is required by the deserializer.

using Barc.Configuration.Yaml;

namespace Barc.Configuration.Policy;

internal sealed class RawPolicy
{
    public int? SchemaVersion { get; set; }

    public RawOrganization? Organization { get; set; }

    public RawAutonomy? Autonomy { get; set; }

    public List<RawPolicyProvider>? Providers { get; set; }

    public string? PriceTable { get; set; }

    public RawPolicyBudget? Budget { get; set; }

    public RawNetwork? Network { get; set; }

    public List<RawRepositoryOverride>? Repositories { get; set; }
}

internal sealed class RawOrganization
{
    public string? Id { get; set; }

    public RawPeriodBudget? Budget { get; set; }
}

internal sealed class RawPeriodBudget
{
    public RawPeriodLimits? Limits { get; set; }
}

internal sealed class RawPeriodLimits
{
    public decimal? Daily { get; set; }

    public decimal? Monthly { get; set; }
}

internal sealed class RawAutonomy
{
    public string? MaxAutoAuthorize { get; set; }

    public bool? AllowExecution { get; set; }

    public bool? AllowPullRequests { get; set; }
}

internal sealed class RawPolicyProvider
{
    public string? Id { get; set; }

    public string? Kind { get; set; }

    public string? Billing { get; set; }

    public RawCredential? Credential { get; set; }

    public List<RawPolicyModel>? Models { get; set; }

    public RawPeriodBudget? Budget { get; set; }
}

internal sealed class RawCredential
{
    public string? Env { get; set; }
}

internal sealed class RawPolicyModel
{
    public string? Id { get; set; }

    public List<string>? Tiers { get; set; }
}

internal sealed class RawPolicyBudget
{
    public string? Currency { get; set; }

    public RawMoneyLimits? Limits { get; set; }
}

internal sealed class RawOverrideBudget
{
    public RawMoneyLimits? Limits { get; set; }
}

internal sealed class RawNetwork
{
    public List<string>? AllowedHosts { get; set; }
}

internal sealed class RawRepositoryOverride
{
    public string? Match { get; set; }

    public RawOverrideBudget? Budget { get; set; }

    public RawAutonomy? Autonomy { get; set; }
}
