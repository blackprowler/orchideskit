using Microsoft.Data.Sqlite;

namespace Orchideskit;

public sealed partial class OrchidStore
{
    private const long CurrentVersion = 12;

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
        """
    ];

    private static void Migrate(SqliteConnection connection)
    {
        // DROP TABLE implicitly deletes events referenced by orchids.division_id. SQLite
        // requires changing enforcement outside the transaction. Check links before commit.
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA foreign_keys = OFF;";
        command.ExecuteNonQuery();
        try
        {
            ApplyMigrations(connection);
        }
        finally
        {
            command.CommandText = "PRAGMA foreign_keys = ON;";
            command.ExecuteNonQuery();
        }
    }

    private static void ApplyMigrations(SqliteConnection connection)
    {
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "PRAGMA user_version;";
        var version = (long)command.ExecuteScalar()!;
        if (version is < 0 or > CurrentVersion)
            throw CollectionError(CollectionProblem.UnsupportedVersion, $"Unsupported collection version: {version}.");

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

    // Keep the IOException contract for both opening a collection and checking a backup.
    private static IOException CollectionError(CollectionProblem problem, string message) =>
        new(message) { Data = { [typeof(CollectionProblem)] = problem } };

    internal static CollectionProblem? GetCollectionProblem(Exception error) =>
        error.Data[typeof(CollectionProblem)] as CollectionProblem?;
}

internal enum CollectionProblem { UnsupportedVersion, InvalidData }
