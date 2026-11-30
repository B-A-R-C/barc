namespace Barc.Core.Tasks;

/// <summary>Thrown when an operation would violate a task invariant other than the transition table itself.</summary>
public sealed class TaskInvariantViolationException : InvalidOperationException
{
    /// <summary>Initializes a new instance of the <see cref="TaskInvariantViolationException"/> class.</summary>
    public TaskInvariantViolationException()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="TaskInvariantViolationException"/> class.</summary>
    /// <param name="message">The error message.</param>
    public TaskInvariantViolationException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="TaskInvariantViolationException"/> class.</summary>
    /// <param name="message">The error message.</param>
    /// <param name="innerException">The inner exception.</param>
    public TaskInvariantViolationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>Thrown when persisted task events cannot be replayed into a valid task.</summary>
public sealed class CorruptTaskHistoryException : InvalidOperationException
{
    /// <summary>Initializes a new instance of the <see cref="CorruptTaskHistoryException"/> class.</summary>
    public CorruptTaskHistoryException()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="CorruptTaskHistoryException"/> class.</summary>
    /// <param name="message">The error message.</param>
    public CorruptTaskHistoryException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="CorruptTaskHistoryException"/> class.</summary>
    /// <param name="message">The error message.</param>
    /// <param name="innerException">The replay failure.</param>
    public CorruptTaskHistoryException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Gets the zero-based index of the event that could not be replayed, if known.</summary>
    public int? EventIndex { get; init; }
}
