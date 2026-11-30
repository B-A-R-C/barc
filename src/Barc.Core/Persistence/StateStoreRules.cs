using Barc.Core.Tasks;

namespace Barc.Core.Persistence;

/// <summary>Argument rules shared by every <see cref="IStateStore"/> implementation.</summary>
public static class StateStoreRules
{
    /// <summary>Returns the stored version of a task with <paramref name="eventCount"/> events: 1 + the event count.</summary>
    /// <param name="eventCount">The number of events.</param>
    public static long VersionOf(int eventCount) => eventCount + 1L;

    /// <summary>Returns how many events are already stored at <paramref name="version"/> (0 for "not stored").</summary>
    /// <param name="version">A stored version.</param>
    public static int StoredEventCount(long version) => version == 0 ? 0 : (int)(version - 1);

    /// <summary>Validates a task save request.</summary>
    /// <param name="task">The task to save.</param>
    /// <param name="expectedVersion">0 to create, otherwise the version the caller loaded.</param>
    /// <exception cref="ArgumentOutOfRangeException">The expected version is negative or ahead of the task.</exception>
    public static void CheckSave(EngineeringTask task, long expectedVersion)
    {
        ArgumentNullException.ThrowIfNull(task);
        if (expectedVersion < 0 || expectedVersion > VersionOf(task.EventCount))
        {
            throw new ArgumentOutOfRangeException(nameof(expectedVersion), expectedVersion, $"Must be 0 (create) or a stored version up to {VersionOf(task.EventCount)}.");
        }
    }
}
