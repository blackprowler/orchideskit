using System.Globalization;
using Microsoft.Data.Sqlite;

namespace Orchideskit;

public sealed class OrchidStore
{
    private const long CurrentVersion = 9;
    private readonly string _connectionString;

    public OrchidStore(string databasePath)
    {
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Pooling = false
        }.ToString();

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        Migrate(connection);
    }

    private static void Migrate(SqliteConnection connection)
    {
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "PRAGMA user_version;";
        var version = (long)command.ExecuteScalar()!;
        if (version is < 0 or > CurrentVersion)
            throw new IOException($"Unsupported collection version: {version}.");

        if (version == 0)
        {
            // Both a fresh file and the original name-only collection have version zero.
            command.CommandText = """
                CREATE TABLE IF NOT EXISTS orchids (
                    id   INTEGER PRIMARY KEY,
                    name TEXT NOT NULL CHECK (length(trim(name)) > 0)
                );
                ALTER TABLE orchids ADD COLUMN notes TEXT NOT NULL DEFAULT '';
                PRAGMA user_version = 1;
                """;
            command.ExecuteNonQuery();
        }
        if (version < 2)
        {
            command.CommandText = """
                ALTER TABLE orchids ADD COLUMN seller TEXT NOT NULL DEFAULT '';
                PRAGMA user_version = 2;
                """;
            command.ExecuteNonQuery();
        }
        if (version < 3)
        {
            command.CommandText = """
                ALTER TABLE orchids ADD COLUMN purchase_price_cents INTEGER
                    CHECK (purchase_price_cents IS NULL OR
                           (typeof(purchase_price_cents) = 'integer' AND purchase_price_cents >= 0));
                PRAGMA user_version = 3;
                """;
            command.ExecuteNonQuery();
        }
        if (version < 4)
        {
            command.CommandText = """
                ALTER TABLE orchids ADD COLUMN acquisition_date TEXT;
                PRAGMA user_version = 4;
                """;
            command.ExecuteNonQuery();
        }
        if (version < 5)
        {
            command.CommandText = """
                ALTER TABLE orchids ADD COLUMN classification INTEGER NOT NULL DEFAULT 0
                    CHECK (classification IN (0, 1, 2));
                PRAGMA user_version = 5;
                """;
            command.ExecuteNonQuery();
        }
        if (version < 6)
        {
            command.CommandText = """
                CREATE TABLE archives (
                    id INTEGER PRIMARY KEY,
                    orchid_id INTEGER NOT NULL REFERENCES orchids(id),
                    reason TEXT NOT NULL CHECK (reason IN ('Died', 'Sold', 'Given away', 'Other')),
                    event_date TEXT,
                    note TEXT NOT NULL,
                    recorded_on TEXT NOT NULL,
                    restored_on TEXT
                );
                CREATE UNIQUE INDEX current_archive ON archives(orchid_id) WHERE restored_on IS NULL;
                PRAGMA user_version = 6;
                """;
            command.ExecuteNonQuery();
        }
        if (version < 7)
        {
            command.CommandText = """
                CREATE TABLE events (
                    id INTEGER PRIMARY KEY,
                    orchid_id INTEGER NOT NULL REFERENCES orchids(id),
                    kind TEXT NOT NULL CHECK (kind IN ('Bloom', 'Repotting', 'Division', 'General note', 'Fertilizing')),
                    event_date TEXT,
                    note TEXT NOT NULL,
                    fertilizer TEXT NOT NULL CHECK (kind = 'Fertilizing' OR fertilizer = '')
                );
                CREATE INDEX plant_events ON events(orchid_id, event_date);
                PRAGMA user_version = 7;
                """;
            command.ExecuteNonQuery();
        }
        if (version < 8)
        {
            command.CommandText = """
                ALTER TABLE orchids ADD COLUMN division_id INTEGER REFERENCES events(id);
                CREATE INDEX division_children ON orchids(division_id) WHERE division_id IS NOT NULL;
                PRAGMA user_version = 8;
                """;
            command.ExecuteNonQuery();
        }
        if (version < 9)
        {
            // Existing events have no known recording time, even when the event date is exact.
            command.CommandText = """
                ALTER TABLE events ADD COLUMN recorded_at TEXT;
                PRAGMA user_version = 9;
                """;
            command.ExecuteNonQuery();
        }
        transaction.Commit();
    }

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
        if (source.DataSource.Equals(liveFile, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            throw new IOException("Choose a backup, not the current collection.");
        source.BackupDatabase(snapshot);
        using var command = snapshot.CreateCommand();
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
        command.CommandText = """
            SELECT count(*) FROM pragma_table_list AS t
            WHERE t.schema = 'main' AND t.type = 'table'
              AND (t.name, t.ncol) IN (('orchids', 8), ('archives', 7), ('events', 7))
              AND EXISTS (SELECT 1 FROM pragma_table_info(t.name) AS c
                          WHERE c.name = 'id' AND c.type = 'INTEGER' AND c.pk = 1);
            """;
        if ((long)command.ExecuteScalar()! != 3)
            throw new IOException("Unrecognized collection tables.");
        command.CommandText = "PRAGMA integrity_check;";
        if (command.ExecuteScalar() as string != "ok")
            throw new IOException("Damaged collection.");
        command.CommandText = "PRAGMA foreign_key_check;";
        if (command.ExecuteScalar() is not null)
            throw new IOException("Broken plant references.");
        command.CommandText = """
            SELECT 1 FROM orchids LEFT JOIN events ON events.id = orchids.division_id
            WHERE orchids.division_id IS NOT NULL AND (events.kind IS NOT 'Division' OR events.orchid_id >= orchids.id)
            LIMIT 1;
            """;
        if (command.ExecuteScalar() is not null)
            throw new IOException("Invalid division link.");
        command.CommandText = "SELECT name FROM orchids;";
        using (var names = command.ExecuteReader())
        {
            while (names.Read())
                if (names.IsDBNull(0) || string.IsNullOrWhiteSpace(names.GetString(0)))
                    throw new IOException("Missing orchid name.");
        }
        command.CommandText = "SELECT recorded_at FROM events WHERE recorded_at IS NOT NULL;";
        using (var times = command.ExecuteReader())
        {
            while (times.Read())
                if (!DateTime.TryParseExact(times.GetString(0), "O", CultureInfo.InvariantCulture,
                        DateTimeStyles.RoundtripKind, out var time) || time.Kind != DateTimeKind.Utc)
                    throw new IOException("Invalid event recording time.");
        }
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
        using (File.Open(temporary, FileMode.CreateNew)) { }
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
            INSERT INTO main.events (id, orchid_id, kind, event_date, note, fertilizer, recorded_at)
                SELECT id, orchid_id, kind, event_date, note, fertilizer, recorded_at FROM saved.events;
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
        using (File.Open(temporary, FileMode.CreateNew)) { }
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

    public Orchid Add(string? name)
    {
        var normalized = Orchid.NormalizeName(name);
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO orchids (name) VALUES ($name) RETURNING id;";
        command.Parameters.AddWithValue("$name", normalized);
        return new Orchid((long)command.ExecuteScalar()!, normalized);
    }

    public bool Rename(long id, string? name)
    {
        var normalized = Orchid.NormalizeName(name);
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE orchids SET name = $name WHERE id = $id;";
        command.Parameters.AddWithValue("$name", normalized);
        command.Parameters.AddWithValue("$id", id);
        return command.ExecuteNonQuery() == 1;
    }

    public bool SaveNotes(long id, string notes)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE orchids SET notes = $notes WHERE id = $id;";
        command.Parameters.AddWithValue("$notes", notes);
        command.Parameters.AddWithValue("$id", id);
        return command.ExecuteNonQuery() == 1;
    }

    public string? SaveSeller(long id, string? seller)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE orchids SET seller = $seller WHERE id = $id RETURNING seller;";
        command.Parameters.AddWithValue("$seller", seller?.Trim() ?? "");
        command.Parameters.AddWithValue("$id", id);
        return (string?)command.ExecuteScalar();
    }

    public bool SavePurchasePrice(long id, long? cents)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE orchids SET purchase_price_cents = $cents WHERE id = $id;";
        command.Parameters.AddWithValue("$cents", (object?)cents ?? DBNull.Value);
        command.Parameters.AddWithValue("$id", id);
        return command.ExecuteNonQuery() == 1;
    }

    public bool SaveAcquisitionDate(long id, string? date)
    {
        if (!Orchid.IsValidAcquisitionDate(date, DateOnly.FromDateTime(DateTime.Today)))
            throw new ArgumentException("Expected a valid acquisition date no later than today.", nameof(date));

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE orchids SET acquisition_date = $date WHERE id = $id;";
        command.Parameters.AddWithValue("$date", (object?)date ?? DBNull.Value);
        command.Parameters.AddWithValue("$id", id);
        return command.ExecuteNonQuery() == 1;
    }

    public bool SaveClassification(long id, Classification classification)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE orchids SET classification = $classification WHERE id = $id;";
        command.Parameters.AddWithValue("$classification", (int)classification);
        command.Parameters.AddWithValue("$id", id);
        return command.ExecuteNonQuery() == 1;
    }

    public long? SaveEvent(long orchidId, HistoryEntry entry, params string[] childNames)
    {
        if (childNames.Length > 0 && entry.Kind != "Division")
            throw new ArgumentException("Only divisions can create child plants.", nameof(childNames));
        var names = childNames.Select(Orchid.NormalizeName).ToArray();
        if (!entry.IsValid(DateOnly.FromDateTime(DateTime.Today)))
            throw new ArgumentException("Invalid event details or date.", nameof(entry));

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = entry.EventId is null ? """
            INSERT INTO events (orchid_id, kind, event_date, note, fertilizer, recorded_at)
            SELECT id, $kind, $date, $note, $fertilizer, $recorded FROM orchids WHERE id = $orchid
            RETURNING id;
            """ : """
            UPDATE events SET kind = $kind, event_date = $date, note = $note, fertilizer = $fertilizer
            WHERE id = $event AND orchid_id = $orchid
              AND ($kind = 'Division' OR NOT EXISTS (SELECT 1 FROM orchids WHERE division_id = $event))
            RETURNING id;
            """;
        if (entry.EventId is long eventId)
            command.Parameters.AddWithValue("$event", eventId);
        else
            command.Parameters.AddWithValue("$recorded", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$orchid", orchidId);
        command.Parameters.AddWithValue("$kind", entry.Kind);
        command.Parameters.AddWithValue("$date", (object?)entry.Date ?? DBNull.Value);
        command.Parameters.AddWithValue("$note", entry.Note);
        command.Parameters.AddWithValue("$fertilizer", entry.Fertilizer);
        if (command.ExecuteScalar() is not long savedId)
            return null;

        command.Parameters.Clear();
        command.CommandText = "INSERT INTO orchids (name, division_id) VALUES ($name, $division);";
        command.Parameters.AddWithValue("$division", savedId);
        var childName = command.Parameters.Add("$name", SqliteType.Text);
        foreach (var name in names)
        {
            childName.Value = name;
            if (command.ExecuteNonQuery() != 1)
                return null;
        }
        transaction.Commit();
        return savedId;
    }

    public IReadOnlyList<HistoryEntry> History(long orchidId)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, kind, event_date, note, fertilizer, id AS sequence, 0 AS restored
            FROM events WHERE orchid_id = $orchid
            UNION ALL
            SELECT NULL, 'Archived: ' || reason, event_date, note, '', id, 0
            FROM archives WHERE orchid_id = $orchid
            UNION ALL
            SELECT NULL, 'Restored', restored_on, '', '', id, 1
            FROM archives WHERE orchid_id = $orchid AND restored_on IS NOT NULL
            ORDER BY event_date DESC, sequence DESC, restored DESC;
            """;
        command.Parameters.AddWithValue("$orchid", orchidId);
        using var reader = command.ExecuteReader();
        var entries = new List<HistoryEntry>();
        while (reader.Read())
            entries.Add(new HistoryEntry(reader.IsDBNull(0) ? null : reader.GetInt64(0), reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2), reader.GetString(3), reader.GetString(4)));
        return entries;
    }

    public bool Archive(long id, string reason, string? date, string note)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        if (!ArchiveEntry.Reasons.Contains(reason))
            throw new ArgumentException("Choose an archive reason.", nameof(reason));
        if (!Orchid.IsValidEventDate(date, today))
            throw new ArgumentException("Expected a valid archive date no later than today.", nameof(date));

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO archives (orchid_id, reason, event_date, note, recorded_on)
            SELECT id, $reason, $date, $note, $today FROM orchids WHERE id = $id
            ON CONFLICT(orchid_id) WHERE restored_on IS NULL DO NOTHING;
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$reason", reason);
        command.Parameters.AddWithValue("$date", (object?)date ?? DBNull.Value);
        command.Parameters.AddWithValue("$note", note);
        command.Parameters.AddWithValue("$today", today);
        return command.ExecuteNonQuery() == 1;
    }

    public bool Restore(long id)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE archives SET restored_on = $today WHERE orchid_id = $id AND restored_on IS NULL;
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$today", DateOnly.FromDateTime(DateTime.Today));
        return command.ExecuteNonQuery() == 1;
    }

    public IReadOnlyList<Orchid> List() => ListAll().Where(plant => plant.Archive is null).ToArray();

    public IReadOnlyList<Orchid> ListAll()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return ListAll(connection, null);
    }

    private static List<Orchid> ListAll(SqliteConnection connection, SqliteTransaction? transaction)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT orchids.id, name, notes, seller, purchase_price_cents, acquisition_date, classification,
                   archives.reason, archives.event_date, archives.note,
                   events.id, events.orchid_id, events.event_date
            FROM orchids LEFT JOIN archives ON orchids.id = archives.orchid_id AND restored_on IS NULL
            LEFT JOIN events ON events.id = orchids.division_id
            ORDER BY orchids.id DESC;
            """;
        using var reader = command.ExecuteReader();
        var orchids = new List<Orchid>();
        while (reader.Read())
            orchids.Add(new Orchid(reader.GetInt64(0), reader.GetString(1), reader.GetString(2),
                reader.GetString(3), reader.IsDBNull(4) ? null : reader.GetInt64(4),
                reader.IsDBNull(5) ? null : reader.GetString(5), (Classification)reader.GetInt32(6),
                reader.IsDBNull(7) ? null : new ArchiveEntry(reader.GetString(7),
                    reader.IsDBNull(8) ? null : reader.GetString(8), reader.GetString(9)),
                reader.IsDBNull(10) ? null : new DivisionOrigin(reader.GetInt64(10), reader.GetInt64(11),
                    reader.IsDBNull(12) ? null : reader.GetString(12))));

        return orchids;
    }
}
