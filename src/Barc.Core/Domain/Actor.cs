namespace Barc.Core.Domain;

/// <summary>The kind of party that performs an auditable action.</summary>
public enum ActorKind
{
    /// <summary>An authenticated human (maintainer, reviewer, operator).</summary>
    Human = 0,

    /// <summary>A deterministic BARC component acting on its own logic (scheduler, reconciler).</summary>
    System = 1,

    /// <summary>An AI agent session. Agents propose; they never authorize or approve.</summary>
    Agent = 2,

    /// <summary>The policy engine acting on an explicit, versioned policy rule.</summary>
    Policy = 3,

    /// <summary>An external platform or integration, e.g. a source control host reporting a merge.</summary>
    External = 4,
}

/// <summary>An identified party that performs an auditable action.</summary>
/// <param name="Kind">The kind of actor.</param>
/// <param name="Id">A stable identifier, e.g. a user login, component name, policy rule id or agent session id.</param>
public sealed record Actor(ActorKind Kind, string Id)
{
    /// <summary>Gets the stable actor identifier.</summary>
    public string Id { get; } = !string.IsNullOrWhiteSpace(Id)
        ? Id
        : throw new ArgumentException("Actor id must not be empty.", nameof(Id));

    /// <inheritdoc />
    public override string ToString() => $"{Kind}:{Id}";
}
