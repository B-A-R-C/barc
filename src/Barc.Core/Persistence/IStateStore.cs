using Barc.Core.Findings;
using Barc.Core.Tasks;

namespace Barc.Core.Persistence;

/// <summary>
/// Durable storage for BARC state (port). Every read and write happens inside an <see cref="IStateTransaction"/>;
/// nothing is visible to other transactions until <see cref="IStateTransaction.CommitAsync"/> succeeds, and disposing
/// an uncommitted transaction discards all of its changes.
/// </summary>
/// <remarks>
/// Implementations: <c>Barc.Persistence.Sqlite</c> (production) and an in-memory store used in tests. Both must pass
/// the shared state store contract tests. Design: docs/architecture/persistence-and-recovery.md, ADR-0014.
/// </remarks>
public interface IStateStore
{
    /// <summary>Starts a transaction.</summary>
    /// <param name="cancellationToken">A cancellation token.</param>
    Task<IStateTransaction> BeginAsync(CancellationToken cancellationToken = default);
}

/// <summary>A unit of work. Dispose without commit rolls back.</summary>
public interface IStateTransaction : IAsyncDisposable
{
    /// <summary>Gets the finding repository.</summary>
    IFindingRepository Findings { get; }

    /// <summary>Gets the task repository.</summary>
    ITaskRepository Tasks { get; }

    /// <summary>Gets the key/value repository for suppressions, run metadata and similar small records.</summary>
    IKeyValueRepository Values { get; }

    /// <summary>Makes every change of this transaction durable and visible. A transaction can be committed once.</summary>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <exception cref="ConcurrencyConflictException">Another transaction committed a conflicting change first.</exception>
    Task CommitAsync(CancellationToken cancellationToken = default);
}

/// <summary>A task as loaded from the store, with the version to pass back when saving.</summary>
/// <param name="Task">The rehydrated aggregate.</param>
/// <param name="Version">The stored version: 1 + the number of persisted events. 0 is reserved for "not stored yet".</param>
public sealed record StoredTask(EngineeringTask Task, long Version);

/// <summary>Stores engineering tasks as their ordered events.</summary>
public interface ITaskRepository
{
    /// <summary>Loads a task by replaying its stored events.</summary>
    /// <param name="id">The task id.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The task, or <see langword="null"/> if it does not exist.</returns>
    /// <exception cref="CorruptTaskHistoryException">The stored events do not form a valid history.</exception>
    Task<StoredTask?> GetAsync(TaskId id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves a task. Use <c>0</c> to create a task that is not stored yet, otherwise the loaded
    /// <see cref="StoredTask.Version"/>; the events after those already stored are appended and the stored version
    /// becomes <c>1 + EventCount</c>.
    /// </summary>
    /// <param name="task">The task.</param>
    /// <param name="expectedVersion">The version the caller loaded (optimistic concurrency).</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <exception cref="ConcurrencyConflictException">The stored version differs from <paramref name="expectedVersion"/>.</exception>
    Task SaveAsync(EngineeringTask task, long expectedVersion, CancellationToken cancellationToken = default);
}

/// <summary>Stores finding observations.</summary>
public interface IFindingRepository
{
    /// <summary>Adds a finding observation.</summary>
    /// <param name="finding">The finding.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <exception cref="ConcurrencyConflictException">A finding with the same id already exists.</exception>
    Task AddAsync(Finding finding, CancellationToken cancellationToken = default);

    /// <summary>Loads a finding by id.</summary>
    /// <param name="id">The id.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    Task<Finding?> GetAsync(FindingId id, CancellationToken cancellationToken = default);

    /// <summary>Returns every observation with <paramref name="fingerprint"/>, in insertion order.</summary>
    /// <param name="fingerprint">The fingerprint.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    Task<IReadOnlyList<Finding>> FindByFingerprintAsync(FindingFingerprint fingerprint, CancellationToken cancellationToken = default);
}

/// <summary>Namespaced string values (suppressions, run metadata). Namespaces and keys are 1-256 characters.</summary>
public interface IKeyValueRepository
{
    /// <summary>Reads a value.</summary>
    /// <param name="ns">The namespace, e.g. <c>suppressions</c>.</param>
    /// <param name="key">The key.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    Task<string?> GetAsync(string ns, string key, CancellationToken cancellationToken = default);

    /// <summary>Creates or replaces a value.</summary>
    /// <param name="ns">The namespace.</param>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    Task SetAsync(string ns, string key, string value, CancellationToken cancellationToken = default);

    /// <summary>Deletes a value.</summary>
    /// <param name="ns">The namespace.</param>
    /// <param name="key">The key.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns><see langword="true"/> if a value was deleted.</returns>
    Task<bool> DeleteAsync(string ns, string key, CancellationToken cancellationToken = default);
}

/// <summary>Thrown when a write conflicts with a change committed by another transaction.</summary>
public sealed class ConcurrencyConflictException : InvalidOperationException
{
    /// <summary>Initializes a new instance of the <see cref="ConcurrencyConflictException"/> class.</summary>
    public ConcurrencyConflictException()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="ConcurrencyConflictException"/> class.</summary>
    /// <param name="message">The error message.</param>
    public ConcurrencyConflictException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="ConcurrencyConflictException"/> class.</summary>
    /// <param name="message">The error message.</param>
    /// <param name="innerException">The inner exception.</param>
    public ConcurrencyConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>Thrown when the state store cannot be opened safely (unknown schema, tampered migrations, bad location).</summary>
public sealed class StateStoreUnavailableException : InvalidOperationException
{
    /// <summary>Initializes a new instance of the <see cref="StateStoreUnavailableException"/> class.</summary>
    public StateStoreUnavailableException()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="StateStoreUnavailableException"/> class.</summary>
    /// <param name="message">The error message.</param>
    public StateStoreUnavailableException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="StateStoreUnavailableException"/> class.</summary>
    /// <param name="message">The error message.</param>
    /// <param name="innerException">The inner exception.</param>
    public StateStoreUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>Shared argument rules for key/value repositories.</summary>
public static class KeyValueRules
{
    /// <summary>Maximum namespace and key length.</summary>
    public const int MaxNameLength = 256;

    /// <summary>Validates a namespace or key.</summary>
    /// <param name="value">The value.</param>
    /// <param name="name">The parameter name.</param>
    /// <exception cref="ArgumentException">The value is empty, too long or contains control characters.</exception>
    public static void CheckName(string value, string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(value, name);
        if (value.Length > MaxNameLength || value.Any(char.IsControl))
        {
            throw new ArgumentException($"Must be 1-{MaxNameLength} characters without control characters.", name);
        }
    }
}
