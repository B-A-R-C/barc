namespace Barc.Core.Tasks;

/// <summary>Opaque, globally unique identifier of an engineering task.</summary>
/// <param name="Value">The underlying identifier.</param>
public readonly record struct TaskId(Guid Value)
{
    /// <summary>Creates a new, time-ordered identifier.</summary>
    /// <param name="timeProvider">The clock used for the time component.</param>
    public static TaskId New(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        return new TaskId(Guid.CreateVersion7(timeProvider.GetUtcNow()));
    }

    /// <inheritdoc />
    public override string ToString() => $"task-{Value:N}";
}
