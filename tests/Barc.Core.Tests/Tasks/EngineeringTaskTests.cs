using Barc.Core.Budget;
using Barc.Core.Domain;
using Barc.Core.Findings;
using Barc.Core.Paths;
using Barc.Core.Tasks;

namespace Barc.Core.Tests.Tasks;

public sealed class EngineeringTaskTests
{
    private const string Snapshot = "snap1:1111111111111111111111111111111111111111111111111111111111111111";
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
    private static readonly Actor Barc = new(ActorKind.System, "barc-planner");
    private static readonly Actor Agent = new(ActorKind.Agent, "session-1");
    private static readonly Actor Maintainer = new(ActorKind.Human, "maintainer");
    private static readonly Actor Policy = new(ActorKind.Policy, "policy-engine");
    private static readonly Actor GitHub = new(ActorKind.External, "github");
    private static readonly TaskOrigin Origin = TaskOrigin.FromFindings([FindingFingerprint.Parse("fp1:" + new string('a', 64))]);

    private static TaskPlanContent PlanContent(string summary = "Remove duplicated parser") => new(
        summary,
        [PathPattern.Compile("src/Parsing/**")],
        "dotnet build; dotnet test",
        ["Duplicate tokens in src/Parsing reduced to zero", "All tests pass"],
        new Money(0.40m, "USD"));

    private static EngineeringTask NewTask(RiskLevel risk = RiskLevel.Low) =>
        new(new TaskId(Guid.CreateVersion7(Now)), "Remove duplicated parsing helper", Origin, risk);

    private static EngineeringTask PlannedTask(RiskLevel risk = RiskLevel.Low)
    {
        var task = NewTask(risk);
        task.TransitionTo(TaskState.Evaluated, Barc, "scored", Now);
        task.Plan(PlanContent(), Agent, "initial plan", Now);
        return task;
    }

    private static EngineeringTask AuthorizedTask(RiskLevel risk = RiskLevel.Low)
    {
        var task = PlannedTask(risk);
        task.Authorize(1, Snapshot, Maintainer, "plan reviewed", Now);
        return task;
    }

    [Fact]
    public void New_tasks_start_discovered_with_empty_history()
    {
        var task = NewTask();
        Assert.Equal(TaskState.Discovered, task.State);
        Assert.Empty(task.History);
        Assert.Empty(task.Events);
        Assert.Null(task.CurrentPlan);
        Assert.False(task.IsTerminal);
        Assert.Equal(Origin, task.Origin);
    }

    [Fact]
    public void Happy_path_records_plans_authorization_attempt_and_transitions()
    {
        var task = NewTask();
        task.TransitionTo(TaskState.Evaluated, Barc, "scored", Now);
        var plan = task.Plan(PlanContent(), Agent, "plan drafted", Now);
        var authorization = task.Authorize(plan.Revision, Snapshot, Policy, "low risk within budget", Now, policyRuleId: "auto-authorize-low", budgetReservationId: "res-1");
        var attempt = task.StartAttempt(Snapshot, Barc, "attempt 1", Now);
        task.CompleteExecution("sha256:abc", Barc, "change set produced", Now);
        task.RecordValidation(passed: true, "validation/run-1.json", Barc, "all required checks passed", Now);
        task.TransitionTo(TaskState.Completed, GitHub, "merged by maintainer", Now);

        Assert.Equal(TaskState.Completed, task.State);
        Assert.Equal(1, plan.Revision);
        Assert.Equal(("auto-authorize-low", "res-1", RiskLevel.Low), (authorization.PolicyRuleId, authorization.BudgetReservationId, authorization.Risk));
        Assert.Equal(1, attempt.Number);
        var finished = Assert.Single(task.Attempts);
        Assert.Equal((AttemptOutcome.Proposed, "sha256:abc", "validation/run-1.json"), (finished.Outcome!.Value, finished.ChangeSetDigest, finished.ValidationReference));
        Assert.Equal(7, task.History.Count);
        Assert.All(task.History.Zip(task.History.Skip(1)), pair => Assert.Equal(pair.First.To, pair.Second.From));
        Assert.Null(task.CurrentAuthorization);
    }

    [Theory]
    [InlineData(TaskState.Authorized)]
    [InlineData(TaskState.Executing)]
    [InlineData(TaskState.Validating)]
    [InlineData(TaskState.Review)]
    public void Data_bearing_states_cannot_be_entered_through_the_generic_transition(TaskState target)
    {
        var task = AuthorizedTask();
        Assert.Throws<TaskInvariantViolationException>(() => task.TransitionTo(target, Maintainer, "shortcut", Now));
    }

    [Fact]
    public void Planned_cannot_be_entered_without_a_plan()
    {
        var task = NewTask();
        task.TransitionTo(TaskState.Evaluated, Barc, "scored", Now);
        Assert.Throws<TaskInvariantViolationException>(() => task.TransitionTo(TaskState.Planned, Barc, "no plan", Now));
        Assert.Equal(TaskState.Evaluated, task.State);
    }

    [Fact]
    public void Authorization_must_name_the_current_plan_revision()
    {
        var task = PlannedTask();
        task.Plan(PlanContent("revised"), Agent, "refined", Now);
        Assert.Equal(2, task.CurrentPlan!.Revision);
        Assert.Throws<TaskInvariantViolationException>(() => task.Authorize(1, Snapshot, Maintainer, "approving the old plan", Now));
        Assert.Equal(TaskState.Planned, task.State);
        Assert.Equal(2, task.Authorize(2, Snapshot, Maintainer, "approving the current plan", Now).PlanRevision);
    }

    [Fact]
    public void A_new_plan_revision_while_authorized_invalidates_the_authorization()
    {
        var task = AuthorizedTask();
        task.Plan(PlanContent("different change"), Agent, "scope changed", Now);

        Assert.Equal(TaskState.Planned, task.State);
        Assert.Null(task.CurrentAuthorization);
        Assert.Single(task.Authorizations);
        Assert.Contains("authorization invalidated", task.History[^1].Reason, StringComparison.Ordinal);
        Assert.Throws<InvalidTaskTransitionException>(() => task.StartAttempt(Snapshot, Barc, "execute old approval", Now));
    }

    [Fact]
    public void Agents_cannot_authorize_their_own_plans()
    {
        var task = PlannedTask();
        Assert.Throws<InvalidTaskTransitionException>(() => task.Authorize(1, Snapshot, Agent, "looks good to me", Now));
        Assert.Equal(TaskState.Planned, task.State);
    }

    [Theory]
    [InlineData(RiskLevel.High)]
    [InlineData(RiskLevel.Critical)]
    public void Policy_cannot_authorize_high_risk_tasks(RiskLevel risk)
    {
        var task = PlannedTask(risk);
        Assert.Throws<InvalidTaskTransitionException>(() => task.Authorize(1, Snapshot, Policy, "auto", Now, policyRuleId: "rule"));
        task.Authorize(1, Snapshot, Maintainer, "reviewed plan", Now);
        Assert.Equal(TaskState.Authorized, task.State);
    }

    [Fact]
    public void Policy_authorizations_must_name_a_rule_and_human_ones_must_not()
    {
        Assert.Throws<TaskInvariantViolationException>(() => PlannedTask().Authorize(1, Snapshot, Policy, "auto", Now));
        Assert.Throws<TaskInvariantViolationException>(() => PlannedTask().Authorize(1, Snapshot, Maintainer, "manual", Now, policyRuleId: "rule"));
    }

    [Theory]
    [InlineData("snap-1")]
    [InlineData("")]
    [InlineData("snap1:AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public void Authorizations_and_attempts_require_a_real_snapshot_id(string snapshotId)
    {
        Assert.Throws<ArgumentException>(() => PlannedTask().Authorize(1, snapshotId, Maintainer, "ok", Now));
        var task = AuthorizedTask();
        Assert.Throws<ArgumentException>(() => task.StartAttempt(snapshotId, Barc, "go", Now));
        Assert.Equal(TaskState.Authorized, task.State);
    }

    [Fact]
    public void Attempts_must_target_the_authorized_snapshot()
    {
        var task = AuthorizedTask();
        Assert.Throws<TaskInvariantViolationException>(() => task.StartAttempt("snap1:2222222222222222222222222222222222222222222222222222222222222222", Barc, "newer commit", Now));
        Assert.Equal(TaskState.Authorized, task.State);
        Assert.Empty(task.Attempts);
    }

    [Fact]
    public void Each_execution_creates_exactly_one_numbered_attempt_and_retries_need_reauthorization()
    {
        var task = AuthorizedTask();
        task.StartAttempt(Snapshot, Barc, "attempt 1", Now);
        task.TransitionTo(TaskState.Failed, Barc, "build failed", Now.AddMinutes(5));

        Assert.Equal(AttemptOutcome.Failed, task.Attempts[0].Outcome);
        Assert.Equal(Now.AddMinutes(5), task.Attempts[0].EndedAt);
        Assert.Null(task.CurrentAuthorization);

        task.TransitionTo(TaskState.Planned, Barc, "retry with same plan", Now);
        Assert.Throws<InvalidTaskTransitionException>(() => task.StartAttempt(Snapshot, Barc, "retry without approval", Now));
        task.Authorize(1, "snap1:2222222222222222222222222222222222222222222222222222222222222222", Maintainer, "retry approved on new commit", Now);
        var second = task.StartAttempt("snap1:2222222222222222222222222222222222222222222222222222222222222222", Barc, "attempt 2", Now);
        task.TransitionTo(TaskState.Blocked, Barc, "budget exhausted", Now);

        Assert.Equal(2, second.Number);
        Assert.Equal(2, task.AttemptCount);
        Assert.Equal(AttemptOutcome.Blocked, task.Attempts[1].Outcome);
        Assert.All(task.Attempts, a => Assert.False(a.IsOpen));
    }

    [Fact]
    public void Failed_validation_fails_the_attempt()
    {
        var task = AuthorizedTask();
        task.StartAttempt(Snapshot, Barc, "attempt 1", Now);
        task.CompleteExecution("sha256:abc", Barc, "diff extracted", Now);
        task.RecordValidation(passed: false, "validation/run-1.json", Barc, "test suite failed", Now);

        Assert.Equal(TaskState.Failed, task.State);
        Assert.Equal((AttemptOutcome.Failed, "validation/run-1.json"), (task.Attempts[0].Outcome!.Value, task.Attempts[0].ValidationReference));
    }

    [Fact]
    public void Changes_requested_in_review_produce_a_new_revision_needing_new_authorization()
    {
        var task = AuthorizedTask();
        task.StartAttempt(Snapshot, Barc, "attempt 1", Now);
        task.CompleteExecution("sha256:abc", Barc, "diff", Now);
        task.RecordValidation(true, "v1", Barc, "passed", Now);
        Assert.NotNull(task.CurrentAuthorization);

        task.Plan(PlanContent("address review"), Agent, "changes requested in review", Now);
        Assert.Equal((TaskState.Planned, 2), (task.State, task.CurrentPlan!.Revision));
        Assert.Null(task.CurrentAuthorization);
    }

    [Fact]
    public void Plans_cannot_be_recorded_while_executing()
    {
        var task = AuthorizedTask();
        task.StartAttempt(Snapshot, Barc, "attempt 1", Now);
        Assert.Throws<InvalidTaskTransitionException>(() => task.Plan(PlanContent(), Agent, "mid-flight change", Now));
    }

    [Fact]
    public void Anyone_may_raise_risk_but_only_humans_may_lower_it()
    {
        var task = PlannedTask(RiskLevel.Medium);
        task.ChangeRisk(RiskLevel.High, Agent, "touches serialization format", Now);
        Assert.Throws<TaskInvariantViolationException>(() => task.ChangeRisk(RiskLevel.Low, Agent, "seems fine", Now));
        Assert.Throws<TaskInvariantViolationException>(() => task.ChangeRisk(RiskLevel.Medium, Policy, "policy says fine", Now));
        task.ChangeRisk(RiskLevel.Medium, Maintainer, "format is internal", Now);

        Assert.Equal(RiskLevel.Medium, task.Risk);
        Assert.Equal([RiskLevel.High, RiskLevel.Medium], task.RiskHistory.Select(r => r.To));
        Assert.Throws<TaskInvariantViolationException>(() => task.ChangeRisk(RiskLevel.Medium, Maintainer, "no-op", Now));
    }

    [Fact]
    public void Raising_risk_above_the_authorized_level_invalidates_the_authorization()
    {
        var task = AuthorizedTask(RiskLevel.Low);
        task.ChangeRisk(RiskLevel.Medium, Barc, "public API affected", Now);

        Assert.Equal(TaskState.Planned, task.State);
        Assert.Null(task.CurrentAuthorization);
        Assert.Contains("risk raised from Low to Medium", task.History[^1].Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Raising_risk_after_policy_authorization_cannot_be_reauthorized_by_policy_when_high()
    {
        var task = PlannedTask(RiskLevel.Low);
        task.Authorize(1, Snapshot, Policy, "auto", Now, policyRuleId: "auto-low");
        task.ChangeRisk(RiskLevel.High, Barc, "security-sensitive path", Now);
        Assert.Throws<InvalidTaskTransitionException>(() => task.Authorize(1, Snapshot, Policy, "auto again", Now, policyRuleId: "auto-low"));
    }

    [Fact]
    public void Terminal_tasks_accept_no_further_changes()
    {
        var task = PlannedTask();
        task.TransitionTo(TaskState.Rejected, Maintainer, "not valuable", Now);
        foreach (var target in Enum.GetValues<TaskState>())
        {
            Assert.ThrowsAny<InvalidOperationException>(() => task.TransitionTo(target, Maintainer, "retry", Now));
        }

        Assert.Throws<TaskInvariantViolationException>(() => task.Plan(PlanContent(), Maintainer, "again", Now));
        Assert.Throws<TaskInvariantViolationException>(() => task.ChangeRisk(RiskLevel.High, Maintainer, "late", Now));
    }

    [Fact]
    public void Completed_requires_a_human_or_external_actor()
    {
        var task = AuthorizedTask();
        task.StartAttempt(Snapshot, Barc, "a1", Now);
        task.CompleteExecution("d", Barc, "diff", Now);
        task.RecordValidation(true, "v", Barc, "ok", Now);
        Assert.Throws<InvalidTaskTransitionException>(() => task.TransitionTo(TaskState.Completed, Agent, "I approve", Now));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_reason_is_required(string reason) =>
        Assert.ThrowsAny<ArgumentException>(() => NewTask().TransitionTo(TaskState.Evaluated, Barc, reason, Now));

    [Fact]
    public void Plans_require_scope_and_acceptance_criteria()
    {
        Assert.Throws<ArgumentException>(() => new TaskPlanContent("s", [], "v", ["a"], null));
        Assert.Throws<ArgumentException>(() => new TaskPlanContent("s", [PathPattern.Compile("src/**")], "v", [], null));
        Assert.Throws<ArgumentException>(() => new TaskPlanContent("s", [PathPattern.Compile("src/**")], "v", [" "], null));
    }

    [Fact]
    public void Origins_require_findings_or_a_definition_id()
    {
        Assert.Throws<ArgumentException>(() => TaskOrigin.FromFindings([]));
        Assert.Throws<ArgumentException>(() => TaskOrigin.FromDefinition("Not Kebab"));
        Assert.Equal("keep-api-docs-in-sync", TaskOrigin.FromDefinition("keep-api-docs-in-sync").DefinitionId);
        var a = FindingFingerprint.Parse("fp1:" + new string('b', 64));
        var b = FindingFingerprint.Parse("fp1:" + new string('a', 64));
        Assert.Equal(TaskOrigin.FromFindings([a, b, a]), TaskOrigin.FromFindings([b, a]));
    }

    [Fact]
    public void Actor_ids_must_not_be_empty() =>
        Assert.Throws<ArgumentException>(() => new Actor(ActorKind.Human, " "));
}
