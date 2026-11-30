using Barc.Core.Persistence;
using Microsoft.Data.Sqlite;

namespace Barc.Persistence.Sqlite;

/// <summary>
/// SQLite implementation of <see cref="IStateStore"/>: one database file, write-ahead logging, foreign keys on,
/// parameterized SQL only, and one immediate (write-locked) transaction per <see cref="IStateTransaction"/>, so
/// transactions are serialized and a crash leaves either all or none of a transaction's changes.
/// </summary>
public sealed class SqliteStateStore : IStateStore
{
    private readonly string _connectionString;

    private SqliteStateStore(string connectionString) => _connectionString = connectionString;

    /// <summary>Gets the database file path.</summary>
    public required string Path { get; init; }

    /// <summary>
    /// Opens (creating if necessary) the database at <paramref name="path"/> and applies pending migrations. On Unix
    /// the directory is created with mode 0700 and the file with mode 0600, because the store holds audit and budget data.
    /// </summary>
    /// <param name="path">The database file. Use <see cref="StateStoreLocation"/> to choose it.</param>
    /// <exception cref="StateStoreUnavailableException">Migrations were tampered with or the database is newer than this BARC version.</exception>
    public static SqliteStateStore Open(string path) => Open(path, SqliteMigrator.Embedded);

    internal static SqliteStateStore Open(string path, IReadOnlyList<Migration> migrations)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var fullPath = System.IO.Path.GetFullPath(path);
        var directory = System.IO.Path.GetDirectoryName(fullPath)!;
        if (!Directory.Exists(directory))
        {
            if (OperatingSystem.IsWindows())
            {
                Directory.CreateDirectory(directory);
            }
            else
            {
                Directory.CreateDirectory(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }
        }

        if (!File.Exists(fullPath))
        {
            using (File.Create(fullPath))
            {
            }

            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(fullPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }
        }

        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = fullPath,
            Mode = SqliteOpenMode.ReadWrite,
            Pooling = false,
            DefaultTimeout = 30,
            ForeignKeys = true,
        }.ToString();

        using (var connection = new SqliteConnection(connectionString))
        {
            connection.Open();
            using (var pragma = connection.CreateCommand())
            {
                pragma.CommandText = "PRAGMA journal_mode = WAL; PRAGMA synchronous = FULL;";
                pragma.ExecuteNonQuery();
            }

            try
            {
                SqliteMigrator.Migrate(connection, migrations);
            }
            catch (SqliteException ex)
            {
                throw new StateStoreUnavailableException($"The state database '{fullPath}' cannot be opened: {ex.Message}", ex);
            }
        }

        return new SqliteStateStore(connectionString) { Path = fullPath };
    }

    /// <inheritdoc />
    public async Task<IStateTransaction> BeginAsync(CancellationToken cancellationToken = default)
    {
        var (connection, transaction) = await BeginImmediateAsync(cancellationToken).ConfigureAwait(false);
        return new SqliteStateTransaction(connection, transaction);
    }

    /// <summary>Opens a connection and starts a <c>BEGIN IMMEDIATE</c> transaction (write lock taken up front, so writers
    /// are serialized and never deadlock on a lock upgrade).</summary>
    internal async Task<(SqliteConnection Connection, SqliteTransaction Transaction)> BeginImmediateAsync(CancellationToken cancellationToken)
    {
        var connection = new SqliteConnection(_connectionString);
        try
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            using (var pragma = connection.CreateCommand())
            {
                pragma.CommandText = "PRAGMA synchronous = FULL;";
                await pragma.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }

            return (connection, connection.BeginTransaction(System.Data.IsolationLevel.Serializable, deferred: false));
        }
        catch
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }
}
