using System.Buffers;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Barc.Configuration.Diagnostics;
using Barc.Configuration.Model;
using Barc.Configuration.Yaml;
using Barc.Core.Budget;
using Barc.Core.Domain;
using Barc.Core.Findings;
using Barc.Core.Paths;
using Barc.Core.Providers;
using Barc.Core.Text;

namespace Barc.Configuration.Policy;

/// <summary>Semantic validation of a central policy and construction of the immutable model.</summary>
internal sealed partial class PolicyValidator(DiagnosticBag diagnostics, string? baseDirectory)
{
    public static readonly IReadOnlySet<int> SupportedSchemaVersions = new HashSet<int> { 1 };

    public CentralPolicy? Validate(RawPolicy raw, PolicySource source)
    {
        if (raw.SchemaVersion is not { } version || !SupportedSchemaVersions.Contains(version))
        {
            diagnostics.Error(DiagnosticCodes.PolicySchemaVersion, "schema_version", raw.SchemaVersion is null
                ? "The 'schema_version' key is required. Use 'schema_version: 1'."
                : $"Policy schema version {raw.SchemaVersion} is not supported by this BARC version (supported: 1).");
            return null;
        }

        string? organization = null;
        if (raw.Organization?.Id is { } orgId)
        {
            if (OrganizationId().IsMatch(orgId))
            {
                organization = orgId;
            }
            else
            {
                diagnostics.Error(DiagnosticCodes.PolicyInvalidIdentifier, "organization.id", $"'{orgId}' is not a valid organization id (1-100 of A-Z a-z 0-9 . _ -).");
            }
        }

        var autonomy = Autonomy(raw.Autonomy, "autonomy");
        var budget = Budget(raw.Budget);
        var organizationLimits = SharedLimits(raw.Organization?.Budget?.Limits, budget.Currency, "organization.budget.limits");
        if (organizationLimits.IsSet && raw.Organization?.Id is null)
        {
            diagnostics.Error(
                DiagnosticCodes.PolicyRequiredValueMissing,
                "organization.id",
                "'organization.budget' requires 'organization.id': the id names the organization-wide ledger scope.");
        }

        WithinOrganization(budget.Limits.Daily, budget.Limits.Monthly, organizationLimits, "budget.limits");
        var providers = Providers(raw.Providers, budget.Currency);
        for (var i = 0; i < providers.Count; i++)
        {
            WithinOrganization(providers[i].Limits.Daily, providers[i].Limits.Monthly, organizationLimits, $"providers[{i}].budget.limits");
        }

        var priceTablePath = PriceTable(raw.PriceTable);
        var policy = new CentralPolicy
        {
            SchemaVersion = version,
            Source = source,
            OrganizationId = organization,
            OrganizationLimits = organizationLimits,
            Autonomy = new PolicyAutonomy(autonomy.MaxAutoAuthorize, autonomy.AllowExecution ?? false, autonomy.AllowPullRequests ?? false),
            Providers = providers,
            PriceTableReference = priceTablePath is null ? null : raw.PriceTable,
            PriceTablePath = priceTablePath,
            Budget = budget,
            AllowedHosts = Hosts(raw.Network?.AllowedHosts),
            Repositories = [],
            ContentHash = string.Empty,
        };
        policy = policy with { Repositories = Overrides(raw.Repositories, policy) };
        return diagnostics.HasErrors ? null : WithHash(policy);
    }

    /// <summary>Returns <paramref name="policy"/> with its <see cref="CentralPolicy.ContentHash"/> computed over the canonical content.</summary>
    public static CentralPolicy WithHash(CentralPolicy policy)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var w = new Utf8JsonWriter(buffer))
        {
            w.WriteStartObject();
            w.WriteNumber("schema_version", policy.SchemaVersion);
            w.WriteString("organization", policy.OrganizationId);
            // Keys added after schema v1 shipped are written only when set, so policies that do not use them keep their hash.
            if (policy.OrganizationLimits.IsSet)
            {
                SharedLimits(w, "organization_limits", policy.OrganizationLimits);
            }

            Autonomy(w, "autonomy", policy.Autonomy.MaxAutoAuthorize, true, policy.Autonomy.AllowExecution, policy.Autonomy.AllowPullRequests);
            w.WriteStartArray("providers");
            foreach (var provider in policy.Providers)
            {
                w.WriteStartObject();
                w.WriteString("id", provider.Id);
                w.WriteString("kind", KebabCase.Format(provider.Kind));
                w.WriteString("billing", KebabCase.Format(provider.Billing));
                w.WriteString("credential_env", provider.CredentialEnvironmentVariable);
                w.WriteStartArray("models");
                foreach (var model in provider.Models)
                {
                    w.WriteStartObject();
                    w.WriteString("id", model.Id);
                    w.WriteStartArray("tiers");
                    foreach (var tier in model.Tiers)
                    {
                        w.WriteStringValue(KebabCase.Format(tier));
                    }

                    w.WriteEndArray();
                    w.WriteEndObject();
                }

                w.WriteEndArray();
                if (provider.Limits.IsSet)
                {
                    SharedLimits(w, "limits", provider.Limits);
                }

                w.WriteEndObject();
            }

            w.WriteEndArray();
            // The reference as written, not the resolved absolute path: the hash identifies content, not location.
            w.WriteString("price_table", policy.PriceTableReference);
            w.WriteString("currency", policy.Budget.Currency);
            Limits(w, "limits", policy.Budget.Limits);
            w.WriteStartArray("allowed_hosts");
            foreach (var host in policy.AllowedHosts)
            {
                w.WriteStringValue(host);
            }

            w.WriteEndArray();
            w.WriteStartArray("repositories");
            foreach (var repository in policy.Repositories)
            {
                w.WriteStartObject();
                w.WriteString("match", repository.Match.Text);
                if (repository.Limits is { } limits)
                {
                    Limits(w, "limits", limits);
                }

                if (repository.Autonomy is { } a)
                {
                    Autonomy(w, "autonomy", a.MaxAutoAuthorize, a.RestrictMaxAutoAuthorize, a.AllowExecution, a.AllowPullRequests);
                }

                w.WriteEndObject();
            }

            w.WriteEndArray();
            w.WriteEndObject();
        }

        return policy with { ContentHash = "sha256:" + Convert.ToHexStringLower(SHA256.HashData(buffer.WrittenSpan)) };
    }

    private (RiskLevel? MaxAutoAuthorize, bool Restricted, bool? AllowExecution, bool? AllowPullRequests) Autonomy(RawAutonomy? raw, string path)
    {
        RiskLevel? max = null;
        if (raw?.MaxAutoAuthorize is { } text && text != "none")
        {
            if (!KebabCase.TryParse<RiskLevel>(text, out var level))
            {
                diagnostics.Error(DiagnosticCodes.PolicyInvalidEnumValue, $"{path}.max_auto_authorize", $"'{text}' is not one of: none, low, medium.");
            }
            else if (level > RiskLevel.Medium)
            {
                diagnostics.Error(DiagnosticCodes.PolicyAutonomyCeiling, $"{path}.max_auto_authorize", "Automatic authorization is capped at 'medium'; high and critical risk always require a human.");
            }
            else
            {
                max = level;
            }
        }

        return (max, raw?.MaxAutoAuthorize is not null, raw?.AllowExecution, raw?.AllowPullRequests);
    }

    private List<PolicyProvider> Providers(List<RawPolicyProvider>? raw, string currency)
    {
        var result = new List<PolicyProvider>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < (raw?.Count ?? 0); i++)
        {
            var item = raw![i];
            var path = $"providers[{i}]";
            if (item.Id is null || !FindingCategory.IsValid(item.Id))
            {
                diagnostics.Error(DiagnosticCodes.PolicyInvalidIdentifier, $"{path}.id", "Provider ids are required lowercase kebab-case identifiers.");
                continue;
            }

            if (!ids.Add(item.Id))
            {
                diagnostics.Error(DiagnosticCodes.PolicyDuplicateIdentifier, $"{path}.id", $"Provider '{item.Id}' is defined more than once.");
            }

            var kind = RequiredEnum<ProviderKind>(item.Kind, $"{path}.kind");
            var billing = RequiredEnum<BillingModel>(item.Billing, $"{path}.billing");
            string? credential = null;
            if (item.Credential is not null)
            {
                if (item.Credential.Env is { } env && EnvironmentVariableName().IsMatch(env))
                {
                    credential = env;
                }
                else
                {
                    diagnostics.Error(
                        DiagnosticCodes.PolicyInvalidCredentialReference,
                        $"{path}.credential.env",
                        "Credentials are referenced by environment variable name only (e.g. 'env: ANTHROPIC_API_KEY'); secret values never belong in the policy file.");
                }
            }

            var models = new List<PolicyModel>();
            var modelIds = new HashSet<string>(StringComparer.Ordinal);
            for (var m = 0; m < (item.Models?.Count ?? 0); m++)
            {
                var model = item.Models![m];
                var modelPath = $"{path}.models[{m}]";
                if (model.Id is not { Length: > 0 and <= 128 } modelId || modelId.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)))
                {
                    diagnostics.Error(DiagnosticCodes.PolicyInvalidIdentifier, $"{modelPath}.id", "Model ids are required, 1-128 characters, without whitespace.");
                    continue;
                }

                if (!modelIds.Add(modelId))
                {
                    diagnostics.Error(DiagnosticCodes.PolicyDuplicateIdentifier, $"{modelPath}.id", $"Model '{modelId}' is listed more than once for provider '{item.Id}'.");
                }

                var tiers = new List<ModelTier>();
                for (var t = 0; t < (model.Tiers?.Count ?? 0); t++)
                {
                    if (KebabCase.TryParse<ModelTier>(model.Tiers![t], out var tier))
                    {
                        if (!tiers.Contains(tier))
                        {
                            tiers.Add(tier);
                        }
                    }
                    else
                    {
                        diagnostics.Error(DiagnosticCodes.PolicyInvalidEnumValue, $"{modelPath}.tiers[{t}]", $"'{model.Tiers[t]}' is not a known tier ({string.Join(", ", KebabCase.Names<ModelTier>())}).");
                    }
                }

                if (model.Tiers is not { Count: > 0 })
                {
                    diagnostics.Error(DiagnosticCodes.PolicyRequiredValueMissing, $"{modelPath}.tiers", "Each model must serve at least one tier.");
                }

                models.Add(new PolicyModel(modelId, tiers));
            }

            result.Add(new PolicyProvider(item.Id, kind, billing, credential, models)
            {
                Limits = SharedLimits(item.Budget?.Limits, currency, $"{path}.budget.limits"),
            });
        }

        return result;
    }

    private string? PriceTable(string? path)
    {
        if (path is null)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(path) || path.Any(char.IsControl))
        {
            diagnostics.Error(DiagnosticCodes.PolicyInvalidPath, "price_table", "'price_table' must be a file path.");
            return null;
        }

        // Qualify the base first: Path.GetFullPath(path, basePath) requires a fully qualified base (e.g. "/ops" is not one on Windows).
        return Path.GetFullPath(path, Path.GetFullPath(baseDirectory ?? Directory.GetCurrentDirectory()));
    }

    private PolicyBudget Budget(RawPolicyBudget? raw)
    {
        var currency = raw?.Currency ?? "USD";
        if (!Money.IsValidCurrency(currency))
        {
            diagnostics.Error(DiagnosticCodes.PolicyInvalidBudget, "budget.currency", $"'{currency}' is not a three-letter uppercase ISO 4217 currency code.");
            currency = "USD";
        }

        return new PolicyBudget(currency, Limits(raw?.Limits, currency, "budget.limits"));
    }

    private MoneyLimits Limits(RawMoneyLimits? raw, string currency, string path)
    {
        Money? Amount(decimal? value, string key)
        {
            if (value is < 0)
            {
                diagnostics.Error(DiagnosticCodes.PolicyInvalidBudget, $"{path}.{key}", "Budget limits must not be negative.");
                return null;
            }

            return value is { } v ? new Money(v, currency) : null;
        }

        var limits = new MoneyLimits(Amount(raw?.PerTask, "per_task"), Amount(raw?.PerRun, "per_run"), Amount(raw?.Daily, "daily"), Amount(raw?.Monthly, "monthly"));
        (Money? Value, string Key)[] ordered = [(limits.PerTask, "per_task"), (limits.PerRun, "per_run"), (limits.Daily, "daily"), (limits.Monthly, "monthly")];
        for (var narrow = 0; narrow < ordered.Length; narrow++)
        {
            for (var broad = narrow + 1; broad < ordered.Length; broad++)
            {
                if (ordered[narrow].Value is { } n && ordered[broad].Value is { } b && n.Amount > b.Amount)
                {
                    diagnostics.Error(DiagnosticCodes.PolicyInvalidBudget, $"{path}.{ordered[narrow].Key}", $"'{ordered[narrow].Key}' ({n}) exceeds '{ordered[broad].Key}' ({b}).");
                }
            }
        }

        return limits;
    }

    /// <summary>Validates shared day and month totals (provider or organization): non-negative, daily ≤ monthly.</summary>
    private PeriodLimits SharedLimits(RawPeriodLimits? raw, string currency, string path)
    {
        Money? Amount(decimal? value, string key)
        {
            if (value is < 0)
            {
                diagnostics.Error(DiagnosticCodes.PolicyInvalidBudget, $"{path}.{key}", "Budget limits must not be negative.");
                return null;
            }

            return value is { } v ? new Money(v, currency) : null;
        }

        var limits = new PeriodLimits(Amount(raw?.Daily, "daily"), Amount(raw?.Monthly, "monthly"));
        if (limits is { Daily: { } d, Monthly: { } m } && d.Amount > m.Amount)
        {
            diagnostics.Error(DiagnosticCodes.PolicyInvalidBudget, $"{path}.daily", $"'daily' ({d}) exceeds 'monthly' ({m}).");
        }

        return limits;
    }

    /// <summary>Reports day or month limits that exceed the organization-wide total for the same period.</summary>
    private void WithinOrganization(Money? daily, Money? monthly, PeriodLimits organization, string path)
    {
        foreach (var (value, total, key) in new[] { (daily, organization.Daily, "daily"), (monthly, organization.Monthly, "monthly") })
        {
            if (value is { } v && total is { } t && v.Amount > t.Amount)
            {
                diagnostics.Error(
                    DiagnosticCodes.PolicyBudgetExceedsOrganization,
                    $"{path}.{key}",
                    $"'{key}' ({v}) exceeds the organization-wide total 'organization.budget.limits.{key}' ({t}).");
            }
        }
    }

    private List<string> Hosts(List<string>? hosts)
    {
        var result = new List<string>();
        for (var i = 0; i < (hosts?.Count ?? 0); i++)
        {
            var host = hosts![i];
            if (host is null || host.Length > 253 || !HostName().IsMatch(host))
            {
                diagnostics.Error(DiagnosticCodes.PolicyInvalidHost, $"network.allowed_hosts[{i}]", $"'{host}' is not an exact lowercase host name (no scheme, port, path or wildcard).");
            }
            else if (result.Contains(host))
            {
                diagnostics.Error(DiagnosticCodes.PolicyDuplicateIdentifier, $"network.allowed_hosts[{i}]", $"Host '{host}' is listed more than once.");
            }
            else
            {
                result.Add(host);
            }
        }

        return result;
    }

    private List<RepositoryOverride> Overrides(List<RawRepositoryOverride>? raw, CentralPolicy organization)
    {
        var result = new List<RepositoryOverride>();
        for (var i = 0; i < (raw?.Count ?? 0); i++)
        {
            var item = raw![i];
            var path = $"repositories[{i}]";
            if (!PathPattern.TryCompile(item.Match, out var match, out var error))
            {
                diagnostics.Error(DiagnosticCodes.PolicyInvalidPattern, $"{path}.match", $"Invalid repository pattern '{item.Match}': {error}");
                continue;
            }

            MoneyLimits? limits = null;
            if (item.Budget?.Limits is { } rawLimits)
            {
                limits = Limits(rawLimits, organization.Budget.Currency, $"{path}.budget.limits");
                (Money? Override, Money? Organization, string Key)[] pairs =
                [
                    (limits.PerTask, organization.Budget.Limits.PerTask, "per_task"),
                    (limits.PerRun, organization.Budget.Limits.PerRun, "per_run"),
                    (limits.Daily, organization.Budget.Limits.Daily, "daily"),
                    (limits.Monthly, organization.Budget.Limits.Monthly, "monthly"),
                ];
                foreach (var (value, org, key) in pairs)
                {
                    if (value is { } v && org is { } o && v.Amount > o.Amount)
                    {
                        diagnostics.Error(DiagnosticCodes.PolicyOverrideWidens, $"{path}.budget.limits.{key}", $"Repository overrides may only narrow: {v} exceeds the organization's {o}.");
                    }
                }

                WithinOrganization(limits.Daily, limits.Monthly, organization.OrganizationLimits, $"{path}.budget.limits");
            }

            PolicyAutonomyOverride? autonomy = null;
            if (item.Autonomy is not null)
            {
                var (max, restricted, execution, pullRequests) = Autonomy(item.Autonomy, $"{path}.autonomy");
                var org = organization.Autonomy;
                if (restricted && max is { } m && (org.MaxAutoAuthorize is null || m > org.MaxAutoAuthorize))
                {
                    diagnostics.Error(DiagnosticCodes.PolicyOverrideWidens, $"{path}.autonomy.max_auto_authorize", "Repository overrides may only lower automatic authorization.");
                }

                if (execution == true && !org.AllowExecution)
                {
                    diagnostics.Error(DiagnosticCodes.PolicyOverrideWidens, $"{path}.autonomy.allow_execution", "Repository overrides cannot allow execution the organization does not allow.");
                }

                if (pullRequests == true && !org.AllowPullRequests)
                {
                    diagnostics.Error(DiagnosticCodes.PolicyOverrideWidens, $"{path}.autonomy.allow_pull_requests", "Repository overrides cannot allow pull requests the organization does not allow.");
                }

                autonomy = new PolicyAutonomyOverride(max, restricted, execution, pullRequests);
            }

            result.Add(new RepositoryOverride(match, limits, autonomy));
        }

        return result;
    }

    private TEnum RequiredEnum<TEnum>(string? text, string path)
        where TEnum : struct, Enum
    {
        if (KebabCase.TryParse<TEnum>(text, out var value))
        {
            return value;
        }

        diagnostics.Error(
            text is null ? DiagnosticCodes.PolicyRequiredValueMissing : DiagnosticCodes.PolicyInvalidEnumValue,
            path,
            $"{(text is null ? "A value is required" : $"'{text}' is not valid")}; use one of: {string.Join(", ", KebabCase.Names<TEnum>())}.");
        return default;
    }

    private static void Autonomy(Utf8JsonWriter w, string name, RiskLevel? max, bool restricted, bool? execution, bool? pullRequests)
    {
        w.WriteStartObject(name);
        if (restricted)
        {
            w.WriteString("max_auto_authorize", max is { } m ? KebabCase.Format(m) : "none");
        }

        if (execution is { } e)
        {
            w.WriteBoolean("allow_execution", e);
        }

        if (pullRequests is { } p)
        {
            w.WriteBoolean("allow_pull_requests", p);
        }

        w.WriteEndObject();
    }

    private static void Limits(Utf8JsonWriter w, string name, MoneyLimits limits)
    {
        w.WriteStartObject(name);
        foreach (var (key, value) in new[] { ("per_task", limits.PerTask), ("per_run", limits.PerRun), ("daily", limits.Daily), ("monthly", limits.Monthly) })
        {
            if (value is { } v)
            {
                // Normalize the decimal scale so equal amounts (100, 100.0) produce identical canonical bytes.
                w.WriteString(key, (v.Amount / 1.0000000000000000000000000000m).ToString(CultureInfo.InvariantCulture));
            }
        }

        w.WriteEndObject();
    }

    private static void SharedLimits(Utf8JsonWriter w, string name, PeriodLimits limits) =>
        Limits(w, name, new MoneyLimits(null, null, limits.Daily, limits.Monthly));

    [GeneratedRegex("^[A-Za-z0-9._-]{1,100}$", RegexOptions.CultureInvariant)]
    private static partial Regex OrganizationId();

    [GeneratedRegex("^[A-Z_][A-Z0-9_]{0,127}$", RegexOptions.CultureInvariant)]
    private static partial Regex EnvironmentVariableName();

    [GeneratedRegex(@"^[a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?(\.[a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?)+$", RegexOptions.CultureInvariant)]
    private static partial Regex HostName();
}
