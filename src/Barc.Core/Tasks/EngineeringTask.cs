using Barc.Core.Domain;

namespace Barc.Core.Tasks;

/// <summary>
/// The engineering task aggregate: a unit of proposed work with an explicit, auditable lifecycle.
/// </summary>
/// <remarks>
/// This is the bootstrap skeleton of the aggregate. It enforces lifecycle and actor rules and records history.
/// Attempts, plans, authorization records and persistence are planned (see docs/roadmap, tasks BARC-022 and BARC-023).
/// </remarks>
public sealed class EngineeringTask
{
    private readonly List<TaskTransition> _history = [];

    /// <summary>Initializes a new task in the <see cref="TaskState.Discovered"/> state.</summary>
    /// <param name="id">The task identifier.</param>
    /// <param name="title">A short human-readable title.</param>
    /// <param name="risk">The current risk classification.</param>
    public EngineeringTask(TaskId id, string title, RiskLevel risk)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        Id = id;
        Title = title;
        Risk = risk;
        State = TaskState.Discovered;
    }

    /// <summary>Gets the task identifier.</summary>
    public TaskId Id { get; }

    /// <summary>Gets the task title.</summary>
    public string Title { get; }

    /// <summary>Gets the current risk classification.</summary>
    public RiskLevel Risk { get; }

    /// <summary>Gets the current lifecycle state.</summary>
    public TaskState State { get; private set; }

    /// <summary>Gets the ordered history of all transitions.</summary>
    public IReadOnlyList<TaskTransition> History => _history;

    /// <summary>Gets a value indicating whether the task has reached a terminal state.</summary>
    public bool IsTerminal => TaskLifecycle.IsTerminal(State);

    /// <summary>Moves the task to <paramref name="target"/> if the lifecycle and actor rules permit it.</summary>
    /// <param name="target">The requested state.</param>
    /// <param name="actor">Who requests the transition.</param>
    /// <param name="reason">Why the transition is requested.</param>
    /// <param name="occurredAt">When the transition happens.</param>
    /// <returns>The recorded transition.</returns>
    /// <exception cref="InvalidTaskTransitionException">The transition is not permitted.</exception>
    public TaskTransition TransitionTo(TaskState target, Actor actor, string reason, DateTimeOffset occurredAt)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        if (!TaskLifecycle.CanTransition(State, target))
        {
            throw new InvalidTaskTransitionException(Id, State, target, actor, "transition is not defined by the task lifecycle.");
        }

        if (!TaskLifecycle.IsActorPermitted(target, actor.Kind))
        {
            throw new InvalidTaskTransitionException(Id, State, target, actor, $"actors of kind {actor.Kind} may not perform this transition.");
        }

        if (target == TaskState.Authorized && Risk >= RiskLevel.High && actor.Kind != ActorKind.Human)
        {
            throw new InvalidTaskTransitionException(Id, State, target, actor, $"{Risk} risk tasks require human authorization.");
        }

        var transition = new TaskTransition(State, target, actor, reason, occurredAt);
        _history.Add(transition);
        State = target;
        return transition;
    }
}
