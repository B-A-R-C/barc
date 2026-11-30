using Barc.Core.Domain;
using Barc.Core.Paths;
using Barc.Core.Tasks;

namespace Barc.Core.Tests.Tasks;

public sealed class TaskRehydrationTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
    private static readonly Actor Barc = new(ActorKind.System, "barc");
    private static readonly Actor Agent = new(ActorKind.Agent, "session-1");
    private static readonly Actor Maintainer = new(ActorKind.Human, "maintainer");
    private static readonly TaskPlanContent Content = new("s", [PathPattern.Compile("src/**")], "dotnet test", ["tests pass"], null);

    private static EngineeringTask BusyTask()
    {
        var task = new EngineeringTask(new TaskId(Guid.CreateVersion7(Now)), "title", TaskOrigin.FromDefinition("keep-docs-current"), RiskLevel.Low);
        task.TransitionTo(TaskState.Evaluated, Barc, "scored", Now);
        task.Plan(Content, Agent, "initial", Now);
        task.Authorize(1, "snap1:1111111111111111111111111111111111111111111111111111111111111111", Maintainer, "ok", Now);
        task.StartAttempt("snap1:1111111111111111111111111111111111111111111111111111111111111111", Barc, "a1", Now);
        task.TransitionTo(TaskState.Failed, Barc, "build failed", Now);
        task.Plan(Content, Agent, "fix build", Now);
        task.ChangeRisk(RiskLevel.Medium, Agent, "wider scope", Now);
        task.Authorize(2, "snap1:2222222222222222222222222222222222222222222222222222222222222222", Maintainer, "ok again", Now);
        task.StartAttempt("snap1:2222222222222222222222222222222222222222222222222222222222222222", Barc, "a2", Now);
        task.CompleteExecution("sha256:x", Barc, "diff", Now);
        task.RecordValidation(true, "v2", Barc, "passed", Now);
        return task;
    }

    [Fact]
    public void Round_trip_reproduces_every_observable_detail()
    {
        var original = BusyTask();
        var copy = EngineeringTask.Rehydrate(original.ToSnapshot());

        Assert.Equal(original.State, copy.State);
        Assert.Equal(original.Risk, copy.Risk);
        Assert.Equal(original.History, copy.History);
        Assert.Equal(original.Plans, copy.Plans);
        Assert.Equal(original.Authorizations, copy.Authorizations);
        Assert.Equal(original.CurrentAuthorization, copy.CurrentAuthorization);
        Assert.Equal(original.Attempts, copy.Attempts);
        Assert.Equal(original.RiskHistory, copy.RiskHistory);
        Assert.Equal(original.Events, copy.Events);
    }

    [Fact]
    public void A_gap_in_the_history_is_rejected()
    {
        var snapshot = BusyTask().ToSnapshot();
        var withGap = snapshot with { Events = [.. snapshot.Events.Where((_, i) => i != 2)] };   // drop the authorization
        var ex = Assert.Throws<CorruptTaskHistoryException>(() => EngineeringTask.Rehydrate(withGap));
        Assert.Equal(2, ex.EventIndex);
    }

    [Fact]
    public void Reordered_events_are_rejected()
    {
        var events = BusyTask().ToSnapshot().Events.ToList();
        (events[3], events[4]) = (events[4], events[3]);
        var snapshot = BusyTask().ToSnapshot() with { Events = events };
        Assert.Throws<CorruptTaskHistoryException>(() => EngineeringTask.Rehydrate(snapshot));
    }

    [Fact]
    public void Events_after_a_terminal_state_are_rejected()
    {
        var task = BusyTask();
        task.TransitionTo(TaskState.Rejected, Maintainer, "closed without merge", Now);
        var snapshot = task.ToSnapshot();
        var extended = snapshot with { Events = [.. snapshot.Events, new TaskTransitionRequested(TaskState.Planned, Maintainer, "reopen", Now)] };
        var ex = Assert.Throws<CorruptTaskHistoryException>(() => EngineeringTask.Rehydrate(extended));
        Assert.Equal(snapshot.Events.Count, ex.EventIndex);
    }

    [Fact]
    public void Forged_authorizations_are_rejected_on_replay()
    {
        var snapshot = BusyTask().ToSnapshot();
        var events = snapshot.Events.ToList();
        events[2] = new TaskAuthorized(1, "snap1:1111111111111111111111111111111111111111111111111111111111111111", null, null, Agent, "self-approved", Now);
        Assert.Throws<CorruptTaskHistoryException>(() => EngineeringTask.Rehydrate(snapshot with { Events = events }));
    }

    [Fact]
    public void Invalid_creation_data_is_reported_as_corruption() =>
        Assert.Throws<CorruptTaskHistoryException>(() => EngineeringTask.Rehydrate(BusyTask().ToSnapshot() with { Title = " " }));
}
