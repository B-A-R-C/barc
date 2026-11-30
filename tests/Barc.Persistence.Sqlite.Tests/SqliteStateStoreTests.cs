using System.Diagnostics;
using System.Runtime.InteropServices;
using Barc.Core.Persistence;
using Barc.Core.Tasks;
using Microsoft.Data.Sqlite;
using static Barc.Persistence.Sqlite.Tests.TestData;

namespace Barc.Persistence.Sqlite.Tests;

public sealed class SqliteStateStoreTests : IDisposable
{
    private static readonly Migration First = new(1, "0001_test.sql", "CREATE TABLE a (x INTEGER) STRICT;");
    private static readonly Migration Second = new(2, "0002_test.sql", "CREATE TABLE b (y INTEGER) STRICT;");

    private readonly string _directory = Directory.CreateTempSubdirectory("barc-sqlite-").FullName;

    private string DatabasePath => Path.Combine(_directory, "state.db");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void Embedded_migrations_are_numbered_from_one() =>
        Assert.Equal(Enumerable.Range(1, SqliteMigrator.Embedded.Count), SqliteMigrator.Embedded.Select(m => m.Version));

    [Fact]
    public void A_fresh_database_records_every_applied_migration_with_its_hash()
    {
        SqliteStateStore.Open(DatabasePath);
        var rows = Query("SELECT version, sha256 FROM schema_migrations ORDER BY version", r => (r.GetInt32(0), r.GetString(1)));
        Assert.Equal(SqliteMigrator.Embedded.Select(m => (m.Version, m.Sha256)), rows);
        Assert.Equal("wal", Query("PRAGMA journal_mode", r => r.GetString(0)).Single());
    }

    [Fact]
    public void Reopening_is_idempotent()
    {
        SqliteStateStore.Open(DatabasePath);
        SqliteStateStore.Open(DatabasePath);
        Assert.Equal(SqliteMigrator.Embedded.Count, Query("SELECT COUNT(*) FROM schema_migrations", r => r.GetInt32(0)).Single());
    }

    [Fact]
    public void Pending_migrations_are_applied_on_upgrade()
    {
        SqliteStateStore.Open(DatabasePath, [First]);
        SqliteStateStore.Open(DatabasePath, [First, Second]);
        Assert.Equal([1, 2], Query("SELECT version FROM schema_migrations ORDER BY version", r => r.GetInt32(0)));
    }

    [Fact]
    public void A_changed_migration_script_refuses_startup()
    {
        SqliteStateStore.Open(DatabasePath, [First]);
        var tampered = First with { Sql = First.Sql + " -- edited" };
        var ex = Assert.Throws<StateStoreUnavailableException>(() => SqliteStateStore.Open(DatabasePath, [tampered]));
        Assert.Contains("different script", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_database_from_a_newer_barc_version_refuses_startup()
    {
        SqliteStateStore.Open(DatabasePath, [First, Second]);
        var ex = Assert.Throws<StateStoreUnavailableException>(() => SqliteStateStore.Open(DatabasePath, [First]));
        Assert.Contains("newer BARC version", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Migration_hashes_ignore_line_ending_differences() =>
        Assert.Equal(First.Sha256, (First with { Sql = First.Sql.Replace("\n", "\r\n", StringComparison.Ordinal) }).Sha256);

    [Fact]
    public async Task Task_events_are_append_only_in_the_database()
    {
        var store = SqliteStateStore.Open(DatabasePath);
        var task = BusyTask();
        await using (var tx = await store.BeginAsync(Token))
        {
            await tx.Tasks.SaveAsync(task, 0, Token);
            await tx.CommitAsync(Token);
        }

        var update = Assert.Throws<SqliteException>(() => Execute("UPDATE task_events SET reason = 'rewritten' WHERE seq = 1"));
        Assert.Contains("append-only", update.Message, StringComparison.Ordinal);
        Assert.Throws<SqliteException>(() => Execute("DELETE FROM task_events"));
    }

    [Fact]
    public async Task Events_are_stored_one_row_each_with_the_resulting_state()
    {
        var store = SqliteStateStore.Open(DatabasePath);
        var task = BusyTask();
        await using (var tx = await store.BeginAsync(Token))
        {
            await tx.Tasks.SaveAsync(task, 0, Token);
            await tx.CommitAsync(Token);
        }

        var rows = Query("SELECT seq, kind, state_after FROM task_events ORDER BY seq", r => (r.GetInt64(0), r.GetString(1), r.GetString(2)));
        Assert.Equal(task.Events.Count, rows.Count);
        Assert.Equal("review", rows[^1].Item3);
        Assert.Equal(("planned", "planned"), (rows[1].Item2, rows[1].Item3));
    }

    [Fact]
    public async Task Tampered_rows_are_detected_as_corruption_on_load()
    {
        var store = SqliteStateStore.Open(DatabasePath);
        var task = BusyTask();
        await using (var tx = await store.BeginAsync(Token))
        {
            await tx.Tasks.SaveAsync(task, 0, Token);
            await tx.CommitAsync(Token);
        }

        // Forge an agent self-authorization by bypassing the triggers (as an attacker with file access could).
        Execute("DROP TRIGGER task_events_append_only_update; UPDATE task_events SET actor_kind = 'agent', payload = json_set(payload, '$.policy_rule_id', NULL) WHERE seq = 3;");
        await using var read = await store.BeginAsync(Token);
        var ex = await Assert.ThrowsAsync<CorruptTaskHistoryException>(() => read.Tasks.GetAsync(task.Id, Token));
        Assert.Equal(2, ex.EventIndex);
    }

    [Fact]
    public async Task Undecodable_payloads_are_reported_as_corruption()
    {
        var store = SqliteStateStore.Open(DatabasePath);
        var task = BusyTask();
        await using (var tx = await store.BeginAsync(Token))
        {
            await tx.Tasks.SaveAsync(task, 0, Token);
            await tx.CommitAsync(Token);
        }

        Execute("DROP TRIGGER task_events_append_only_update; UPDATE task_events SET kind = 'teleported' WHERE seq = 1;");
        await using var read = await store.BeginAsync(Token);
        await Assert.ThrowsAsync<CorruptTaskHistoryException>(() => read.Tasks.GetAsync(task.Id, Token));
    }

    [Fact]
    public void The_database_file_is_private_to_the_user_on_unix()
    {
        Assert.SkipWhen(RuntimeInformation.IsOSPlatform(OSPlatform.Windows), "Unix file modes do not apply on Windows.");
        var nested = Path.Combine(_directory, "nested", "state.db");
        SqliteStateStore.Open(nested);
#pragma warning disable CA1416 // Guarded by the skip above.
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(nested));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(Path.GetDirectoryName(nested)!));
#pragma warning restore CA1416
    }

    [Fact]
    public async Task A_process_killed_mid_transaction_leaves_a_consistent_database()
    {
        SqliteStateStore.Open(DatabasePath);
        var taskId = Guid.NewGuid();
        var helper = Path.Combine(AppContext.BaseDirectory, "Barc.Persistence.Sqlite.CrashHelper.dll");
        var dotnet = Path.GetFullPath(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", "..", OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet"));
        var start = new ProcessStartInfo(dotnet) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        start.ArgumentList.Add(helper);
        start.ArgumentList.Add(DatabasePath);
        start.ArgumentList.Add(taskId.ToString());

        using (var process = Process.Start(start)!)
        {
            var output = await process.StandardOutput.ReadToEndAsync(Token);
            await process.WaitForExitAsync(Token);
            Assert.Contains("written", output, StringComparison.Ordinal);   // it wrote before crashing
            Assert.NotEqual(0, process.ExitCode);
        }

        var store = SqliteStateStore.Open(DatabasePath);   // recovery and migration checks still pass
        await using var read = await store.BeginAsync(Token);
        Assert.Null(await read.Tasks.GetAsync(new TaskId(taskId), Token));
        Assert.Null(await read.Values.GetAsync("crash", "key", Token));
        Assert.Equal("ok", Query("PRAGMA integrity_check", r => r.GetString(0)).Single());
    }

    private void Execute(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={DatabasePath};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private List<T> Query<T>(string sql, Func<SqliteDataReader, T> map)
    {
        using var connection = new SqliteConnection($"Data Source={DatabasePath};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        using var reader = command.ExecuteReader();
        var result = new List<T>();
        while (reader.Read())
        {
            result.Add(map(reader));
        }

        return result;
    }
}
