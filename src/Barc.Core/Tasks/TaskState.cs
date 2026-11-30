namespace Barc.Core.Tasks;

/// <summary>
/// States of the engineering task lifecycle. See docs/architecture/task-lifecycle.md for the
/// transition diagram and the meaning of each state.
/// </summary>
public enum TaskState
{
    /// <summary>Created from one or more findings or an explicit task definition; not yet assessed.</summary>
    Discovered = 0,

    /// <summary>Benefit, cost, risk and confidence have been assessed.</summary>
    Evaluated = 1,

    /// <summary>A concrete, bounded implementation and validation plan exists.</summary>
    Planned = 2,

    /// <summary>A human or an explicit policy rule has authorized execution of the plan.</summary>
    Authorized = 3,

    /// <summary>An execution attempt is producing a change set in an isolated workspace.</summary>
    Executing = 4,

    /// <summary>The change set is being validated by deterministic checks.</summary>
    Validating = 5,

    /// <summary>A validated proposal awaits review (e.g. an open draft pull request).</summary>
    Review = 6,

    /// <summary>Terminal: the proposal was accepted (e.g. merged by a human).</summary>
    Completed = 7,

    /// <summary>Terminal: the task or proposal was rejected. Its fingerprint is remembered.</summary>
    Rejected = 8,

    /// <summary>Postponed; re-enters evaluation when re-examined against current repository state.</summary>
    Deferred = 9,

    /// <summary>Cannot proceed until an external condition is resolved (dependency, budget, conflict).</summary>
    Blocked = 10,

    /// <summary>An attempt failed (execution or validation). May be re-planned within retry policy.</summary>
    Failed = 11,

    /// <summary>Terminal: replaced by another task or made obsolete by repository changes.</summary>
    Superseded = 12,
}
