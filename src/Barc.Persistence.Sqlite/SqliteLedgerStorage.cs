using System.Globalization;
using Barc.Core.Budget;
using Barc.Core.Domain;
using Microsoft.Data.Sqlite;

namespace Barc.Persistence.Sqlite;

/// <summary>
/// SQLite storage for <see cref="BudgetLedger"/>, in the same database as the state store. Each session is one
/// <c>BEGIN IMMEDIATE</c> transaction, so ledger operations are serialized across threads and processes and a
/// balance check and the append it justifies are atomic. Ledger tables are append-only (enforced by triggers).
/// </summary>
/// <param name="store">The opened state store whose database holds the ledger.</param>
public sealed class SqliteLedgerStorage(SqliteStateStore store) : ILedgerStorage
{
    /// <inheritdoc />
    public async Task<ILedgerSession> BeginAsync(CancellationToken cancellationToken = default)
    {
        var (connection, transaction) = await store.BeginImmediateAsync(cancellationToken).ConfigureAwait(false);
        return new Session(connection, transaction);
    }

    private sealed class Session(SqliteConnection connection, SqliteTransaction transaction) : ILedgerSession
    {
        private const string SelectEntries = """
            SELECT e.seq, e.kind, e.reservation_id, e.amount, e.currency, e.cost_kind, e.expires_at, e.overrun, e.run_id, e.task_id,
                   e.at, e.idempotency_key, e.actor_kind, e.actor_id, e.reason,
                   (SELECT json_group_array(scope) FROM (SELECT scope FROM ledger_entry_scopes s WHERE s.seq = e.seq ORDER BY position))
            FROM ledger_entries e
            """;

        private bool _completed;

        public async Task<bool> IsInitializedAsync(CancellationToken cancellationToken = default)
        {
            await using var command = Command("SELECT EXISTS (SELECT 1 FROM ledger_entries WHERE kind = 'initialized')");
            return Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false), CultureInfo.InvariantCulture) == 1;
        }

        public async Task<IReadOnlyList<LedgerEntry>> GetScopeEntriesAsync(IReadOnlyCollection<BudgetScope> scopes, CancellationToken cancellationToken = default)
        {
            if (scopes.Count == 0)
            {
                return [];
            }

            var names = scopes.Select((_, i) => $"$s{i}").ToList();
            await using var command = Command(
                $"{SelectEntries} WHERE e.seq IN (SELECT seq FROM ledger_entry_scopes WHERE scope IN ({string.Join(", ", names)})) ORDER BY e.seq",
                [.. scopes.Select((s, i) => (names[i], (object)s.Key))]);
            return await ReadAsync(command, cancellationToken).ConfigureAwait(false);
        }

        public async Task<IReadOnlyList<LedgerEntry>> GetReservationEntriesAsync(ReservationId reservationId, CancellationToken cancellationToken = default)
        {
            await using var command = Command($"{SelectEntries} WHERE e.reservation_id = $id ORDER BY e.seq", ("$id", reservationId.Value.ToString("D")));
            return await ReadAsync(command, cancellationToken).ConfigureAwait(false);
        }

        public async Task AppendAsync(LedgerEntry entry, CancellationToken cancellationToken = default)
        {
            await using var insert = Command(
                """
                INSERT INTO ledger_entries (kind, reservation_id, amount, currency, cost_kind, expires_at, overrun, run_id, task_id, at, idempotency_key, actor_kind, actor_id, reason)
                VALUES ($kind, $reservation, $amount, $currency, $costKind, $expires, $overrun, $run, $task, $at, $key, $actorKind, $actorId, $reason)
                RETURNING seq
                """,
                ("$kind", Codecs.Enum(entry.Kind)),
                ("$reservation", (object?)entry.ReservationId?.Value.ToString("D") ?? DBNull.Value),
                ("$amount", (object?)entry.Amount?.Amount.ToString(CultureInfo.InvariantCulture) ?? DBNull.Value),
                ("$currency", (object?)entry.Amount?.Currency ?? DBNull.Value),
                ("$costKind", entry.CostKind is { } kind ? Codecs.Enum(kind) : DBNull.Value),
                ("$expires", entry.ExpiresAt is { } expires ? Codecs.Timestamp(expires) : DBNull.Value),
                ("$overrun", entry.Overrun ? 1 : 0),
                ("$run", (object?)entry.RunId ?? DBNull.Value),
                ("$task", (object?)entry.TaskId ?? DBNull.Value),
                ("$at", Codecs.Timestamp(entry.At)),
                ("$key", entry.IdempotencyKey),
                ("$actorKind", entry.Actor is { } actor ? Codecs.Enum(actor.Kind) : DBNull.Value),
                ("$actorId", (object?)entry.Actor?.Id ?? DBNull.Value),
                ("$reason", (object?)entry.Reason ?? DBNull.Value));
            var seq = Convert.ToInt64(await insert.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false), CultureInfo.InvariantCulture);
            for (var i = 0; i < entry.Scopes.Count; i++)
            {
                await using var scope = Command(
                    "INSERT INTO ledger_entry_scopes (seq, scope, position) VALUES ($seq, $scope, $position)",
                    ("$seq", seq),
                    ("$scope", entry.Scopes[i].Key),
                    ("$position", i));
                await scope.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }
        }

        public async Task<LedgerOperation?> GetOperationAsync(string key, CancellationToken cancellationToken = default)
        {
            await using var command = Command("SELECT request_hash, outcome FROM ledger_operations WHERE idempotency_key = $key", ("$key", key));
            await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? new LedgerOperation(key, reader.GetString(0), reader.GetString(1)) : null;
        }

        public async Task PutOperationAsync(LedgerOperation operation, CancellationToken cancellationToken = default)
        {
            await using var command = Command(
                "INSERT INTO ledger_operations (idempotency_key, request_hash, outcome) VALUES ($key, $hash, $outcome)",
                ("$key", operation.Key),
                ("$hash", operation.RequestHash),
                ("$outcome", operation.Outcome));
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        public async Task CommitAsync(CancellationToken cancellationToken = default)
        {
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            _completed = true;
        }

        public async ValueTask DisposeAsync()
        {
            if (!_completed)
            {
                await transaction.RollbackAsync().ConfigureAwait(false);
            }

            await transaction.DisposeAsync().ConfigureAwait(false);
            await connection.DisposeAsync().ConfigureAwait(false);
        }

        private static async Task<IReadOnlyList<LedgerEntry>> ReadAsync(SqliteCommand command, CancellationToken cancellationToken)
        {
            var entries = new List<LedgerEntry>();
            await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                string? Text(int i) => reader.IsDBNull(i) ? null : reader.GetString(i);
                var amount = Text(3);
                entries.Add(new LedgerEntry
                {
                    Sequence = reader.GetInt64(0),
                    Kind = Codecs.ParseEnum<LedgerEntryKind>(reader.GetString(1)),
                    ReservationId = Text(2) is { } id ? new ReservationId(Guid.ParseExact(id, "D")) : null,
                    Amount = amount is null ? null : new Money(decimal.Parse(amount, NumberStyles.Number, CultureInfo.InvariantCulture), reader.GetString(4)),
                    CostKind = Text(5) is { } costKind ? Codecs.ParseEnum<CostKind>(costKind) : null,
                    ExpiresAt = Text(6) is { } expires ? Codecs.ParseTimestamp(expires) : null,
                    Overrun = reader.GetInt64(7) == 1,
                    RunId = Text(8),
                    TaskId = Text(9),
                    At = Codecs.ParseTimestamp(reader.GetString(10)),
                    IdempotencyKey = reader.GetString(11),
                    Actor = Text(12) is { } actorKind ? new Actor(Codecs.ParseEnum<ActorKind>(actorKind), reader.GetString(13)) : null,
                    Reason = Text(14),
                    Scopes = Codecs.Read(reader.GetString(15), e => e.EnumerateArray().Select(s => new BudgetScope(s.GetString()!)).ToList()),
                });
            }

            return entries;
        }

        private SqliteCommand Command(string sql, params (string Name, object Value)[] parameters)
        {
            ObjectDisposedException.ThrowIf(_completed, this);
            var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = sql;
            foreach (var (name, value) in parameters)
            {
                command.Parameters.AddWithValue(name, value);
            }

            return command;
        }
    }
}
