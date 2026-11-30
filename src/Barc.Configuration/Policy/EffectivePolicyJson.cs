using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Barc.Core.Text;

namespace Barc.Configuration.Policy;

/// <summary>
/// Deterministic, human-readable JSON rendering of an <see cref="EffectivePolicy"/> with the provenance of every value.
/// Used for golden tests and by <c>barc config explain</c> (BARC-015). Format version 1.
/// </summary>
public static class EffectivePolicyJson
{
    /// <summary>Renders <paramref name="policy"/> as indented JSON with LF line endings.</summary>
    /// <param name="policy">The effective policy.</param>
    public static string Write(EffectivePolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);
        var buffer = new ArrayBufferWriter<byte>();
        using (var w = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, NewLine = "\n" }))
        {
            w.WriteStartObject();
            w.WriteNumber("schema_version", 1);
            w.WriteString("repository", policy.Repository.Value);
            w.WriteString("central_policy_hash", policy.CentralPolicyHash);
            Value(w, "discovery", policy.Discovery, v => w.WriteBooleanValue(v));
            Value(w, "execution", policy.Execution, v => w.WriteBooleanValue(v));
            Value(w, "pull_requests", policy.PullRequests, v => w.WriteBooleanValue(v));
            Value(w, "automatic_merge", policy.AutomaticMerge, v => w.WriteBooleanValue(v));
            Value(w, "auto_authorize_max", policy.AutoAuthorizeMax, v => w.WriteStringValue(v is { } r ? KebabCase.Format(r) : "none"));
            Value(w, "required_approvals", policy.RequiredApprovals, v => w.WriteNumberValue(v));
            Value(w, "review_integrations", policy.ReviewIntegrations, v => Strings(w, v.Select(i => KebabCase.Format(i))));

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
                    w.WritePropertyName("tiers");
                    Strings(w, model.Tiers.Select(t => KebabCase.Format(t)));
                    w.WriteEndObject();
                }

                w.WriteEndArray();
                Shared(w, "budget_limits", provider.Limits);
                w.WriteEndObject();
            }

            w.WriteEndArray();
            w.WritePropertyName("models");
            w.WriteStartObject();
            Model(w, "default", policy.DefaultModel);
            foreach (var (activity, selection) in policy.ActivityModels)
            {
                Model(w, KebabCase.Format(activity), selection);
            }

            w.WriteEndObject();

            w.WritePropertyName("budget");
            w.WriteStartObject();
            Value(w, "currency", policy.Limits.Currency, v => w.WriteStringValue(v));
            foreach (var (key, limit) in new[] { ("per_task", policy.Limits.PerTask), ("per_run", policy.Limits.PerRun), ("daily", policy.Limits.Daily), ("monthly", policy.Limits.Monthly) })
            {
                Value(w, key, limit, v => w.WriteStringValue(Amount(v)));
            }

            Value(w, "tokens_per_task", policy.TokensPerTask, v => Nullable(w, v));
            Value(w, "tokens_per_run", policy.TokensPerRun, v => Nullable(w, v));
            Value(w, "task_timeout", policy.TaskTimeout, v => w.WriteStringValue(v.ToString("c", CultureInfo.InvariantCulture)));
            Value(w, "run_timeout", policy.RunTimeout, v => w.WriteStringValue(v.ToString("c", CultureInfo.InvariantCulture)));
            Value(w, "max_concurrent_tasks", policy.MaxConcurrentTasks, v => w.WriteNumberValue(v));
            Value(w, "reserve_fraction", policy.ReserveFraction, v => w.WriteStringValue(v.ToString(CultureInfo.InvariantCulture)));
            w.WritePropertyName("organization");
            if (policy.OrganizationBudget is { } organization)
            {
                w.WriteStartObject();
                Value(w, "id", organization.Id, v => w.WriteStringValue(v));
                Shared(w, "limits", organization.Limits);
                w.WriteEndObject();
            }
            else
            {
                w.WriteNullValue();
            }

            w.WriteEndObject();

            w.WritePropertyName("paths");
            w.WriteStartObject();
            w.WritePropertyName("analysis_include");
            Strings(w, policy.AnalysisScope.Include.Patterns.Select(p => p.Text));
            w.WritePropertyName("analysis_exclude");
            Strings(w, policy.AnalysisScope.Exclude.Patterns.Select(p => p.Text));
            w.WritePropertyName("writable_allowed");
            Strings(w, policy.Writable.Allowed.Patterns.Select(p => p.Text));
            w.WritePropertyName("writable_forbidden");
            Strings(w, policy.Writable.Forbidden.Patterns.Select(p => p.Text));
            w.WritePropertyName("protected");
            Strings(w, Core.Paths.ProtectedPaths.Patterns);
            w.WriteEndObject();

            w.WriteStartArray("risk_rules");
            foreach (var rule in policy.RiskRules)
            {
                w.WriteStartObject();
                w.WritePropertyName("paths");
                Strings(w, rule.Paths.Patterns.Select(p => p.Text));
                w.WriteString("minimum", KebabCase.Format(rule.Minimum));
                w.WriteString("source", rule.Source.ToString());
                w.WriteEndObject();
            }

            w.WriteEndArray();
            Value(w, "allowed_hosts", policy.AllowedHosts, v => Strings(w, v));
            w.WritePropertyName("commands");
            w.WriteStartObject();
            foreach (var (name, command) in policy.Commands)
            {
                w.WritePropertyName(name);
                w.WriteStartObject();
                w.WritePropertyName("run");
                Strings(w, command.Command.Run);
                w.WriteString("timeout", command.Command.Timeout.ToString("c", CultureInfo.InvariantCulture));
                Value(w, "network", command.Network, v => w.WriteBooleanValue(v));
                w.WriteEndObject();
            }

            w.WriteEndObject();
            w.WritePropertyName("validation_required");
            Strings(w, policy.RequiredValidation);
            w.WritePropertyName("validation_optional");
            Strings(w, policy.OptionalValidation);
            w.WritePropertyName("discovery_categories");
            Strings(w, policy.DiscoveryCategories.Select(c => c.Value));
            Value(w, "max_findings_per_run", policy.MaxFindingsPerRun, v => w.WriteNumberValue(v));
            Value(w, "min_confidence", policy.MinConfidence, v => w.WriteStringValue(KebabCase.Format(v)));
            Value(w, "max_open_pull_requests", policy.MaxOpenPullRequests, v => w.WriteNumberValue(v));
            w.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan) + "\n";
    }

    private static void Value<T>(Utf8JsonWriter w, string name, Effective<T> effective, Action<T> writeValue)
    {
        w.WritePropertyName(name);
        w.WriteStartObject();
        w.WritePropertyName("value");
        writeValue(effective.Value);
        w.WriteString("source", effective.Source.ToString());
        w.WriteEndObject();
    }

    /// <summary>Writes shared day and month totals; an unset period is <c>null</c> (no shared limit, no scope).</summary>
    private static void Shared(Utf8JsonWriter w, string name, EffectivePeriodLimits limits)
    {
        w.WritePropertyName(name);
        w.WriteStartObject();
        foreach (var (key, limit) in new[] { ("daily", limits.Daily), ("monthly", limits.Monthly) })
        {
            if (limit is { } l)
            {
                Value(w, key, l, v => w.WriteStringValue(Amount(v)));
            }
            else
            {
                w.WriteNull(key);
            }
        }

        w.WriteEndObject();
    }

    private static string Amount(Core.Budget.Money money) => (money.Amount / 1.0000000000000000000000000000m).ToString(CultureInfo.InvariantCulture);

    private static void Model(Utf8JsonWriter w, string name, EffectiveModelSelection selection)
    {
        w.WritePropertyName(name);
        w.WriteStartObject();
        w.WriteString("provider", selection.Provider);
        w.WriteString("tier", KebabCase.Format(selection.Tier));
        w.WriteString("model", selection.Model);
        w.WriteString("reasoning_effort", KebabCase.Format(selection.ReasoningEffort));
        w.WriteEndObject();
    }

    private static void Strings(Utf8JsonWriter w, IEnumerable<string> values)
    {
        w.WriteStartArray();
        foreach (var value in values)
        {
            w.WriteStringValue(value);
        }

        w.WriteEndArray();
    }

    private static void Nullable(Utf8JsonWriter w, long? value)
    {
        if (value is { } v)
        {
            w.WriteNumberValue(v);
        }
        else
        {
            w.WriteNullValue();
        }
    }
}
