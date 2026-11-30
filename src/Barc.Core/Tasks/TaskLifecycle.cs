using System.Collections.Frozen;
using Barc.Core.Domain;

namespace Barc.Core.Tasks;

/// <summary>
/// The authoritative definition of permitted task state transitions and of which actors may perform them.
/// </summary>
/// <remarks>
/// <para>
/// This table is the single source of truth for the lifecycle documented in
/// docs/architecture/task-lifecycle.md. Any change to it is a behavioral change and requires an ADR update.
/// </para>
/// <para>
/// Key invariants:
/// <list type="bullet">
/// <item>Discovery is separated from authorization: only <see cref="ActorKind.Human"/> and
/// <see cref="ActorKind.Policy"/> actors may move a task to <see cref="TaskState.Authorized"/>.</item>
/// <item>Agents never mark work as accepted: <see cref="TaskState.Completed"/> is reached only through
/// a human decision or an external platform event (e.g. a merge performed by a human).</item>
/// <item>Retrying a failed or blocked task returns it to <see cref="TaskState.Planned"/>, so execution
/// always requires a fresh authorization. An authorized task also returns to <see cref="TaskState.Planned"/> when
/// its plan is revised or its risk is raised (BARC-021), which invalidates the authorization.</item>
/// </list>
/// </para>
/// </remarks>
public static class TaskLifecycle
{
    private static readonly FrozenDictionary<TaskState, FrozenSet<TaskState>> Transitions =
        new Dictionary<TaskState, FrozenSet<TaskState>>
        {
            [TaskState.Discovered] = Set(TaskState.Evaluated, TaskState.Rejected, TaskState.Deferred, TaskState.Superseded),
            [TaskState.Evaluated] = Set(TaskState.Planned, TaskState.Rejected, TaskState.Deferred, TaskState.Superseded),
            [TaskState.Planned] = Set(TaskState.Authorized, TaskState.Rejected, TaskState.Deferred, TaskState.Blocked, TaskState.Superseded),
            [TaskState.Authorized] = Set(TaskState.Executing, TaskState.Planned, TaskState.Rejected, TaskState.Deferred, TaskState.Blocked, TaskState.Superseded),
            [TaskState.Executing] = Set(TaskState.Validating, TaskState.Failed, TaskState.Blocked),
            [TaskState.Validating] = Set(TaskState.Review, TaskState.Failed, TaskState.Blocked),
            [TaskState.Review] = Set(TaskState.Completed, TaskState.Rejected, TaskState.Planned, TaskState.Superseded),
            [TaskState.Deferred] = Set(TaskState.Evaluated, TaskState.Rejected, TaskState.Superseded),
            [TaskState.Blocked] = Set(TaskState.Planned, TaskState.Rejected, TaskState.Superseded),
            [TaskState.Failed] = Set(TaskState.Planned, TaskState.Rejected, TaskState.Superseded),
            [TaskState.Completed] = Set(),
            [TaskState.Rejected] = Set(),
            [TaskState.Superseded] = Set(),
        }.ToFrozenDictionary();

    private static readonly FrozenSet<ActorKind> AuthorizingActors = new[] { ActorKind.Human, ActorKind.Policy }.ToFrozenSet();
    private static readonly FrozenSet<ActorKind> AcceptingActors = new[] { ActorKind.Human, ActorKind.External }.ToFrozenSet();

    /// <summary>Gets all lifecycle states.</summary>
    public static IReadOnlyCollection<TaskState> States => Transitions.Keys;

    /// <summary>Returns <see langword="true"/> if no transition leaves <paramref name="state"/>.</summary>
    /// <param name="state">The state to inspect.</param>
    public static bool IsTerminal(TaskState state) => GetEntry(state).Count == 0;

    /// <summary>Returns the states reachable from <paramref name="state"/> in a single transition.</summary>
    /// <param name="state">The source state.</param>
    public static IReadOnlySet<TaskState> AllowedTransitions(TaskState state) => GetEntry(state);

    /// <summary>Returns <see langword="true"/> if the lifecycle permits moving from <paramref name="from"/> to <paramref name="to"/>.</summary>
    /// <param name="from">The source state.</param>
    /// <param name="to">The target state.</param>
    public static bool CanTransition(TaskState from, TaskState to) => GetEntry(from).Contains(to);

    /// <summary>
    /// Returns <see langword="true"/> if an actor of kind <paramref name="actor"/> may move a task into <paramref name="to"/>.
    /// </summary>
    /// <param name="to">The target state.</param>
    /// <param name="actor">The kind of actor requesting the transition.</param>
    public static bool IsActorPermitted(TaskState to, ActorKind actor) => to switch
    {
        TaskState.Authorized => AuthorizingActors.Contains(actor),
        TaskState.Completed => AcceptingActors.Contains(actor),
        _ => true,
    };

    private static FrozenSet<TaskState> GetEntry(TaskState state) =>
        Transitions.TryGetValue(state, out var targets)
            ? targets
            : throw new ArgumentOutOfRangeException(nameof(state), state, "Unknown task state.");

    private static FrozenSet<TaskState> Set(params TaskState[] states) => states.ToFrozenSet();
}
