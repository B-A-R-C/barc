using Barc.Core.Paths;

namespace Barc.Core.Repositories;

/// <summary>How a snapshot relates to the current repository state.</summary>
public enum Staleness
{
    /// <summary>Same commit, configuration and policy.</summary>
    Fresh = 0,

    /// <summary>The branch moved, but no changed path is in the task's scope, and configuration and policy are unchanged.</summary>
    StaleButCompatible = 1,

    /// <summary>The snapshot no longer describes the repository for this task; plans and authorizations bound to it must not be used.</summary>
    Stale = 2,
}

/// <summary>The evaluation result.</summary>
/// <param name="Staleness">The classification.</param>
/// <param name="Reason">Why, for audit and reports.</param>
public sealed record StalenessResult(Staleness Staleness, string Reason)
{
    /// <summary>Gets a value indicating whether work bound to the snapshot may still execute. Execution must refuse otherwise.</summary>
    public bool PermitsExecution => Staleness != Staleness.Stale;
}

/// <summary>
/// Decides whether a snapshot that findings, plans or authorizations are bound to still describes the repository.
/// Pure: the changed paths between the two commits are computed by the workspace (BARC-031, BARC-072) and passed in.
/// Fail closed: when the changes are unknown, the result is <see cref="Staleness.Stale"/>.
/// </summary>
public static class StalenessEvaluator
{
    /// <summary>Evaluates <paramref name="bound"/> against <paramref name="current"/>.</summary>
    /// <param name="bound">The snapshot the work is bound to.</param>
    /// <param name="current">The current state (head of the same branch).</param>
    /// <param name="changedPaths">Paths changed between the two commits, or <see langword="null"/> if unknown.</param>
    /// <param name="scope">The task's scope (BARC-011 patterns), e.g. the plan's scope.</param>
    public static StalenessResult Evaluate(RepositorySnapshot bound, RepositorySnapshot current, IReadOnlyCollection<RepositoryPath>? changedPaths, PathPatternSet scope)
    {
        ArgumentNullException.ThrowIfNull(bound);
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(scope);

        if (!bound.Repository.Equals(current.Repository) || bound.Branch != current.Branch)
        {
            return new(Staleness.Stale, $"The snapshot is of {bound.Repository}@{bound.Branch}, not {current.Repository}@{current.Branch}.");
        }

        if (bound.ConfigurationHash != current.ConfigurationHash)
        {
            return new(Staleness.Stale, "The repository configuration (.barc/config.yaml or .barc/tasks) changed.");
        }

        if (bound.PolicyHash != current.PolicyHash)
        {
            return new(Staleness.Stale, "The central policy changed.");
        }

        if (bound.Commit == current.Commit)
        {
            return new(Staleness.Fresh, "Same commit, configuration and policy.");
        }

        if (changedPaths is null)
        {
            return new(Staleness.Stale, $"The branch moved from {bound.Commit} to {current.Commit} and the changed paths are unknown.");
        }

        if (changedPaths.FirstOrDefault(scope.IsMatch) is { } conflict)
        {
            return new(Staleness.Stale, $"'{conflict}' changed between {bound.Commit} and {current.Commit} and is in the task's scope.");
        }

        return new(Staleness.StaleButCompatible, $"The branch moved to {current.Commit}; {changedPaths.Count} changed path(s), none in the task's scope.");
    }
}
