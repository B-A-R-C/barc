using Barc.Core.Findings;
using Barc.Core.Tasks;

namespace Barc.Core.Persistence;

/// <summary>
/// A non-durable <see cref="IStateStore"/> for tests and dry runs. It follows the same contract as the SQLite store:
/// changes are buffered per transaction, become visible only on commit, are discarded on dispose, and task saves use
/// optimistic concurrency checked both when saving and when committing. Tasks are stored as event snapshots and
/// rehydrated on load, exactly like durable stores.
/// </summary>
public sealed class InMemoryStateStore : IStateStore
{
    private readonly Lock _gate = new();
    private readonly Dictionary<TaskId, TaskSnapshot> _tasks = [];
    private readonly List<Finding> _findings = [];
    private readonly Dictionary<(string Ns, string Key), string> _values = [];

    /// <inheritdoc />
    public Task<IStateTransaction> BeginAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IStateTransaction>(new Transaction(this));

    private sealed class Transaction(InMemoryStateStore store) : IStateTransaction, ITaskRepository, IFindingRepository, IKeyValueRepository
    {
        private readonly Dictionary<TaskId, (TaskSnapshot Snapshot, long ExpectedVersion)> _taskWrites = [];
        private readonly List<Finding> _findingWrites = [];
        private readonly Dictionary<(string Ns, string Key), string?> _valueWrites = [];
        private bool _completed;

        public IFindingRepository Findings => this;

        public ITaskRepository Tasks => this;

        public IKeyValueRepository Values => this;

        public Task CommitAsync(CancellationToken cancellationToken = default)
        {
            EnsureActive();
            lock (store._gate)
            {
                foreach (var (id, write) in _taskWrites)
                {
                    if (CommittedVersion(id) != write.ExpectedVersion)
                    {
                        throw new ConcurrencyConflictException($"Task {id} was changed by another transaction.");
                    }
                }

                foreach (var finding in _findingWrites)
                {
                    if (store._findings.Exists(f => f.Id == finding.Id))
                    {
                        throw new ConcurrencyConflictException($"Finding {finding.Id} already exists.");
                    }
                }

                foreach (var (id, write) in _taskWrites)
                {
                    store._tasks[id] = write.Snapshot;
                }

                store._findings.AddRange(_findingWrites);
                foreach (var (key, value) in _valueWrites)
                {
                    if (value is null)
                    {
                        store._values.Remove(key);
                    }
                    else
                    {
                        store._values[key] = value;
                    }
                }
            }

            _completed = true;
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            _completed = true;
            return ValueTask.CompletedTask;
        }

        Task<StoredTask?> ITaskRepository.GetAsync(TaskId id, CancellationToken cancellationToken)
        {
            EnsureActive();
            TaskSnapshot? snapshot;
            if (_taskWrites.TryGetValue(id, out var pending))
            {
                snapshot = pending.Snapshot;
            }
            else
            {
                lock (store._gate)
                {
                    snapshot = store._tasks.GetValueOrDefault(id);
                }
            }

            return Task.FromResult(snapshot is null ? null : new StoredTask(EngineeringTask.Rehydrate(snapshot), StateStoreRules.VersionOf(snapshot.Events.Count)));
        }

        Task ITaskRepository.SaveAsync(EngineeringTask task, long expectedVersion, CancellationToken cancellationToken)
        {
            EnsureActive();
            StateStoreRules.CheckSave(task, expectedVersion);
            long current;
            if (_taskWrites.TryGetValue(task.Id, out var pending))
            {
                current = StateStoreRules.VersionOf(pending.Snapshot.Events.Count);
            }
            else
            {
                lock (store._gate)
                {
                    current = CommittedVersion(task.Id);
                }
            }

            if (current != expectedVersion)
            {
                throw new ConcurrencyConflictException($"Task {task.Id} is at version {current}, not {expectedVersion}.");
            }

            var originalExpected = _taskWrites.TryGetValue(task.Id, out var earlier) ? earlier.ExpectedVersion : expectedVersion;
            _taskWrites[task.Id] = (task.ToSnapshot(), originalExpected);
            return Task.CompletedTask;
        }

        Task IFindingRepository.AddAsync(Finding finding, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(finding);
            EnsureActive();
            bool exists;
            lock (store._gate)
            {
                exists = store._findings.Exists(f => f.Id == finding.Id);
            }

            if (exists || _findingWrites.Exists(f => f.Id == finding.Id))
            {
                throw new ConcurrencyConflictException($"Finding {finding.Id} already exists.");
            }

            _findingWrites.Add(finding);
            return Task.CompletedTask;
        }

        Task<Finding?> IFindingRepository.GetAsync(FindingId id, CancellationToken cancellationToken)
        {
            EnsureActive();
            lock (store._gate)
            {
                return Task.FromResult(store._findings.Concat(_findingWrites).FirstOrDefault(f => f.Id == id));
            }
        }

        Task<IReadOnlyList<Finding>> IFindingRepository.FindByFingerprintAsync(FindingFingerprint fingerprint, CancellationToken cancellationToken)
        {
            EnsureActive();
            lock (store._gate)
            {
                return Task.FromResult<IReadOnlyList<Finding>>([.. store._findings.Concat(_findingWrites).Where(f => f.Fingerprint == fingerprint)]);
            }
        }

        Task<string?> IKeyValueRepository.GetAsync(string ns, string key, CancellationToken cancellationToken)
        {
            KeyValueRules.CheckName(ns, nameof(ns));
            KeyValueRules.CheckName(key, nameof(key));
            EnsureActive();
            if (_valueWrites.TryGetValue((ns, key), out var pending))
            {
                return Task.FromResult(pending);
            }

            lock (store._gate)
            {
                return Task.FromResult(store._values.GetValueOrDefault((ns, key)));
            }
        }

        Task IKeyValueRepository.SetAsync(string ns, string key, string value, CancellationToken cancellationToken)
        {
            KeyValueRules.CheckName(ns, nameof(ns));
            KeyValueRules.CheckName(key, nameof(key));
            ArgumentNullException.ThrowIfNull(value);
            EnsureActive();
            _valueWrites[(ns, key)] = value;
            return Task.CompletedTask;
        }

        async Task<bool> IKeyValueRepository.DeleteAsync(string ns, string key, CancellationToken cancellationToken)
        {
            var existed = await ((IKeyValueRepository)this).GetAsync(ns, key, cancellationToken).ConfigureAwait(false) is not null;
            _valueWrites[(ns, key)] = null;
            return existed;
        }

        /// <summary>The committed version: 0 when not stored, otherwise 1 + event count. Caller holds the lock.</summary>
        private long CommittedVersion(TaskId id) =>
            store._tasks.TryGetValue(id, out var snapshot) ? StateStoreRules.VersionOf(snapshot.Events.Count) : 0;

        private void EnsureActive() => ObjectDisposedException.ThrowIf(_completed, this);
    }
}
