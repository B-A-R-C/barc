using Barc.Core.Domain;

namespace Barc.Core.Tasks;

/// <summary>
/// An immutable change to an <see cref="EngineeringTask"/>. A task's complete state is the replay of its events, so
/// persisting the ordered events is sufficient and replay re-validates every invariant (<see cref="EngineeringTask.Rehydrate"/>).
/// </summary>
/// <param name="Actor">Who caused the change.</param>
/// <param name="Reason">Why. Required.</param>
/// <param name="OccurredAt">When.</param>
public abstract record TaskEvent(Actor Actor, string Reason, DateTimeOffset OccurredAt);

/// <summary>A lifecycle transition that carries no additional data (e.g. deferring, blocking, rejecting, retrying).</summary>
/// <param name="Target">The requested state.</param>
/// <param name="Actor">Who requested it.</param>
/// <param name="Reason">Why.</param>
/// <param name="OccurredAt">When.</param>
public sealed record TaskTransitionRequested(TaskState Target, Actor Actor, string Reason, DateTimeOffset OccurredAt)
    : TaskEvent(Actor, Reason, OccurredAt);

/// <summary>A new plan revision; moves the task to <see cref="TaskState.Planned"/> and invalidates any authorization.</summary>
/// <param name="Content">The plan content.</param>
/// <param name="Actor">Who produced the plan.</param>
/// <param name="Reason">Why (e.g. "initial plan", "changes requested").</param>
/// <param name="OccurredAt">When.</param>
public sealed record TaskPlanned(TaskPlanContent Content, Actor Actor, string Reason, DateTimeOffset OccurredAt)
    : TaskEvent(Actor, Reason, OccurredAt);

/// <summary>Authorization of the current plan revision for one snapshot.</summary>
/// <param name="PlanRevision">The plan revision being authorized; must be the current one.</param>
/// <param name="SnapshotId">The repository snapshot.</param>
/// <param name="BudgetReservationId">The backing budget reservation, if any.</param>
/// <param name="PolicyRuleId">The policy rule, required for policy actors and forbidden otherwise.</param>
/// <param name="Actor">The human or policy.</param>
/// <param name="Reason">Why.</param>
/// <param name="OccurredAt">When.</param>
public sealed record TaskAuthorized(int PlanRevision, string SnapshotId, string? BudgetReservationId, string? PolicyRuleId, Actor Actor, string Reason, DateTimeOffset OccurredAt)
    : TaskEvent(Actor, Reason, OccurredAt);

/// <summary>Start of an execution attempt against the authorized snapshot.</summary>
/// <param name="SnapshotId">The snapshot; must equal the authorization's.</param>
/// <param name="Actor">Who started it.</param>
/// <param name="Reason">Why.</param>
/// <param name="OccurredAt">When.</param>
public sealed record TaskAttemptStarted(string SnapshotId, Actor Actor, string Reason, DateTimeOffset OccurredAt)
    : TaskEvent(Actor, Reason, OccurredAt);

/// <summary>The current attempt produced a change set; validation begins.</summary>
/// <param name="ChangeSetDigest">Digest of the change set.</param>
/// <param name="Actor">Who recorded it.</param>
/// <param name="Reason">Why.</param>
/// <param name="OccurredAt">When.</param>
public sealed record TaskExecutionCompleted(string ChangeSetDigest, Actor Actor, string Reason, DateTimeOffset OccurredAt)
    : TaskEvent(Actor, Reason, OccurredAt);

/// <summary>Validation finished: passed → <see cref="TaskState.Review"/>, failed → <see cref="TaskState.Failed"/>.</summary>
/// <param name="Passed">Whether every required validation step passed.</param>
/// <param name="ValidationReference">Reference to the machine-readable results.</param>
/// <param name="Actor">Who recorded it.</param>
/// <param name="Reason">Why.</param>
/// <param name="OccurredAt">When.</param>
public sealed record TaskValidationRecorded(bool Passed, string ValidationReference, Actor Actor, string Reason, DateTimeOffset OccurredAt)
    : TaskEvent(Actor, Reason, OccurredAt);

/// <summary>A risk reclassification. Lowering requires a human; raising while authorized invalidates the authorization.</summary>
/// <param name="NewRisk">The new risk.</param>
/// <param name="Actor">Who changed it.</param>
/// <param name="Reason">Why.</param>
/// <param name="OccurredAt">When.</param>
public sealed record TaskRiskChanged(RiskLevel NewRisk, Actor Actor, string Reason, DateTimeOffset OccurredAt)
    : TaskEvent(Actor, Reason, OccurredAt);
