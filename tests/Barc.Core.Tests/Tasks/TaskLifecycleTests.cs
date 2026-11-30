using Barc.Core.Domain;
using Barc.Core.Tasks;

namespace Barc.Core.Tests.Tasks;

public sealed class TaskLifecycleTests
{
    public static TheoryData<TaskState> AllStates => [.. Enum.GetValues<TaskState>()];

    [Theory]
    [MemberData(nameof(AllStates))]
    public void Every_state_is_defined_in_the_transition_table(TaskState state) =>
        Assert.Contains(state, TaskLifecycle.States);

    [Fact]
    public void Terminal_states_are_exactly_completed_rejected_and_superseded()
    {
        var terminal = Enum.GetValues<TaskState>().Where(TaskLifecycle.IsTerminal).ToHashSet();
        Assert.Equal(new HashSet<TaskState> { TaskState.Completed, TaskState.Rejected, TaskState.Superseded }, terminal);
    }

    [Theory]
    [MemberData(nameof(AllStates))]
    public void Every_state_can_reach_a_terminal_state(TaskState start)
    {
        // Guards against lifecycle dead ends: a task must never get stuck in a non-terminal state forever.
        var visited = new HashSet<TaskState>();
        var queue = new Queue<TaskState>([start]);
        while (queue.TryDequeue(out var state))
        {
            if (TaskLifecycle.IsTerminal(state))
            {
                return;
            }

            foreach (var next in TaskLifecycle.AllowedTransitions(state).Where(visited.Add))
            {
                queue.Enqueue(next);
            }
        }

        Assert.Fail($"No terminal state is reachable from {start}.");
    }

    [Theory]
    [InlineData(TaskState.Failed)]
    [InlineData(TaskState.Blocked)]
    [InlineData(TaskState.Review)]
    public void Re_execution_always_passes_through_planned_and_fresh_authorization(TaskState from)
    {
        Assert.DoesNotContain(TaskState.Executing, TaskLifecycle.AllowedTransitions(from));
        Assert.DoesNotContain(TaskState.Authorized, TaskLifecycle.AllowedTransitions(from));
        Assert.Contains(TaskState.Planned, TaskLifecycle.AllowedTransitions(from));
    }

    [Fact]
    public void Only_authorized_tasks_can_start_executing()
    {
        var sources = Enum.GetValues<TaskState>().Where(s => TaskLifecycle.CanTransition(s, TaskState.Executing));
        Assert.Equal([TaskState.Authorized], sources);
    }

    [Fact]
    public void Only_validated_proposals_can_enter_review()
    {
        var sources = Enum.GetValues<TaskState>().Where(s => TaskLifecycle.CanTransition(s, TaskState.Review));
        Assert.Equal([TaskState.Validating], sources);
    }

    [Theory]
    [InlineData(ActorKind.Human, true)]
    [InlineData(ActorKind.Policy, true)]
    [InlineData(ActorKind.Agent, false)]
    [InlineData(ActorKind.System, false)]
    [InlineData(ActorKind.External, false)]
    public void Only_humans_and_policy_may_authorize(ActorKind actor, bool permitted) =>
        Assert.Equal(permitted, TaskLifecycle.IsActorPermitted(TaskState.Authorized, actor));

    [Theory]
    [InlineData(ActorKind.Human, true)]
    [InlineData(ActorKind.External, true)]
    [InlineData(ActorKind.Agent, false)]
    [InlineData(ActorKind.System, false)]
    [InlineData(ActorKind.Policy, false)]
    public void Only_humans_and_external_platform_events_may_complete(ActorKind actor, bool permitted) =>
        Assert.Equal(permitted, TaskLifecycle.IsActorPermitted(TaskState.Completed, actor));
}
