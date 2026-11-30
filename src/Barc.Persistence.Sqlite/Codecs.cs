using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Barc.Core.Budget;
using Barc.Core.Domain;
using Barc.Core.Findings;
using Barc.Core.Paths;
using Barc.Core.Tasks;
using Barc.Core.Text;

namespace Barc.Persistence.Sqlite;

/// <summary>Explicit, versionable JSON mappings for stored payloads. No reflection: the stored format is the code below.</summary>
internal static class Codecs
{
    public static string Timestamp(DateTimeOffset value) => value.ToString("O", CultureInfo.InvariantCulture);

    public static DateTimeOffset ParseTimestamp(string value) =>
        DateTimeOffset.ParseExact(value, "O", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

    public static string Write(Action<Utf8JsonWriter> write)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            write(writer);
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    public static T Read<T>(string json, Func<JsonElement, T> read)
    {
        using var document = JsonDocument.Parse(json);
        return read(document.RootElement);
    }

    public static string Enum<TEnum>(TEnum value)
        where TEnum : struct, System.Enum => KebabCase.Format(value);

    public static TEnum ParseEnum<TEnum>(string? text)
        where TEnum : struct, System.Enum =>
        KebabCase.TryParse<TEnum>(text, out var value) ? value : throw new FormatException($"Unknown {typeof(TEnum).Name} '{text}'.");

    // ---- Task origin -------------------------------------------------------------------------------------------

    public static string Origin(TaskOrigin origin) => Write(w =>
    {
        w.WriteStartObject();
        if (origin.DefinitionId is { } definition)
        {
            w.WriteString("definition", definition);
        }
        else
        {
            w.WriteStartArray("fingerprints");
            foreach (var fingerprint in origin.Fingerprints)
            {
                w.WriteStringValue(fingerprint.Value);
            }

            w.WriteEndArray();
        }

        w.WriteEndObject();
    });

    public static TaskOrigin ParseOrigin(string json) => Read(json, e =>
        e.TryGetProperty("definition", out var definition)
            ? TaskOrigin.FromDefinition(definition.GetString()!)
            : TaskOrigin.FromFindings(e.GetProperty("fingerprints").EnumerateArray().Select(f => FindingFingerprint.Parse(f.GetString()!))));

    // ---- Task events -------------------------------------------------------------------------------------------

    public static (string Kind, string Payload) Event(TaskEvent taskEvent) => taskEvent switch
    {
        TaskTransitionRequested e => ("transition", Write(w => Object(w, () => w.WriteString("target", Enum(e.Target))))),
        TaskPlanned e => ("planned", Write(w => Object(w, () => Plan(w, e.Content)))),
        TaskAuthorized e => ("authorized", Write(w => Object(w, () =>
        {
            w.WriteNumber("plan_revision", e.PlanRevision);
            w.WriteString("snapshot_id", e.SnapshotId);
            w.WriteString("budget_reservation_id", e.BudgetReservationId);
            w.WriteString("policy_rule_id", e.PolicyRuleId);
        }))),
        TaskAttemptStarted e => ("attempt_started", Write(w => Object(w, () => w.WriteString("snapshot_id", e.SnapshotId)))),
        TaskExecutionCompleted e => ("execution_completed", Write(w => Object(w, () => w.WriteString("change_set_digest", e.ChangeSetDigest)))),
        TaskValidationRecorded e => ("validation_recorded", Write(w => Object(w, () =>
        {
            w.WriteBoolean("passed", e.Passed);
            w.WriteString("validation_reference", e.ValidationReference);
        }))),
        TaskRiskChanged e => ("risk_changed", Write(w => Object(w, () => w.WriteString("new_risk", Enum(e.NewRisk))))),
        _ => throw new ArgumentException($"Unknown task event type {taskEvent.GetType().Name}.", nameof(taskEvent)),
    };

    public static TaskEvent ParseEvent(string kind, Actor actor, string reason, DateTimeOffset at, string payload) => Read(payload, p => kind switch
    {
        "transition" => (TaskEvent)new TaskTransitionRequested(ParseEnum<TaskState>(p.GetProperty("target").GetString()), actor, reason, at),
        "planned" => new TaskPlanned(ParsePlan(p), actor, reason, at),
        "authorized" => new TaskAuthorized(
            p.GetProperty("plan_revision").GetInt32(),
            p.GetProperty("snapshot_id").GetString()!,
            p.GetProperty("budget_reservation_id").GetString(),
            p.GetProperty("policy_rule_id").GetString(),
            actor,
            reason,
            at),
        "attempt_started" => new TaskAttemptStarted(p.GetProperty("snapshot_id").GetString()!, actor, reason, at),
        "execution_completed" => new TaskExecutionCompleted(p.GetProperty("change_set_digest").GetString()!, actor, reason, at),
        "validation_recorded" => new TaskValidationRecorded(p.GetProperty("passed").GetBoolean(), p.GetProperty("validation_reference").GetString()!, actor, reason, at),
        "risk_changed" => new TaskRiskChanged(ParseEnum<RiskLevel>(p.GetProperty("new_risk").GetString()), actor, reason, at),
        _ => throw new FormatException($"Unknown task event kind '{kind}'."),
    });

    private static void Plan(Utf8JsonWriter w, TaskPlanContent plan)
    {
        w.WriteString("summary", plan.Summary);
        Strings(w, "scope", plan.Scope.Select(p => p.Text));
        w.WriteString("validation_strategy", plan.ValidationStrategy);
        Strings(w, "acceptance_criteria", plan.AcceptanceCriteria);
        if (plan.EstimatedCost is { } cost)
        {
            w.WriteStartObject("estimated_cost");
            w.WriteString("amount", cost.Amount.ToString(CultureInfo.InvariantCulture));
            w.WriteString("currency", cost.Currency);
            w.WriteEndObject();
        }
        else
        {
            w.WriteNull("estimated_cost");
        }
    }

    private static TaskPlanContent ParsePlan(JsonElement p)
    {
        var cost = p.GetProperty("estimated_cost");
        return new TaskPlanContent(
            p.GetProperty("summary").GetString()!,
            [.. StringList(p, "scope").Select(PathPattern.Compile)],
            p.GetProperty("validation_strategy").GetString()!,
            StringList(p, "acceptance_criteria"),
            cost.ValueKind == JsonValueKind.Null
                ? null
                : new Money(decimal.Parse(cost.GetProperty("amount").GetString()!, NumberStyles.Number, CultureInfo.InvariantCulture), cost.GetProperty("currency").GetString()!));
    }

    // ---- Findings ----------------------------------------------------------------------------------------------

    public static string Finding(Finding f) => Write(w => Object(w, () =>
    {
        w.WriteString("id", f.Id.Value.ToString("D"));
        w.WriteString("fingerprint", f.Fingerprint.Value);
        w.WriteString("category", f.Category.Value);
        w.WriteString("title", f.Title);
        w.WriteString("description", f.Description);
        w.WriteStartArray("evidence");
        foreach (var e in f.Evidence)
        {
            w.WriteStartObject();
            w.WriteString("kind", Enum(e.Kind));
            w.WriteString("summary", e.Summary);
            w.WriteString("source", e.Source);
            w.WritePropertyName("reference");
            Reference(w, e.Reference);
            w.WriteEndObject();
        }

        w.WriteEndArray();
        w.WriteStartArray("affected_locations");
        foreach (var location in f.AffectedLocations)
        {
            Reference(w, location);
        }

        w.WriteEndArray();
        w.WriteString("expected_benefit", f.ExpectedBenefit);
        w.WriteString("estimated_complexity", Enum(f.EstimatedComplexity));
        w.WriteString("confidence", Enum(f.Confidence));
        w.WriteString("risk", Enum(f.Risk));
        w.WriteString("suggested_validation", f.SuggestedValidation);
        Strings(w, "dependencies", f.Dependencies.Select(d => d.Value));
        w.WriteString("compatibility_implications", f.CompatibilityImplications);
        w.WriteString("producer", f.Producer);
        w.WriteString("observed_at_commit", f.ObservedAtCommit);
    }));

    public static Finding ParseFinding(string json) => Read(json, p => new Finding
    {
        Id = new FindingId(Guid.ParseExact(p.GetProperty("id").GetString()!, "D")),
        Fingerprint = FindingFingerprint.Parse(p.GetProperty("fingerprint").GetString()!),
        Category = new FindingCategory(p.GetProperty("category").GetString()!),
        Title = p.GetProperty("title").GetString()!,
        Description = p.GetProperty("description").GetString()!,
        Evidence = [.. p.GetProperty("evidence").EnumerateArray().Select(e => new Evidence(
            ParseEnum<EvidenceKind>(e.GetProperty("kind").GetString()),
            e.GetProperty("summary").GetString()!,
            e.GetProperty("source").GetString()!,
            ParseReference(e.GetProperty("reference"))))],
        AffectedLocations = [.. p.GetProperty("affected_locations").EnumerateArray().Select(l => ParseReference(l)!)],
        ExpectedBenefit = p.GetProperty("expected_benefit").GetString()!,
        EstimatedComplexity = ParseEnum<ComplexityLevel>(p.GetProperty("estimated_complexity").GetString()),
        Confidence = ParseEnum<ConfidenceLevel>(p.GetProperty("confidence").GetString()),
        Risk = ParseEnum<RiskLevel>(p.GetProperty("risk").GetString()),
        SuggestedValidation = p.GetProperty("suggested_validation").GetString()!,
        Dependencies = [.. StringList(p, "dependencies").Select(FindingFingerprint.Parse)],
        CompatibilityImplications = p.GetProperty("compatibility_implications").GetString(),
        Producer = p.GetProperty("producer").GetString()!,
        ObservedAtCommit = p.GetProperty("observed_at_commit").GetString()!,
    });

    private static void Reference(Utf8JsonWriter w, SourceReference? reference)
    {
        if (reference is null)
        {
            w.WriteNullValue();
            return;
        }

        w.WriteStartObject();
        w.WriteString("path", reference.Path);
        w.WriteString("symbol", reference.Symbol);
        Number(w, "start_line", reference.StartLine);
        Number(w, "end_line", reference.EndLine);
        w.WriteEndObject();
    }

    private static SourceReference? ParseReference(JsonElement e) =>
        e.ValueKind == JsonValueKind.Null
            ? null
            : new SourceReference(
                e.GetProperty("path").GetString()!,
                e.GetProperty("symbol").GetString(),
                e.GetProperty("start_line") is { ValueKind: JsonValueKind.Number } s ? s.GetInt32() : null,
                e.GetProperty("end_line") is { ValueKind: JsonValueKind.Number } n ? n.GetInt32() : null);

    // ---- helpers -----------------------------------------------------------------------------------------------

    private static void Object(Utf8JsonWriter w, Action body)
    {
        w.WriteStartObject();
        body();
        w.WriteEndObject();
    }

    private static void Strings(Utf8JsonWriter w, string name, IEnumerable<string> values)
    {
        w.WriteStartArray(name);
        foreach (var value in values)
        {
            w.WriteStringValue(value);
        }

        w.WriteEndArray();
    }

    private static List<string> StringList(JsonElement e, string name) =>
        [.. e.GetProperty(name).EnumerateArray().Select(v => v.GetString()!)];

    private static void Number(Utf8JsonWriter w, string name, int? value)
    {
        if (value is { } v)
        {
            w.WriteNumber(name, v);
        }
        else
        {
            w.WriteNull(name);
        }
    }
}
