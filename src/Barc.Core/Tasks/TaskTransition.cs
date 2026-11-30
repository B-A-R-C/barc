using Barc.Core.Domain;

namespace Barc.Core.Tasks;

/// <summary>An immutable, auditable record of a single task state change.</summary>
/// <param name="From">The state before the transition.</param>
/// <param name="To">The state after the transition.</param>
/// <param name="Actor">Who performed the transition.</param>
/// <param name="Reason">Why the transition happened. Required so that every decision is explainable.</param>
/// <param name="OccurredAt">When the transition happened.</param>
public sealed record TaskTransition(TaskState From, TaskState To, Actor Actor, string Reason, DateTimeOffset OccurredAt);
