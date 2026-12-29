using System.Globalization;
using Microsoft.Data.Sqlite;

namespace Orchideskit;

public sealed partial class OrchidStore
{
    private static void LoadBackup(string path, SqliteConnection snapshot, string liveFile)
    {
        var options = new SqliteConnectionStringBuilder
        {
            DataSource = Path.GetFullPath(path),
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        };
        using var source = new SqliteConnection(options.ToString());
        source.Open();
        var pathComparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (source.DataSource.Equals(liveFile, pathComparison))
            throw new IOException("Choose a backup, not the current collection.");
        source.BackupDatabase(snapshot);

        using var command = snapshot.CreateCommand();
        ValidateBackupSchema(snapshot, command);
        ValidateBackupIntegrity(command);
        ValidateBackupValues(command);
    }

    private static void ValidateBackupSchema(SqliteConnection snapshot, SqliteCommand command)
    {
        command.CommandText = "PRAGMA trusted_schema = OFF;";
        command.ExecuteNonQuery();
        command.CommandText = """
            SELECT count(*) FROM pragma_table_list WHERE schema = 'main' AND type = 'table' AND name = 'orchids'
              AND NOT EXISTS (SELECT 1 FROM sqlite_schema WHERE type IN ('trigger', 'view')
                  OR (type = 'table' AND name NOT IN ('orchids', 'archives', 'events') AND name NOT GLOB 'sqlite_*'));
            """;
        if ((long)command.ExecuteScalar()! != 1)
            throw new IOException("Not an Orchideskit collection.");

        // Only migrate the private snapshot. Version zero must not turn a blank file into a backup.
        Migrate(snapshot);
        ValidateCollectionTables(command, allowPestControl: true);
    }

    private static void ValidateCollectionTables(SqliteCommand command, bool allowPestControl)
    {
        command.CommandText = """
            SELECT count(*) FROM pragma_table_list AS t
            WHERE t.schema = 'main' AND t.type = 'table'
              AND (t.name, t.ncol) IN (('orchids', 8), ('archives', 7), ('events', 9))
              AND EXISTS (SELECT 1 FROM pragma_table_info(t.name) AS c
                          WHERE c.name = 'id' AND c.type = 'INTEGER' AND c.pk = 1);
            """;
        if ((long)command.ExecuteScalar()! != 3)
            throw CollectionError(CollectionProblem.InvalidData, "Unrecognized collection tables.");
        command.CommandText = """
            SELECT count(*) FROM pragma_table_info('events')
            WHERE name = 'id' OR (pk = 0 AND (
                (name = 'orchid_id' AND type = 'INTEGER')
                OR (name IN ('kind', 'note', 'fertilizer') AND type = 'TEXT')
                OR (name IN ('event_date', 'recorded_at', 'session_id', 'removed_at') AND type = 'TEXT' AND "notnull" = 0)
            ));
            """;
        if ((long)command.ExecuteScalar()! != 9)
            throw CollectionError(CollectionProblem.InvalidData, "Unrecognized event columns.");

        // A source can lack CHECK constraints or use a case-insensitive collation.
        // Include removed events and reject types that were illegal at the source version.
        command.CommandText = """
            SELECT 1 FROM events
            WHERE typeof(id) <> 'integer' OR typeof(orchid_id) <> 'integer' OR typeof(note) <> 'text'
               OR typeof(kind) <> 'text' OR typeof(fertilizer) <> 'text'
               OR typeof(event_date) NOT IN ('text', 'null') OR typeof(recorded_at) NOT IN ('text', 'null')
               OR typeof(session_id) NOT IN ('text', 'null') OR typeof(removed_at) NOT IN ('text', 'null')
               OR (kind COLLATE BINARY NOT IN ('Bloom', 'Repotting', 'Division', 'General note', 'Fertilizing')
                   AND NOT ($allowPestControl AND kind COLLATE BINARY = 'Pest control'))
               OR (kind COLLATE BINARY <> 'Fertilizing' AND fertilizer COLLATE BINARY <> '')
               OR NOT EXISTS (SELECT 1 FROM orchids WHERE orchids.id = events.orchid_id)
            LIMIT 1;
            """;
        command.Parameters.AddWithValue("$allowPestControl", allowPestControl);
        if (command.ExecuteScalar() is not null)
            throw CollectionError(CollectionProblem.InvalidData, "Invalid event details.");
        command.Parameters.Clear();
    }

    private static void ValidateBackupIntegrity(SqliteCommand command)
    {
        command.CommandText = "PRAGMA integrity_check;";
        if (command.ExecuteScalar() as string != "ok")
            throw new IOException("Damaged collection.");
        ValidateReferences(command);
    }

    private static void ValidateReferences(SqliteCommand command)
    {
        command.CommandText = "PRAGMA foreign_key_check;";
        if (command.ExecuteScalar() is not null)
            throw CollectionError(CollectionProblem.InvalidData, "Broken plant references.");
        command.CommandText = """
            SELECT 1 FROM orchids LEFT JOIN events ON events.id = orchids.division_id
            WHERE orchids.division_id IS NOT NULL
              AND (events.kind IS NOT 'Division' OR events.removed_at IS NOT NULL OR events.orchid_id >= orchids.id)
            LIMIT 1;
            """;
        if (command.ExecuteScalar() is not null)
            throw CollectionError(CollectionProblem.InvalidData, "Invalid division link.");
    }

    private static void ValidateBackupValues(SqliteCommand command)
    {
        command.CommandText = "SELECT name FROM orchids;";
        using (var names = command.ExecuteReader())
        {
            while (names.Read())
                if (names.IsDBNull(0) || string.IsNullOrWhiteSpace(names.GetString(0)))
                    throw new IOException("Missing orchid name.");
        }
        ValidateEventSessions(command);
        command.CommandText = """
            SELECT acquisition_date FROM orchids UNION ALL SELECT event_date FROM events
            UNION ALL SELECT event_date FROM archives UNION ALL SELECT recorded_on FROM archives
            UNION ALL SELECT restored_on FROM archives;
            """;
        var today = DateOnly.FromDateTime(DateTime.Today);
        using var dates = command.ExecuteReader();
        while (dates.Read())
            if (!dates.IsDBNull(0) && !Orchid.IsValidEventDate(dates.GetString(0), today))
                throw new IOException("Invalid collection date.");
    }

    private static void ValidateEventSessions(SqliteCommand command)
    {
        command.CommandText = """
            SELECT recorded_at FROM events WHERE recorded_at IS NOT NULL
            UNION ALL SELECT removed_at FROM events WHERE removed_at IS NOT NULL;
            """;
        using (var times = command.ExecuteReader())
        {
            while (times.Read())
                if (times.GetValue(0) is not string value || !DateTime.TryParseExact(value, "O", CultureInfo.InvariantCulture,
                        DateTimeStyles.RoundtripKind, out var time) || time.Kind != DateTimeKind.Utc)
                    throw new IOException("Invalid event recording or removal time.");
        }

        // A backup may lack the unique index. Corrections can change any of the event details.
        command.CommandText = """
            SELECT session_id, count(*) = count(DISTINCT orchids.id)
                AND count(*) = count(recorded_at) AND count(DISTINCT recorded_at) = 1 AS consistent
            FROM events LEFT JOIN orchids ON orchids.id = events.orchid_id
            WHERE session_id IS NOT NULL GROUP BY session_id COLLATE BINARY;
            """;
        using var sessions = command.ExecuteReader();
        while (sessions.Read())
        {
            if (sessions.GetValue(0) is not string value || !Guid.TryParseExact(value, "N", out var id)
                || id == Guid.Empty || id.ToString("N") != value)
                throw new IOException("Invalid event session ID.");
            if (!sessions.GetBoolean(1))
                throw new IOException("Inconsistent event session.");
        }
    }

    // SQLITE_CORRUPT and SQLITE_NOTADB only. A newer schema, lock or I/O error is not corruption.
    internal static bool IsCorruption(Exception error) => error is SqliteException { SqliteErrorCode: 11 or 26 };

    private static bool IsDamaged(string path)
    {
        if (File.ResolveLinkTarget(path, returnFinalTarget: false) is not null || HasJournal(path))
            return false;

        var options = new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false };
        using var connection = new SqliteConnection(options.ToString());
        try
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA user_version;";
            if ((long)command.ExecuteScalar()! is < 0 or > CurrentVersion)
                return false;
            command.CommandText = "PRAGMA integrity_check;";
            return command.ExecuteScalar() as string != "ok";
        }
        catch (SqliteException error) when (IsCorruption(error))
        {
            return true;
        }
    }

    internal static string RecoverDamaged(string databasePath, string backup)
    {
        // Import into a new database first. Never publish over a healthy collection or leave
        // journals from the damaged one beside the new file.
        var directory = Path.GetDirectoryName(databasePath)!;
        var temporary = Path.Combine(directory, Path.GetRandomFileName());
        File.Open(temporary, FileMode.CreateNew).Dispose();
        try
        {
            new OrchidStore(temporary).Recover(backup);
            // Even a read-only SQLite connection may create WAL sidecars. Check again after closing it.
            if (!IsDamaged(databasePath) || HasJournal(databasePath))
                throw new IOException("Cannot safely replace the current collection.");

            var folder = Directory.CreateDirectory(Path.Combine(directory, "Recovery backups"));
            var preserved = Path.Combine(folder.FullName, $"Damaged-{Guid.NewGuid():N}.db");
            File.Replace(temporary, databasePath, preserved);
            return preserved;
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    private static bool HasJournal(string path) =>
        File.Exists(path + "-wal") || File.Exists(path + "-shm") || File.Exists(path + "-journal");

    public (IReadOnlyList<Orchid> Plants, string? SafetyPath) Recover(string path, bool replace = false)
    {
        var options = new SqliteConnectionStringBuilder(_connectionString) { Mode = SqliteOpenMode.ReadWrite };
        using var connection = new SqliteConnection(options.ToString());
        connection.Open();
        using var snapshot = new SqliteConnection("Data Source=:memory:;Pooling=False");
        snapshot.Open();
        try
        {
            LoadBackup(path, snapshot, connection.DataSource);
        }
        catch (SqliteException error)
        {
            throw new IOException("Cannot read this collection backup.", error);
        }

        using var command = connection.CreateCommand();
        command.CommandText = "ATTACH DATABASE ':memory:' AS saved;";
        command.ExecuteNonQuery();
        snapshot.BackupDatabase(connection, "saved", "main");

        using var transaction = connection.BeginTransaction();
        command.Transaction = transaction;
        // Reserve the writer before checking or backing up so no edit can fall between them.
        string? safety = null;
        command.CommandText = "SELECT EXISTS (SELECT 1 FROM main.orchids);";
        if ((long)command.ExecuteScalar()! != 0)
        {
            if (!replace)
                throw new IOException("The collection is not empty.");

            var directory = Path.GetDirectoryName(Path.GetFullPath(options.DataSource))!;
            var folder = Directory.CreateDirectory(Path.Combine(directory, "Recovery backups"));
            safety = Path.Combine(folder.FullName, $"Orchideskit-{DateTime.Now:yyyy-MM-dd-HHmmss}-{Guid.NewGuid():N}.db");
            Backup(safety);
            using var verification = new SqliteConnection("Data Source=:memory:;Pooling=False");
            verification.Open();
            LoadBackup(safety, verification, connection.DataSource);
        }

        // Copy data, not schema objects. Divisions reference events which reference plants.
        command.CommandText = """
            PRAGMA defer_foreign_keys = ON;
            DELETE FROM main.archives;
            DELETE FROM main.events;
            DELETE FROM main.orchids;
            INSERT INTO main.orchids (id, name, notes, seller, purchase_price_cents, acquisition_date, classification, division_id)
                SELECT id, name, notes, seller, purchase_price_cents, acquisition_date, classification, division_id FROM saved.orchids;
            INSERT INTO main.events (id, orchid_id, kind, event_date, note, fertilizer, recorded_at, session_id, removed_at)
                SELECT id, orchid_id, kind, event_date, note, fertilizer, recorded_at, session_id, removed_at FROM saved.events;
            INSERT INTO main.archives (id, orchid_id, reason, event_date, note, recorded_on, restored_on)
                SELECT id, orchid_id, reason, event_date, note, recorded_on, restored_on FROM saved.archives;
            """;
        command.ExecuteNonQuery();
        // Read the new rows before committing: a failed refresh must not leave the UI on old IDs.
        var plants = ListAll(connection, transaction);
        transaction.Commit();
        return (plants, safety);
    }

    public void Backup(string path, bool overwrite = false)
    {
        path = Path.GetFullPath(path);
        var sourceOptions = new SqliteConnectionStringBuilder(_connectionString) { Mode = SqliteOpenMode.ReadOnly };
        using var source = new SqliteConnection(sourceOptions.ToString());
        source.Open();

        // Publish only a closed, complete snapshot, on the same filesystem as the destination.
        var temporary = Path.Combine(Path.GetDirectoryName(path)!, Path.GetRandomFileName());
        File.Open(temporary, FileMode.CreateNew).Dispose();
        try
        {
            // Looking up the unique staging file also catches aliases of the live directory.
            var live = Path.GetFullPath(sourceOptions.DataSource);
            var resolved = File.ResolveLinkTarget(live, returnFinalTarget: true)?.FullName ?? live;
            if (IsLiveFile(live) || IsLiveFile(resolved) || HasJournal(path))
                throw new IOException("Choose a destination separate from an active collection.");

            bool IsLiveFile(string database)
            {
                var name = Path.GetFileName(database);
                var target = Path.GetFileName(path);
                return (target.Equals(name, StringComparison.OrdinalIgnoreCase) ||
                        target.StartsWith(name + "-", StringComparison.OrdinalIgnoreCase)) &&
                    File.Exists(Path.Combine(Path.GetDirectoryName(database)!, Path.GetFileName(temporary)));
            }

            var options = new SqliteConnectionStringBuilder { DataSource = temporary, Pooling = false };
            using (var copy = new SqliteConnection(options.ToString()))
                source.BackupDatabase(copy);
            File.Move(temporary, path, overwrite);
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}
