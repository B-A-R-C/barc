using Barc.Core.Domain;

namespace Barc.Core.Tasks;

/// <summary>The persisted form of a task: its creation data and ordered events.</summary>
/// <param name="Id">The task id.</param>
/// <param name="Title">The title.</param>
/// <param name="Origin">Why the task exists.</param>
/// <param name="InitialRisk">The risk at creation.</param>
/// <param name="Events">Every event, in order.</param>
public sealed record TaskSnapshot(TaskId Id, string Title, TaskOrigin Origin, RiskLevel InitialRisk, IReadOnlyList<TaskEvent> Events);

/// <summary>
/// The engineering task aggregate: a unit of proposed work whose lifecycle invariants (ADR-0010) are enforced here,
/// independently of the orchestration code that drives it.
/// </summary>
/// <remarks>
/// <para>
/// Every change is an immutable <see cref="TaskEvent"/> applied by one validating method; the task is the replay of
/// its events. The intent-revealing methods (<see cref="Plan"/>, <see cref="Authorize"/>, <see cref="StartAttempt"/>,
/// <see cref="CompleteExecution"/>, <see cref="RecordValidation"/>, <see cref="ChangeRisk"/>) are the only way into
/// states that need data; <see cref="TransitionTo"/> handles the remaining transitions.
/// </para>
/// <para>Key invariants:</para>
/// <list type="bullet">
/// <item><see cref="TaskState.Planned"/> requires a plan; a new plan revision invalidates any authorization.</item>
/// <item><see cref="TaskState.Authorized"/> requires an <see cref="AuthorizationRecord"/> for the current plan revision by a
/// human, or by a named policy rule for risk below <see cref="RiskLevel.High"/>.</item>
/// <item>Each entry into <see cref="TaskState.Executing"/> starts exactly one numbered attempt against the authorized snapshot.</item>
/// <item>Risk may be raised by anyone; lowering requires a human. Raising risk while authorized returns the task to planning.</item>
/// <item>Nothing changes after a terminal state. The aggregate performs no I/O and reads no clock.</item>
/// </list>
/// </remarks>
public sealed class EngineeringTask
{
    private static readonly HashSet<TaskState> DataBearingStates = [TaskState.Authorized, TaskState.Executing, TaskState.Validating, TaskState.Review];

    private readonly List<TaskEvent> _events = [];
    private readonly List<TaskState> _stateAfterEvent = [];
    private readonly List<TaskTransition> _history = [];
    private readonly List<TaskPlan> _plans = [];
    private readonly List<AuthorizationRecord> _authorizations = [];
    private readonly List<TaskAttempt> _attempts = [];
    private readonly List<RiskChange> _riskHistory = [];

    /// <summary>Initializes a new task in the <see cref="TaskState.Discovered"/> state.</summary>
    /// <param name="id">The task identifier.</param>
    /// <param name="title">A short human-readable title.</param>
    /// <param name="origin">The findings or task definition the task comes from.</param>
    /// <param name="risk">The initial risk classification.</param>
    public EngineeringTask(TaskId id, string title, TaskOrigin origin, RiskLevel risk)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(origin);
        if (!Enum.IsDefined(risk))
        {
            throw new ArgumentOutOfRangeException(nameof(risk), risk, "Unknown risk level.");
        }

        Id = id;
        Title = title;
        Origin = origin;
        InitialRisk = risk;
        Risk = risk;
        State = TaskState.Discovered;
    }

    /// <summary>Gets the task identifier.</summary>
    public TaskId Id { get; }

    /// <summary>Gets the task title.</summary>
    public string Title { get; }

    /// <summary>Gets why the task exists.</summary>
    public TaskOrigin Origin { get; }

    /// <summary>Gets the risk at creation.</summary>
    public RiskLevel InitialRisk { get; }

    /// <summary>Gets the current risk classification.</summary>
    public RiskLevel Risk { get; private set; }

    /// <summary>Gets the current lifecycle state.</summary>
    public TaskState State { get; private set; }

    /// <summary>Gets a value indicating whether the task has reached a terminal state.</summary>
    public bool IsTerminal => TaskLifecycle.IsTerminal(State);

    /// <summary>Gets every event, in order.</summary>
    public IReadOnlyList<TaskEvent> Events => _events;

    /// <summary>Gets the number of events applied.</summary>
    public int EventCount => _events.Count;

    /// <summary>Returns the task's state immediately after the event at <paramref name="eventIndex"/> was applied.</summary>
    /// <param name="eventIndex">Zero-based index into <see cref="Events"/>.</param>
    public TaskState StateAfter(int eventIndex) => _stateAfterEvent[eventIndex];

    /// <summary>Gets the ordered history of all state transitions.</summary>
    public IReadOnlyList<TaskTransition> History => _history;

    /// <summary>Gets all plan revisions, oldest first.</summary>
    public IReadOnlyList<TaskPlan> Plans => _plans;

    /// <summary>Gets the latest plan revision, if any.</summary>
    public TaskPlan? CurrentPlan => _plans.Count > 0 ? _plans[^1] : null;

    /// <summary>Gets every authorization ever granted, oldest first.</summary>
    public IReadOnlyList<AuthorizationRecord> Authorizations => _authorizations;

    /// <summary>Gets the authorization currently in force, or <see langword="null"/> if none.</summary>
    public AuthorizationRecord? CurrentAuthorization { get; private set; }

    /// <summary>Gets all execution attempts, oldest first.</summary>
    public IReadOnlyList<TaskAttempt> Attempts => _attempts;

    /// <summary>Gets the number of attempts started, for enforcing <c>retry.max_attempts</c>.</summary>
    public int AttemptCount => _attempts.Count;

    /// <summary>Gets all risk changes, oldest first.</summary>
    public IReadOnlyList<RiskChange> RiskHistory => _riskHistory;

    /// <summary>Rebuilds a task by replaying persisted events through the same validation as live changes.</summary>
    /// <param name="snapshot">The persisted task.</param>
    /// <exception cref="CorruptTaskHistoryException">The events do not form a valid history.</exception>
    public static EngineeringTask Rehydrate(TaskSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        EngineeringTask task;
        try
        {
            task = new EngineeringTask(snapshot.Id, snapshot.Title, snapshot.Origin, snapshot.InitialRisk);
        }
        catch (ArgumentException ex)
        {
            throw new CorruptTaskHistoryException($"Task {snapshot.Id} has invalid creation data: {ex.Message}", ex);
        }

        for (var i = 0; i < snapshot.Events.Count; i++)
        {
            try
            {
                task.Apply(snapshot.Events[i] ?? throw new ArgumentException("Null event."));
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
            {
                throw new CorruptTaskHistoryException($"Task {snapshot.Id}: event {i} ({snapshot.Events[i]?.GetType().Name}) cannot be replayed: {ex.Message}", ex)
                {
                    EventIndex = i,
                };
            }
        }

        return task;
    }

    /// <summary>Returns the persisted form of this task.</summary>
    public TaskSnapshot ToSnapshot() => new(Id, Title, Origin, InitialRisk, [.. _events]);

    /// <summary>
    /// Performs a transition that needs no additional data: evaluating, deferring, blocking, failing, rejecting,
    /// superseding, completing, or returning to <see cref="TaskState.Planned"/> with the existing plan.
    /// </summary>
    /// <param name="target">The requested state. <see cref="TaskState.Authorized"/>, <see cref="TaskState.Executing"/>,
    /// <see cref="TaskState.Validating"/> and <see cref="TaskState.Review"/> require their dedicated methods.</param>
    /// <param name="actor">Who requests the transition.</param>
    /// <param name="reason">Why.</param>
    /// <param name="occurredAt">When.</param>
    /// <returns>The recorded transition.</returns>
    public TaskTransition TransitionTo(TaskState target, Actor actor, string reason, DateTimeOffset occurredAt) =>
        ApplyAndReturnTransition(new TaskTransitionRequested(target, actor, reason, occurredAt));

    /// <summary>Records a new plan revision and moves the task to <see cref="TaskState.Planned"/>.</summary>
    /// <param name="content">The plan.</param>
    /// <param name="actor">Who produced it.</param>
    /// <param name="reason">Why (e.g. "initial plan", "changes requested in review").</param>
    /// <param name="occurredAt">When.</param>
    /// <returns>The new plan revision.</returns>
    public TaskPlan Plan(TaskPlanContent content, Actor actor, string reason, DateTimeOffset occurredAt)
    {
        Apply(new TaskPlanned(content, actor, reason, occurredAt));
        return _plans[^1];
    }

    /// <summary>Authorizes the current plan revision for one repository snapshot.</summary>
    /// <param name="planRevision">The revision being approved; must be the current one.</param>
    /// <param name="snapshotId">The repository snapshot the approval applies to (<see cref="Repositories.RepositorySnapshot.Id"/>, <c>snap1:</c> format).</param>
    /// <param name="actor">A human, or a policy (which also needs <paramref name="policyRuleId"/>).</param>
    /// <param name="reason">Why.</param>
    /// <param name="occurredAt">When.</param>
    /// <param name="policyRuleId">The authorizing policy rule; required for policy actors, forbidden otherwise.</param>
    /// <param name="budgetReservationId">The backing budget reservation, if any.</param>
    /// <returns>The authorization record.</returns>
    public AuthorizationRecord Authorize(int planRevision, string snapshotId, Actor actor, string reason, DateTimeOffset occurredAt, string? policyRuleId = null, string? budgetReservationId = null)
    {
        Apply(new TaskAuthorized(planRevision, snapshotId, budgetReservationId, policyRuleId, actor, reason, occurredAt));
        return CurrentAuthorization!;
    }

    /// <summary>Starts a new execution attempt and moves the task to <see cref="TaskState.Executing"/>.</summary>
    /// <param name="snapshotId">The snapshot to execute against; must equal the authorized snapshot.</param>
    /// <param name="actor">Who starts it.</param>
    /// <param name="reason">Why.</param>
    /// <param name="occurredAt">When.</param>
    /// <returns>The new attempt.</returns>
    public TaskAttempt StartAttempt(string snapshotId, Actor actor, string reason, DateTimeOffset occurredAt)
    {
        Apply(new TaskAttemptStarted(snapshotId, actor, reason, occurredAt));
        return _attempts[^1];
    }

    /// <summary>Records the change set of the current attempt and moves the task to <see cref="TaskState.Validating"/>.</summary>
    /// <param name="changeSetDigest">Digest of the change set.</param>
    /// <param name="actor">Who records it.</param>
    /// <param name="reason">Why.</param>
    /// <param name="occurredAt">When.</param>
    public void CompleteExecution(string changeSetDigest, Actor actor, string reason, DateTimeOffset occurredAt) =>
        Apply(new TaskExecutionCompleted(changeSetDigest, actor, reason, occurredAt));

    /// <summary>Records validation results: passed → <see cref="TaskState.Review"/>, failed → <see cref="TaskState.Failed"/>.</summary>
    /// <param name="passed">Whether every required validation step passed.</param>
    /// <param name="validationReference">Reference to the machine-readable results.</param>
    /// <param name="actor">Who records it.</param>
    /// <param name="reason">Why.</param>
    /// <param name="occurredAt">When.</param>
    public void RecordValidation(bool passed, string validationReference, Actor actor, string reason, DateTimeOffset occurredAt) =>
        Apply(new TaskValidationRecorded(passed, validationReference, actor, reason, occurredAt));

    /// <summary>Reclassifies the task's risk.</summary>
    /// <param name="newRisk">The new risk; must differ from the current one.</param>
    /// <param name="actor">Who changes it; lowering requires a human.</param>
    /// <param name="reason">Why.</param>
    /// <param name="occurredAt">When.</param>
    public void ChangeRisk(RiskLevel newRisk, Actor actor, string reason, DateTimeOffset occurredAt) =>
        Apply(new TaskRiskChanged(newRisk, actor, reason, occurredAt));

    private TaskTransition ApplyAndReturnTransition(TaskEvent taskEvent)
    {
        Apply(taskEvent);
        return _history[^1];
    }

    /// <summary>Validates and applies one event. The single place where task state changes.</summary>
    private void Apply(TaskEvent taskEvent)
    {
        ArgumentNullException.ThrowIfNull(taskEvent.Actor);
        ArgumentException.ThrowIfNullOrWhiteSpace(taskEvent.Reason);
        if (IsTerminal)
        {
            throw Violation(taskEvent, $"the task is {State}, a terminal state; no further changes are allowed.");
        }

        switch (taskEvent)
        {
            case TaskTransitionRequested e:
                if (DataBearingStates.Contains(e.Target))
                {
                    throw Violation(e, $"{e.Target} requires its dedicated operation (Authorize, StartAttempt, CompleteExecution or RecordValidation).");
                }

                if (e.Target == TaskState.Planned && CurrentPlan is null)
                {
                    throw Violation(e, "Planned requires a plan; use Plan(...).");
                }

                Move(e.Target, e);
                break;

            case TaskPlanned e:
                ArgumentNullException.ThrowIfNull(e.Content);
                if (State != TaskState.Planned && !TaskLifecycle.CanTransition(State, TaskState.Planned))
                {
                    throw new InvalidTaskTransitionException(Id, State, TaskState.Planned, e.Actor, "a plan cannot be recorded in this state.");
                }

                _plans.Add(new TaskPlan(_plans.Count + 1, e.Content, e.Actor, e.OccurredAt));
                if (State != TaskState.Planned)
                {
                    Move(TaskState.Planned, e, CurrentAuthorization is null ? e.Reason : $"plan revised to revision {_plans.Count}; authorization invalidated: {e.Reason}");
                }

                break;

            case TaskAuthorized e:
                RequireSnapshotId(e.SnapshotId);
                if (State != TaskState.Planned)
                {
                    throw new InvalidTaskTransitionException(Id, State, TaskState.Authorized, e.Actor, "only planned tasks can be authorized.");
                }

                if (!TaskLifecycle.IsActorPermitted(TaskState.Authorized, e.Actor.Kind))
                {
                    throw new InvalidTaskTransitionException(Id, State, TaskState.Authorized, e.Actor, $"actors of kind {e.Actor.Kind} may not authorize.");
                }

                if (e.PlanRevision != CurrentPlan!.Revision)
                {
                    throw Violation(e, $"authorization names plan revision {e.PlanRevision}, but the current revision is {CurrentPlan.Revision}.");
                }

                if (e.Actor.Kind == ActorKind.Policy)
                {
                    if (string.IsNullOrWhiteSpace(e.PolicyRuleId))
                    {
                        throw Violation(e, "policy authorizations must name the policy rule.");
                    }

                    if (Risk >= RiskLevel.High)
                    {
                        throw new InvalidTaskTransitionException(Id, State, TaskState.Authorized, e.Actor, $"{Risk} risk tasks require human authorization.");
                    }
                }
                else if (e.PolicyRuleId is not null)
                {
                    throw Violation(e, "only policy authorizations carry a policy rule id.");
                }

                var authorization = new AuthorizationRecord(e.Actor, e.PlanRevision, e.SnapshotId, Risk, e.BudgetReservationId, e.PolicyRuleId, e.Reason, e.OccurredAt);
                Move(TaskState.Authorized, e);
                _authorizations.Add(authorization);
                CurrentAuthorization = authorization;
                break;

            case TaskAttemptStarted e:
                RequireSnapshotId(e.SnapshotId);
                if (State != TaskState.Authorized)
                {
                    throw new InvalidTaskTransitionException(Id, State, TaskState.Executing, e.Actor, "only authorized tasks can start an attempt.");
                }

                if (!string.Equals(e.SnapshotId, CurrentAuthorization!.SnapshotId, StringComparison.Ordinal))
                {
                    throw Violation(e, $"the attempt targets snapshot '{e.SnapshotId}', but the authorization covers '{CurrentAuthorization.SnapshotId}'.");
                }

                Move(TaskState.Executing, e);
                _attempts.Add(new TaskAttempt(_attempts.Count + 1, CurrentAuthorization.PlanRevision, e.SnapshotId, e.OccurredAt, null, null, null, null));
                break;

            case TaskExecutionCompleted e:
                ArgumentException.ThrowIfNullOrWhiteSpace(e.ChangeSetDigest);
                if (State != TaskState.Executing)
                {
                    throw new InvalidTaskTransitionException(Id, State, TaskState.Validating, e.Actor, "only executing tasks can complete execution.");
                }

                Move(TaskState.Validating, e);
                _attempts[^1] = _attempts[^1] with { ChangeSetDigest = e.ChangeSetDigest };
                break;

            case TaskValidationRecorded e:
                ArgumentException.ThrowIfNullOrWhiteSpace(e.ValidationReference);
                var target = e.Passed ? TaskState.Review : TaskState.Failed;
                if (State != TaskState.Validating)
                {
                    throw new InvalidTaskTransitionException(Id, State, target, e.Actor, "only validating tasks can record validation results.");
                }

                _attempts[^1] = _attempts[^1] with { ValidationReference = e.ValidationReference };
                Move(target, e);
                break;

            case TaskRiskChanged e:
                if (!Enum.IsDefined(e.NewRisk))
                {
                    throw new ArgumentOutOfRangeException(nameof(taskEvent), e.NewRisk, "Unknown risk level.");
                }

                if (e.NewRisk == Risk)
                {
                    throw Violation(e, $"risk is already {Risk}.");
                }

                if (e.NewRisk < Risk && e.Actor.Kind != ActorKind.Human)
                {
                    throw Violation(e, $"lowering risk from {Risk} to {e.NewRisk} requires a human; {e.Actor.Kind} actors may only raise it.");
                }

                _riskHistory.Add(new RiskChange(Risk, e.NewRisk, e.Actor, e.Reason, e.OccurredAt));
                Risk = e.NewRisk;
                if (State == TaskState.Authorized && e.NewRisk > CurrentAuthorization!.Risk)
                {
                    Move(TaskState.Planned, e, $"authorization invalidated: risk raised from {CurrentAuthorization.Risk} to {e.NewRisk}: {e.Reason}");
                }

                break;

            default:
                throw new ArgumentException($"Unknown task event type {taskEvent.GetType().Name}.", nameof(taskEvent));
        }

        _events.Add(taskEvent);
        _stateAfterEvent.Add(State);
    }

    /// <summary>Performs a validated state change and its side effects on attempts and authorization.</summary>
    private void Move(TaskState target, TaskEvent cause, string? reason = null)
    {
        if (!TaskLifecycle.CanTransition(State, target))
        {
            throw new InvalidTaskTransitionException(Id, State, target, cause.Actor, "transition is not defined by the task lifecycle.");
        }

        if (!TaskLifecycle.IsActorPermitted(target, cause.Actor.Kind))
        {
            throw new InvalidTaskTransitionException(Id, State, target, cause.Actor, $"actors of kind {cause.Actor.Kind} may not perform this transition.");
        }

        if (_attempts.Count > 0 && _attempts[^1].IsOpen && target != TaskState.Validating && target != TaskState.Executing)
        {
            AttemptOutcome outcome = target switch
            {
                TaskState.Review => AttemptOutcome.Proposed,
                TaskState.Blocked => AttemptOutcome.Blocked,
                _ => AttemptOutcome.Failed,
            };
            _attempts[^1] = _attempts[^1] with { EndedAt = cause.OccurredAt, Outcome = outcome };
        }

        if (!DataBearingStates.Contains(target))
        {
            CurrentAuthorization = null;
        }

        _history.Add(new TaskTransition(State, target, cause.Actor, reason ?? cause.Reason, cause.OccurredAt));
        State = target;
    }

    private TaskInvariantViolationException Violation(TaskEvent taskEvent, string detail) =>
        new($"Task {Id} ({State}): {taskEvent.GetType().Name} by {taskEvent.Actor} rejected: {detail}");

    private static void RequireSnapshotId(string snapshotId)
    {
        if (!Repositories.SnapshotId.TryParse(snapshotId, out _))
        {
            throw new ArgumentException($"'{snapshotId}' is not a repository snapshot id (snap1:<64 hex>).", nameof(snapshotId));
        }
    }
}
