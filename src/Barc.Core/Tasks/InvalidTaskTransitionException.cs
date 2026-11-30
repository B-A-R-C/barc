using Barc.Core.Domain;

namespace Barc.Core.Tasks;

/// <summary>Thrown when a task state change violates <see cref="TaskLifecycle"/>.</summary>
public sealed class InvalidTaskTransitionException : InvalidOperationException
{
    /// <summary>Initializes a new instance of the <see cref="InvalidTaskTransitionException"/> class.</summary>
    public InvalidTaskTransitionException()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="InvalidTaskTransitionException"/> class.</summary>
    /// <param name="message">The error message.</param>
    public InvalidTaskTransitionException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="InvalidTaskTransitionException"/> class.</summary>
    /// <param name="message">The error message.</param>
    /// <param name="innerException">The inner exception.</param>
    public InvalidTaskTransitionException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    internal InvalidTaskTransitionException(TaskId taskId, TaskState from, TaskState to, Actor actor, string detail)
        : base($"Task {taskId} cannot transition from {from} to {to} by {actor}: {detail}")
    {
        TaskId = taskId;
        From = from;
        To = to;
    }

    /// <summary>Gets the task whose transition was rejected, if known.</summary>
    public TaskId? TaskId { get; }

    /// <summary>Gets the state the task was in, if known.</summary>
    public TaskState? From { get; }

    /// <summary>Gets the requested target state, if known.</summary>
    public TaskState? To { get; }
}
