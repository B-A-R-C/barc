using Barc.Core.Domain;
using Barc.Core.Tasks;

namespace Barc.Core.Tests.Tasks;

public sealed class EngineeringTaskTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
    private static readonly Actor Barc = new(ActorKind.System, "barc-planner");
    private static readonly Actor Agent = new(ActorKind.Agent, "session-1");
    private static readonly Actor Maintainer = new(ActorKind.Human, "maintainer");
    private static readonly Actor Policy = new(ActorKind.Policy, "auto-authorize-low-risk");

    private static EngineeringTask NewTask(RiskLevel risk = RiskLevel.Low) =>
        new(new TaskId(Guid.CreateVersion7(Now)), "Remove duplicated parsing helper", risk);

    [Fact]
    public void New_tasks_start_discovered_with_empty_history()
    {
        var task = NewTask();
        Assert.Equal(TaskState.Discovered, task.State);
        Assert.Empty(task.History);
        Assert.False(task.IsTerminal);
    }

    [Fact]
    public void Happy_path_records_every_transition_in_order()
    {
        var task = NewTask();
        task.TransitionTo(TaskState.Evaluated, Barc, "scored", Now);
        task.TransitionTo(TaskState.Planned, Agent, "plan drafted", Now);
        task.TransitionTo(TaskState.Authorized, Policy, "low risk within budget", Now);
        task.TransitionTo(TaskState.Executing, Barc, "attempt 1", Now);
        task.TransitionTo(TaskState.Validating, Barc, "change set produced", Now);
        task.TransitionTo(TaskState.Review, Barc, "all required checks passed", Now);
        task.TransitionTo(TaskState.Completed, new Actor(ActorKind.External, "github"), "merged by maintainer", Now);

        Assert.Equal(TaskState.Completed, task.State);
        Assert.True(task.IsTerminal);
        Assert.Equal(7, task.History.Count);
        Assert.Equal(TaskState.Discovered, task.History[0].From);
        Assert.All(task.History.Zip(task.History.Skip(1)), pair => Assert.Equal(pair.First.To, pair.Second.From));
    }

    [Fact]
    public void Undefined_transitions_are_rejected_without_changing_state()
    {
        var task = NewTask();
        var ex = Assert.Throws<InvalidTaskTransitionException>(() => task.TransitionTo(TaskState.Executing, Barc, "skip ahead", Now));
        Assert.Equal(TaskState.Discovered, ex.From);
        Assert.Equal(TaskState.Executing, ex.To);
        Assert.Equal(TaskState.Discovered, task.State);
        Assert.Empty(task.History);
    }

    [Fact]
    public void Agents_cannot_authorize_their_own_plans()
    {
        var task = PlannedTask(RiskLevel.Low);
        Assert.Throws<InvalidTaskTransitionException>(() => task.TransitionTo(TaskState.Authorized, Agent, "looks good to me", Now));
        Assert.Equal(TaskState.Planned, task.State);
    }

    [Theory]
    [InlineData(RiskLevel.High)]
    [InlineData(RiskLevel.Critical)]
    public void Policy_cannot_authorize_high_risk_tasks(RiskLevel risk)
    {
        var task = PlannedTask(risk);
        Assert.Throws<InvalidTaskTransitionException>(() => task.TransitionTo(TaskState.Authorized, Policy, "auto", Now));
        task.TransitionTo(TaskState.Authorized, Maintainer, "reviewed plan", Now);
        Assert.Equal(TaskState.Authorized, task.State);
    }

    [Fact]
    public void Terminal_tasks_accept_no_further_transitions()
    {
        var task = NewTask();
        task.TransitionTo(TaskState.Rejected, Maintainer, "not valuable", Now);
        foreach (var target in Enum.GetValues<TaskState>())
        {
            Assert.Throws<InvalidTaskTransitionException>(() => task.TransitionTo(target, Maintainer, "retry", Now));
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_reason_is_required(string reason)
    {
        var task = NewTask();
        Assert.ThrowsAny<ArgumentException>(() => task.TransitionTo(TaskState.Evaluated, Barc, reason, Now));
    }

    [Fact]
    public void Actor_ids_must_not_be_empty() =>
        Assert.Throws<ArgumentException>(() => new Actor(ActorKind.Human, " "));

    private static EngineeringTask PlannedTask(RiskLevel risk)
    {
        var task = NewTask(risk);
        task.TransitionTo(TaskState.Evaluated, Barc, "scored", Now);
        task.TransitionTo(TaskState.Planned, Agent, "plan drafted", Now);
        return task;
    }
}
