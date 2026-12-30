using Microsoft.Data.Sqlite;

namespace Orchideskit;

public sealed partial class OrchidStore
{
    private const long CurrentVersion = 13;

    // Ordered schema steps: index i migrates from version i to version i + 1.
    private static readonly string[] MigrationSteps =
    [
        // Both a fresh file and the original name-only collection have version zero.
        """
        CREATE TABLE IF NOT EXISTS orchids (
            id   INTEGER PRIMARY KEY,
            name TEXT NOT NULL CHECK (length(trim(name)) > 0)
        );
        ALTER TABLE orchids ADD COLUMN notes TEXT NOT NULL DEFAULT '';
        PRAGMA user_version = 1;
        """,
        """
        ALTER TABLE orchids ADD COLUMN seller TEXT NOT NULL DEFAULT '';
        PRAGMA user_version = 2;
        """,
        """
        ALTER TABLE orchids ADD COLUMN purchase_price_cents INTEGER
            CHECK (purchase_price_cents IS NULL OR
                   (typeof(purchase_price_cents) = 'integer' AND purchase_price_cents >= 0));
        PRAGMA user_version = 3;
        """,
        """
        ALTER TABLE orchids ADD COLUMN acquisition_date TEXT;
        PRAGMA user_version = 4;
        """,
        """
        ALTER TABLE orchids ADD COLUMN classification INTEGER NOT NULL DEFAULT 0
            CHECK (classification IN (0, 1, 2));
        PRAGMA user_version = 5;
        """,
        """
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
        """,
        """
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
        """,
        """
        ALTER TABLE orchids ADD COLUMN division_id INTEGER REFERENCES events(id);
        CREATE INDEX division_children ON orchids(division_id) WHERE division_id IS NOT NULL;
        PRAGMA user_version = 8;
        """,
        // Existing events have no known recording time, even when the event date is exact.
        """
        ALTER TABLE events ADD COLUMN recorded_at TEXT;
        PRAGMA user_version = 9;
        """,
        // Matching recording times do not establish that older entries were saved together.
        """
        ALTER TABLE events ADD COLUMN session_id TEXT;
        CREATE UNIQUE INDEX event_session_plant ON events(session_id, orchid_id) WHERE session_id IS NOT NULL;
        PRAGMA user_version = 10;
        """,
        """
        ALTER TABLE events ADD COLUMN removed_at TEXT;
        PRAGMA user_version = 11;
        """,
        """
        CREATE TABLE events_v12 (
            id INTEGER PRIMARY KEY,
            orchid_id INTEGER NOT NULL REFERENCES orchids(id),
            kind TEXT NOT NULL CHECK (kind IN ('Bloom', 'Repotting', 'Division', 'General note', 'Fertilizing', 'Pest control')),
            event_date TEXT,
            note TEXT NOT NULL,
            fertilizer TEXT NOT NULL CHECK (kind = 'Fertilizing' OR fertilizer = ''),
            recorded_at TEXT,
            session_id TEXT,
            removed_at TEXT
        );
        INSERT INTO events_v12 (id, orchid_id, kind, event_date, note, fertilizer, recorded_at, session_id, removed_at)
            SELECT id, orchid_id, kind, event_date, note, fertilizer, recorded_at, session_id, removed_at FROM events;
        DROP TABLE events;
        ALTER TABLE events_v12 RENAME TO events;
        CREATE INDEX plant_events ON events(orchid_id, event_date);
        CREATE UNIQUE INDEX event_session_plant ON events(session_id, orchid_id) WHERE session_id IS NOT NULL;
        PRAGMA user_version = 12;
        """,
        // Keep import order even when the most recently added photo is permanently removed.
        """
        CREATE UNIQUE INDEX event_owner ON events(id, orchid_id);
        CREATE TABLE photos (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            orchid_id INTEGER NOT NULL REFERENCES orchids(id),
            event_id INTEGER,
            profile_date TEXT CHECK (profile_date IS NULL OR (event_id IS NULL AND profile_date >= '0001' AND
                CASE length(profile_date)
                    WHEN 4 THEN strftime('%Y', profile_date || '-01-01')
                    WHEN 7 THEN strftime('%Y-%m', profile_date || '-01')
                    WHEN 10 THEN date(profile_date, '+0 days')
                END IS profile_date)),
            caption TEXT NOT NULL DEFAULT '',
            main_for INTEGER CHECK (main_for IS NULL OR (event_id IS NULL AND main_for = orchid_id)),
            file_key BLOB NOT NULL UNIQUE CHECK (length(file_key) = 16),
            sha256 BLOB NOT NULL CHECK (length(sha256) = 32),
            crop_x INTEGER,
            crop_y INTEGER,
            crop_width INTEGER,
            crop_height INTEGER,
            quarter_turns INTEGER NOT NULL DEFAULT 0 CHECK (quarter_turns BETWEEN 0 AND 3),
            CHECK ((crop_x IS NULL AND crop_y IS NULL AND crop_width IS NULL AND crop_height IS NULL)
                OR (crop_x IS NOT NULL AND crop_y IS NOT NULL AND crop_width IS NOT NULL AND crop_height IS NOT NULL
                    AND crop_x >= 0 AND crop_y >= 0 AND crop_width > 0 AND crop_height > 0)),
            FOREIGN KEY (event_id, orchid_id) REFERENCES events(id, orchid_id)
        ) STRICT;
        CREATE INDEX orchid_photos ON photos(orchid_id, event_id, profile_date DESC);
        CREATE UNIQUE INDEX photo_main ON photos(main_for);
        PRAGMA user_version = 13;
        """
    ];

    private static void Migrate(SqliteConnection connection, bool backup = false)
    {
        // DROP TABLE implicitly deletes events referenced by orchids.division_id. SQLite
        // requires changing enforcement outside the transaction. Check links before commit.
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA foreign_keys = OFF;";
        command.ExecuteNonQuery();
        try
        {
            ApplyMigrations(connection, backup);
        }
        finally
        {
            command.CommandText = "PRAGMA foreign_keys = ON;";
            command.ExecuteNonQuery();
        }
    }

    private static void ApplyMigrations(SqliteConnection connection, bool backup)
    {
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "PRAGMA user_version;";
        var version = (long)command.ExecuteScalar()!;
        if (version is < 0 or > CurrentVersion)
            throw CollectionError(CollectionProblem.UnsupportedVersion, $"Unsupported collection version: {version}.");

        // A blank backup must not become a fresh collection. Check the original inventory
        // before any migration can add or replace tables in the private snapshot.
        if (backup || version == 12)
            ValidateTableList(command, version);
        if (version == 12)
            ValidateCollectionTables(command, allowPestControl: true);
        if (version == 13 && !backup)
            ValidatePhotoTable(command);

        for (var step = (int)version; step < MigrationSteps.Length; step++)
        {
            if (step == 11)
                ValidateCollectionTables(command, allowPestControl: false);
            command.CommandText = MigrationSteps[step];
            command.ExecuteNonQuery();
        }
        if (version < CurrentVersion)
            ValidateReferences(command);
        transaction.Commit();
    }

    private static void ValidateTableList(SqliteCommand command, long version)
    {
        HashSet<string> expected = ["orchids"];
        if (version >= 6)
            expected.Add("archives");
        if (version >= 7)
            expected.Add("events");
        if (version >= 13)
            expected.Add("photos");

        command.CommandText = """
            SELECT name, type FROM sqlite_schema
            WHERE type IN ('trigger', 'view') OR (type = 'table' AND name NOT GLOB 'sqlite_*');
            """;
        using var tables = command.ExecuteReader();
        while (tables.Read())
            if (tables.GetString(1) != "table" || !expected.Remove(tables.GetString(0)))
                throw CollectionError(CollectionProblem.InvalidData, "Unexpected collection object.");
        if (expected.Count != 0)
            throw CollectionError(CollectionProblem.InvalidData, "Missing collection table.");
    }

    private static void ValidatePhotoTable(SqliteCommand command)
    {
        command.CommandText = """
            SELECT count(*) FROM pragma_table_info('photos', 'main')
            WHERE EXISTS (SELECT 1 FROM pragma_table_list WHERE schema = 'main' AND name = 'photos'
                AND type = 'table' AND strict = 1 AND ncol = 13)
              AND ((name = 'id' AND type = 'INTEGER' AND pk = 1) OR (pk = 0 AND (
                  (name IN ('orchid_id', 'quarter_turns') AND type = 'INTEGER' AND "notnull" = 1)
                  OR (name IN ('event_id', 'main_for', 'crop_x', 'crop_y', 'crop_width', 'crop_height')
                      AND type = 'INTEGER' AND "notnull" = 0)
                  OR (name = 'profile_date' AND type = 'TEXT' AND "notnull" = 0)
                  OR (name = 'caption' AND type = 'TEXT' AND "notnull" = 1)
                  OR (name IN ('file_key', 'sha256') AND type = 'BLOB' AND "notnull" = 1)
              )));
            """;
        if ((long)command.ExecuteScalar()! != 13)
            throw CollectionError(CollectionProblem.InvalidData, "Unrecognized photo columns.");
    }

    // Keep the IOException contract for both opening a collection and checking a backup.
    private static IOException CollectionError(CollectionProblem problem, string message) =>
        new(message) { Data = { [typeof(CollectionProblem)] = problem } };

    internal static CollectionProblem? GetCollectionProblem(Exception error) =>
        error.Data[typeof(CollectionProblem)] as CollectionProblem?;
}

internal enum CollectionProblem { UnsupportedVersion, InvalidData }
