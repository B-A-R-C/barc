using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Barc.Core.Persistence;
using Microsoft.Data.Sqlite;

namespace Barc.Persistence.Sqlite;

/// <summary>A numbered, immutable schema migration.</summary>
/// <param name="Version">The migration number (1, 2, …).</param>
/// <param name="Name">The script name.</param>
/// <param name="Sql">The script.</param>
internal sealed record Migration(int Version, string Name, string Sql)
{
    /// <summary>Gets the SHA-256 of the script (UTF-8, line endings normalized to LF).</summary>
    /// <remarks>Computed on access (not cached) so that a copy made with <c>with { Sql = … }</c> can never carry a stale hash.</remarks>
    public string Sha256 => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Sql.ReplaceLineEndings("\n"))));
}

/// <summary>
/// Applies embedded migrations and refuses to open databases it cannot vouch for: an applied migration whose script
/// hash changed, or a database migrated by a newer BARC version.
/// </summary>
internal static class SqliteMigrator
{
    public static IReadOnlyList<Migration> Embedded { get; } = LoadEmbedded();

    public static void Migrate(SqliteConnection connection, IReadOnlyList<Migration> migrations)
    {
        Execute(connection, """
            CREATE TABLE IF NOT EXISTS schema_migrations (
                version     INTEGER NOT NULL PRIMARY KEY,
                name        TEXT    NOT NULL,
                sha256      TEXT    NOT NULL,
                applied_at  TEXT    NOT NULL
            ) STRICT;
            """);

        var applied = new Dictionary<int, (string Name, string Sha256)>();
        using (var query = connection.CreateCommand())
        {
            query.CommandText = "SELECT version, name, sha256 FROM schema_migrations ORDER BY version";
            using var reader = query.ExecuteReader();
            while (reader.Read())
            {
                applied[reader.GetInt32(0)] = (reader.GetString(1), reader.GetString(2));
            }
        }

        var known = migrations.ToDictionary(m => m.Version);
        foreach (var (version, record) in applied)
        {
            if (!known.TryGetValue(version, out var migration))
            {
                throw new StateStoreUnavailableException(
                    $"The state database was migrated by a newer BARC version (schema migration {version} '{record.Name}' is unknown to this version). Upgrade BARC or use a different state file.");
            }

            if (!string.Equals(migration.Sha256, record.Sha256, StringComparison.Ordinal))
            {
                throw new StateStoreUnavailableException(
                    $"Schema migration {version} '{record.Name}' was applied with a different script (hash {record.Sha256}, expected {migration.Sha256}). The database cannot be trusted.");
            }
        }

        foreach (var migration in migrations.Where(m => !applied.ContainsKey(m.Version)).OrderBy(m => m.Version))
        {
            using var transaction = connection.BeginTransaction(deferred: false);
            Execute(connection, migration.Sql, transaction);
            using var record = connection.CreateCommand();
            record.Transaction = transaction;
            record.CommandText = "INSERT INTO schema_migrations (version, name, sha256, applied_at) VALUES ($version, $name, $sha, $at)";
            record.Parameters.AddWithValue("$version", migration.Version);
            record.Parameters.AddWithValue("$name", migration.Name);
            record.Parameters.AddWithValue("$sha", migration.Sha256);
            record.Parameters.AddWithValue("$at", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
            record.ExecuteNonQuery();
            transaction.Commit();
        }
    }

    private static void Execute(SqliteConnection connection, string sql, SqliteTransaction? transaction = null)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static List<Migration> LoadEmbedded()
    {
        const string Prefix = "Barc.Persistence.Sqlite.Migrations.";
        var assembly = Assembly.GetExecutingAssembly();
        var migrations = new List<Migration>();
        foreach (var resource in assembly.GetManifestResourceNames().Where(n => n.StartsWith(Prefix, StringComparison.Ordinal)).Order(StringComparer.Ordinal))
        {
            var name = resource[Prefix.Length..];
            var version = int.Parse(name.AsSpan(0, name.IndexOf('_', StringComparison.Ordinal)), NumberStyles.None, CultureInfo.InvariantCulture);
            using var stream = assembly.GetManifestResourceStream(resource)!;
            using var reader = new StreamReader(stream, Encoding.UTF8);
            migrations.Add(new Migration(version, name, reader.ReadToEnd()));
        }

        if (migrations.Count == 0 || migrations.Select((m, i) => m.Version != i + 1).Any(gap => gap))
        {
            throw new InvalidOperationException("Embedded migrations must be numbered consecutively from 1.");
        }

        return migrations;
    }
}
