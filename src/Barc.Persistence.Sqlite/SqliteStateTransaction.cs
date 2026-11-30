using Barc.Core.Domain;
using Barc.Core.Findings;
using Barc.Core.Persistence;
using Barc.Core.Tasks;
using Barc.Core.Text;
using Microsoft.Data.Sqlite;

namespace Barc.Persistence.Sqlite;

internal sealed class SqliteStateTransaction(SqliteConnection connection, SqliteTransaction transaction)
    : IStateTransaction, ITaskRepository, IFindingRepository, IKeyValueRepository
{
    private const int ConstraintViolation = 19;
    private bool _completed;

    public IFindingRepository Findings => this;

    public ITaskRepository Tasks => this;

    public IKeyValueRepository Values => this;

    public async Task CommitAsync(CancellationToken cancellationToken = default)
    {
        EnsureActive();
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        _completed = true;
    }

    public async ValueTask DisposeAsync()
    {
        if (!_completed)
        {
            await transaction.RollbackAsync().ConfigureAwait(false);
            _completed = true;
        }

        await transaction.DisposeAsync().ConfigureAwait(false);
        await connection.DisposeAsync().ConfigureAwait(false);
    }

    // ---- tasks -------------------------------------------------------------------------------------------------

    async Task<StoredTask?> ITaskRepository.GetAsync(TaskId id, CancellationToken cancellationToken)
    {
        EnsureActive();
        string title, origin, initialRisk;
        long version;
        await using (var command = Command("SELECT title, origin, initial_risk, version FROM tasks WHERE id = $id", ("$id", Key(id))))
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
        {
            if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                return null;
            }

            (title, origin, initialRisk, version) = (reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetInt64(3));
        }

        var events = new List<TaskEvent>();
        await using (var command = Command(
            "SELECT seq, kind, actor_kind, actor_id, reason, occurred_at, payload FROM task_events WHERE task_id = $id ORDER BY seq",
            ("$id", Key(id))))
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false))
        {
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                var seq = reader.GetInt64(0);
                try
                {
                    if (seq != events.Count + 1)
                    {
                        throw new FormatException($"expected event {events.Count + 1}, found {seq}.");
                    }

                    var actor = new Actor(Codecs.ParseEnum<ActorKind>(reader.GetString(2)), reader.GetString(3));
                    events.Add(Codecs.ParseEvent(reader.GetString(1), actor, reader.GetString(4), Codecs.ParseTimestamp(reader.GetString(5)), reader.GetString(6)));
                }
                catch (Exception ex) when (ex is FormatException or ArgumentException or KeyNotFoundException or InvalidOperationException or System.Text.Json.JsonException)
                {
                    throw new CorruptTaskHistoryException($"Task {id}: stored event {seq} cannot be decoded: {ex.Message}", ex) { EventIndex = (int)(seq - 1) };
                }
            }
        }

        if (StateStoreRules.VersionOf(events.Count) != version)
        {
            throw new CorruptTaskHistoryException($"Task {id}: version {version} does not match {events.Count} stored events.");
        }

        TaskSnapshot snapshot;
        try
        {
            snapshot = new TaskSnapshot(id, title, Codecs.ParseOrigin(origin), Codecs.ParseEnum<RiskLevel>(initialRisk), events);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or KeyNotFoundException or System.Text.Json.JsonException)
        {
            throw new CorruptTaskHistoryException($"Task {id}: stored creation data cannot be decoded: {ex.Message}", ex);
        }

        return new StoredTask(EngineeringTask.Rehydrate(snapshot), version);
    }

    async Task ITaskRepository.SaveAsync(EngineeringTask task, long expectedVersion, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(task);
        EnsureActive();
        StateStoreRules.CheckSave(task, expectedVersion);

        if (expectedVersion == 0)
        {
            try
            {
                await using var insert = Command(
                    "INSERT INTO tasks (id, title, origin, initial_risk, state, risk, version) VALUES ($id, $title, $origin, $initialRisk, $state, $risk, $version)",
                    ("$id", Key(task.Id)),
                    ("$title", task.Title),
                    ("$origin", Codecs.Origin(task.Origin)),
                    ("$initialRisk", Codecs.Enum(task.InitialRisk)),
                    ("$state", Codecs.Enum(task.State)),
                    ("$risk", Codecs.Enum(task.Risk)),
                    ("$version", StateStoreRules.VersionOf(task.EventCount)));
                await insert.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode == ConstraintViolation)
            {
                throw new ConcurrencyConflictException($"Task {task.Id} already exists; load it and save with its stored version.", ex);
            }
        }
        else
        {
            await using var update = Command(
                "UPDATE tasks SET state = $state, risk = $risk, version = $version WHERE id = $id AND version = $expected",
                ("$id", Key(task.Id)),
                ("$state", Codecs.Enum(task.State)),
                ("$risk", Codecs.Enum(task.Risk)),
                ("$version", StateStoreRules.VersionOf(task.EventCount)),
                ("$expected", expectedVersion));
            if (await update.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) != 1)
            {
                throw new ConcurrencyConflictException($"Task {task.Id} was changed or does not exist at version {expectedVersion}.");
            }
        }

        for (var i = StateStoreRules.StoredEventCount(expectedVersion); i < task.Events.Count; i++)
        {
            var taskEvent = task.Events[i];
            var (kind, payload) = Codecs.Event(taskEvent);
            await using var insert = Command(
                "INSERT INTO task_events (task_id, seq, kind, actor_kind, actor_id, reason, occurred_at, state_after, payload) VALUES ($id, $seq, $kind, $actorKind, $actorId, $reason, $at, $stateAfter, $payload)",
                ("$id", Key(task.Id)),
                ("$seq", i + 1),
                ("$kind", kind),
                ("$actorKind", KebabCase.Format(taskEvent.Actor.Kind)),
                ("$actorId", taskEvent.Actor.Id),
                ("$reason", taskEvent.Reason),
                ("$at", Codecs.Timestamp(taskEvent.OccurredAt)),
                ("$stateAfter", Codecs.Enum(task.StateAfter(i))),
                ("$payload", payload));
            await insert.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    // ---- findings ----------------------------------------------------------------------------------------------

    async Task IFindingRepository.AddAsync(Finding finding, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(finding);
        EnsureActive();
        try
        {
            await using var insert = Command(
                "INSERT INTO findings (id, fingerprint, category, producer, observed_at_commit, payload) VALUES ($id, $fingerprint, $category, $producer, $commit, $payload)",
                ("$id", finding.Id.Value.ToString("D")),
                ("$fingerprint", finding.Fingerprint.Value),
                ("$category", finding.Category.Value),
                ("$producer", finding.Producer),
                ("$commit", finding.ObservedAtCommit),
                ("$payload", Codecs.Finding(finding)));
            await insert.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == ConstraintViolation)
        {
            throw new ConcurrencyConflictException($"Finding {finding.Id} already exists.", ex);
        }
    }

    async Task<Finding?> IFindingRepository.GetAsync(FindingId id, CancellationToken cancellationToken)
    {
        EnsureActive();
        await using var command = Command("SELECT payload FROM findings WHERE id = $id", ("$id", id.Value.ToString("D")));
        return await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) is string payload ? Codecs.ParseFinding(payload) : null;
    }

    async Task<IReadOnlyList<Finding>> IFindingRepository.FindByFingerprintAsync(FindingFingerprint fingerprint, CancellationToken cancellationToken)
    {
        EnsureActive();
        var result = new List<Finding>();
        await using var command = Command("SELECT payload FROM findings WHERE fingerprint = $fingerprint ORDER BY seq", ("$fingerprint", fingerprint.Value));
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            result.Add(Codecs.ParseFinding(reader.GetString(0)));
        }

        return result;
    }

    // ---- key/values --------------------------------------------------------------------------------------------

    async Task<string?> IKeyValueRepository.GetAsync(string ns, string key, CancellationToken cancellationToken)
    {
        KeyValueRules.CheckName(ns, nameof(ns));
        KeyValueRules.CheckName(key, nameof(key));
        EnsureActive();
        await using var command = Command("SELECT value FROM key_values WHERE namespace = $ns AND key = $key", ("$ns", ns), ("$key", key));
        return await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) as string;
    }

    async Task IKeyValueRepository.SetAsync(string ns, string key, string value, CancellationToken cancellationToken)
    {
        KeyValueRules.CheckName(ns, nameof(ns));
        KeyValueRules.CheckName(key, nameof(key));
        ArgumentNullException.ThrowIfNull(value);
        EnsureActive();
        await using var command = Command(
            "INSERT INTO key_values (namespace, key, value) VALUES ($ns, $key, $value) ON CONFLICT (namespace, key) DO UPDATE SET value = excluded.value",
            ("$ns", ns),
            ("$key", key),
            ("$value", value));
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    async Task<bool> IKeyValueRepository.DeleteAsync(string ns, string key, CancellationToken cancellationToken)
    {
        KeyValueRules.CheckName(ns, nameof(ns));
        KeyValueRules.CheckName(key, nameof(key));
        EnsureActive();
        await using var command = Command("DELETE FROM key_values WHERE namespace = $ns AND key = $key", ("$ns", ns), ("$key", key));
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) == 1;
    }

    // ---- helpers -----------------------------------------------------------------------------------------------

    private static string Key(TaskId id) => id.Value.ToString("D");

    private SqliteCommand Command(string sql, params (string Name, object Value)[] parameters)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        return command;
    }

    private void EnsureActive() => ObjectDisposedException.ThrowIf(_completed, this);
}
