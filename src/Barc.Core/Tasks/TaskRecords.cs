using Barc.Core.Budget;
using Barc.Core.Domain;
using Barc.Core.Paths;

namespace Barc.Core.Tasks;

/// <summary>The content of a plan, independent of its revision number.</summary>
public sealed record TaskPlanContent
{
    /// <summary>Initializes and validates plan content.</summary>
    /// <param name="summary">What will be done and why.</param>
    /// <param name="scope">Patterns of the files the plan expects to change (at least one).</param>
    /// <param name="validationStrategy">How the change will be proven (required commands and task-specific checks).</param>
    /// <param name="acceptanceCriteria">Objectively verifiable criteria (at least one).</param>
    /// <param name="estimatedCost">Estimated cost of executing the plan, if known.</param>
    public TaskPlanContent(string summary, IReadOnlyList<PathPattern> scope, string validationStrategy, IReadOnlyList<string> acceptanceCriteria, Money? estimatedCost)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(summary);
        ArgumentException.ThrowIfNullOrWhiteSpace(validationStrategy);
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(acceptanceCriteria);
        if (scope.Count == 0 || scope.Any(p => p is null))
        {
            throw new ArgumentException("A plan must declare at least one scope pattern.", nameof(scope));
        }

        if (acceptanceCriteria.Count == 0 || acceptanceCriteria.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException("A plan must have at least one non-empty acceptance criterion.", nameof(acceptanceCriteria));
        }

        Summary = summary;
        Scope = [.. scope];
        ValidationStrategy = validationStrategy;
        AcceptanceCriteria = [.. acceptanceCriteria];
        EstimatedCost = estimatedCost;
    }

    /// <summary>Gets the summary.</summary>
    public string Summary { get; }

    /// <summary>Gets the expected change scope.</summary>
    public IReadOnlyList<PathPattern> Scope { get; }

    /// <summary>Gets the validation strategy.</summary>
    public string ValidationStrategy { get; }

    /// <summary>Gets the acceptance criteria.</summary>
    public IReadOnlyList<string> AcceptanceCriteria { get; }

    /// <summary>Gets the estimated cost, if known.</summary>
    public Money? EstimatedCost { get; }
}

/// <summary>A numbered plan revision. Revisions start at 1 and increase by one.</summary>
/// <param name="Revision">The revision number.</param>
/// <param name="Content">The plan content.</param>
/// <param name="Author">Who produced the revision.</param>
/// <param name="CreatedAt">When the revision was recorded.</param>
public sealed record TaskPlan(int Revision, TaskPlanContent Content, Actor Author, DateTimeOffset CreatedAt);

/// <summary>
/// Permission to execute one specific plan revision against one specific repository snapshot. It lapses when the
/// plan is revised, the task's risk is raised, or the task leaves the authorized/executing/validating/review states.
/// </summary>
/// <param name="Actor">The human or policy that authorized.</param>
/// <param name="PlanRevision">The plan revision that was authorized.</param>
/// <param name="SnapshotId">The repository snapshot (repository, branch, commit, configuration and policy; <see cref="Repositories.RepositorySnapshot.Id"/>) the authorization applies to.</param>
/// <param name="Risk">The task's risk at the time of authorization.</param>
/// <param name="BudgetReservationId">The budget reservation backing execution, once budgets exist (BARC-043).</param>
/// <param name="PolicyRuleId">The policy rule that authorized, required when <paramref name="Actor"/> is a policy.</param>
/// <param name="Reason">Why execution was authorized.</param>
/// <param name="GrantedAt">When it was granted.</param>
public sealed record AuthorizationRecord(
    Actor Actor,
    int PlanRevision,
    string SnapshotId,
    RiskLevel Risk,
    string? BudgetReservationId,
    string? PolicyRuleId,
    string Reason,
    DateTimeOffset GrantedAt);

/// <summary>How an execution attempt ended.</summary>
public enum AttemptOutcome
{
    /// <summary>A validated change set was proposed for review.</summary>
    Proposed = 0,

    /// <summary>Execution or validation failed.</summary>
    Failed = 1,

    /// <summary>The attempt was stopped by an external condition.</summary>
    Blocked = 2,
}

/// <summary>One execution of an authorized plan.</summary>
/// <param name="Number">Attempt number, starting at 1.</param>
/// <param name="PlanRevision">The plan revision being executed.</param>
/// <param name="SnapshotId">The repository snapshot executed against.</param>
/// <param name="StartedAt">When the attempt started.</param>
/// <param name="EndedAt">When it ended, if it has.</param>
/// <param name="Outcome">How it ended, if it has.</param>
/// <param name="ChangeSetDigest">Digest of the produced change set, if any.</param>
/// <param name="ValidationReference">Reference to the machine-readable validation results, if validated.</param>
public sealed record TaskAttempt(
    int Number,
    int PlanRevision,
    string SnapshotId,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    AttemptOutcome? Outcome,
    string? ChangeSetDigest,
    string? ValidationReference)
{
    /// <summary>Gets a value indicating whether the attempt is still running.</summary>
    public bool IsOpen => EndedAt is null;
}

/// <summary>A recorded change of a task's risk classification.</summary>
/// <param name="From">The previous risk.</param>
/// <param name="To">The new risk.</param>
/// <param name="Actor">Who changed it.</param>
/// <param name="Reason">Why.</param>
/// <param name="OccurredAt">When.</param>
public sealed record RiskChange(RiskLevel From, RiskLevel To, Actor Actor, string Reason, DateTimeOffset OccurredAt);
