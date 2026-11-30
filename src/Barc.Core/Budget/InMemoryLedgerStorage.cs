namespace Barc.Core.Budget;

/// <summary>
/// Non-durable <see cref="ILedgerStorage"/> for tests and dry runs. Sessions are serialized by a semaphore and their
/// appends become visible only on commit, matching the SQLite storage's transactional behavior.
/// </summary>
public sealed class InMemoryLedgerStorage : ILedgerStorage, IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly List<LedgerEntry> _entries = [];
    private readonly Dictionary<string, LedgerOperation> _operations = new(StringComparer.Ordinal);

    /// <summary>Gets a copy of all committed entries, for tests and diagnostics.</summary>
    public IReadOnlyList<LedgerEntry> Entries => [.. _entries];

    /// <inheritdoc />
    public void Dispose() => _gate.Dispose();

    /// <inheritdoc />
    public async Task<ILedgerSession> BeginAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        return new Session(this);
    }

    private sealed class Session(InMemoryLedgerStorage storage) : ILedgerSession
    {
        private readonly List<LedgerEntry> _pending = [];
        private readonly List<LedgerOperation> _pendingOperations = [];
        private bool _released;

        private IEnumerable<LedgerEntry> All => storage._entries.Concat(_pending);

        public Task<bool> IsInitializedAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(All.Any(e => e.Kind == LedgerEntryKind.Initialized));

        public Task<IReadOnlyList<LedgerEntry>> GetScopeEntriesAsync(IReadOnlyCollection<BudgetScope> scopes, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<LedgerEntry>>([.. All.Where(e => e.Scopes.Any(scopes.Contains))]);

        public Task<IReadOnlyList<LedgerEntry>> GetReservationEntriesAsync(ReservationId reservationId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<LedgerEntry>>([.. All.Where(e => e.ReservationId == reservationId)]);

        public Task AppendAsync(LedgerEntry entry, CancellationToken cancellationToken = default)
        {
            _pending.Add(entry with { Sequence = storage._entries.Count + _pending.Count + 1 });
            return Task.CompletedTask;
        }

        public Task<LedgerOperation?> GetOperationAsync(string key, CancellationToken cancellationToken = default) =>
            Task.FromResult(storage._operations.GetValueOrDefault(key) ?? _pendingOperations.Find(o => o.Key == key));

        public Task PutOperationAsync(LedgerOperation operation, CancellationToken cancellationToken = default)
        {
            _pendingOperations.Add(operation);
            return Task.CompletedTask;
        }

        public Task CommitAsync(CancellationToken cancellationToken = default)
        {
            storage._entries.AddRange(_pending);
            foreach (var operation in _pendingOperations)
            {
                storage._operations[operation.Key] = operation;
            }

            _pending.Clear();
            _pendingOperations.Clear();
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            if (!_released)
            {
                _released = true;
                storage._gate.Release();
            }

            return ValueTask.CompletedTask;
        }
    }
}
