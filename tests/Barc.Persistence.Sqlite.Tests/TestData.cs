using Barc.Core.Budget;
using Barc.Core.Domain;
using Barc.Core.Findings;
using Barc.Core.Paths;
using Barc.Core.Tasks;

namespace Barc.Persistence.Sqlite.Tests;

internal static class TestData
{
    public static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.FromHours(1));
    public static readonly Actor SystemActor = new(ActorKind.System, "barc");
    public static readonly Actor Agent = new(ActorKind.Agent, "session-1");
    public static readonly Actor Maintainer = new(ActorKind.Human, "maintainer");
    public static readonly Actor Policy = new(ActorKind.Policy, "policy-engine");

    private static int _counter;

    public static FindingFingerprint Fingerprint(char c) => FindingFingerprint.Parse("fp1:" + new string(c, 64));

    public static EngineeringTask NewTask(string title = "Remove duplicated parser") =>
        new(new TaskId(Guid.CreateVersion7(Now.AddTicks(Interlocked.Increment(ref _counter)))), title, TaskOrigin.FromFindings([Fingerprint('a'), Fingerprint('b')]), RiskLevel.Low);

    /// <summary>A task that exercises every event type, including quotes and non-ASCII text in stored values.</summary>
    public static EngineeringTask BusyTask()
    {
        var task = NewTask("Fix \"quoted\" title — naïve café ☕");
        task.TransitionTo(TaskState.Evaluated, SystemActor, "scored", Now);
        task.Plan(new TaskPlanContent("summary", [PathPattern.Compile("src/**"), PathPattern.Compile("*.md")], "dotnet test", ["tests pass", "no new warnings"], new Money(1.2345m, "EUR")), Agent, "initial", Now.AddMinutes(1));
        task.Authorize(1, "snap1:1111111111111111111111111111111111111111111111111111111111111111", Policy, "low risk", Now.AddMinutes(2), policyRuleId: "auto-low", budgetReservationId: "res-1");
        task.StartAttempt("snap1:1111111111111111111111111111111111111111111111111111111111111111", SystemActor, "attempt 1", Now.AddMinutes(3));
        task.TransitionTo(TaskState.Failed, SystemActor, "build failed", Now.AddMinutes(4));
        task.Plan(new TaskPlanContent("revised", [PathPattern.Compile("src/Parsing/**")], "dotnet test", ["tests pass"], null), Agent, "fix build", Now.AddMinutes(5));
        task.ChangeRisk(RiskLevel.Medium, Agent, "wider scope", Now.AddMinutes(6));
        task.Authorize(2, "snap1:2222222222222222222222222222222222222222222222222222222222222222", Maintainer, "approved", Now.AddMinutes(7));
        task.StartAttempt("snap1:2222222222222222222222222222222222222222222222222222222222222222", SystemActor, "attempt 2", Now.AddMinutes(8));
        task.CompleteExecution("sha256:abc", SystemActor, "diff", Now.AddMinutes(9));
        task.RecordValidation(true, "validation/2.json", SystemActor, "passed", Now.AddMinutes(10));
        return task;
    }

    public static Finding Finding(FindingFingerprint? fingerprint = null) => new()
    {
        Id = FindingId.New(TimeProvider.System),
        Fingerprint = fingerprint ?? Fingerprint('c'),
        Category = FindingCategory.Duplication,
        Title = "Duplicate parser",
        Description = "Two \"identical\" parsers — naïve copy.",
        Evidence =
        [
            new Evidence(EvidenceKind.ToolOutput, "token match", "barc.duplication", new SourceReference("src/a.cs", "A.Parse", 10, 20)),
            new Evidence(EvidenceKind.ModelAssessment, "looks duplicated", "ai-discovery"),
        ],
        AffectedLocations = [new SourceReference("src/a.cs", "A.Parse", 10, 20), new SourceReference("src/b.cs")],
        ExpectedBenefit = "One parser instead of two",
        EstimatedComplexity = ComplexityLevel.Small,
        Confidence = ConfidenceLevel.High,
        Risk = RiskLevel.Low,
        SuggestedValidation = "dotnet test",
        Dependencies = [Fingerprint('d')],
        CompatibilityImplications = null,
        Producer = "barc.duplication/tokens",
        ObservedAtCommit = "0123456789abcdef0123456789abcdef01234567",
    };
}
