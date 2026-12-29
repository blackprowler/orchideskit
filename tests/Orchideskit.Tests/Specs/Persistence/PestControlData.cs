using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;

namespace Orchideskit.Tests.Specs.Persistence;

internal static class PestControlData
{
    // Build the historical tables independently. A current store with a changed version number
    // would never exercise the original five-kind constraint or the incoming division reference.
    internal static void CreateVersionEight(string path, bool enforceKinds = true)
    {
        Sql(path, """
            CREATE TABLE orchids (
                id INTEGER PRIMARY KEY, name TEXT NOT NULL CHECK (length(trim(name)) > 0),
                notes TEXT NOT NULL DEFAULT '', seller TEXT NOT NULL DEFAULT '',
                purchase_price_cents INTEGER CHECK (purchase_price_cents IS NULL OR
                    (typeof(purchase_price_cents) = 'integer' AND purchase_price_cents >= 0)),
                acquisition_date TEXT, classification INTEGER NOT NULL DEFAULT 0 CHECK (classification IN (0, 1, 2)),
                division_id INTEGER REFERENCES events(id)
            );
            CREATE INDEX division_children ON orchids(division_id) WHERE division_id IS NOT NULL;
            CREATE TABLE archives (
                id INTEGER PRIMARY KEY, orchid_id INTEGER NOT NULL REFERENCES orchids(id),
                reason TEXT NOT NULL CHECK (reason IN ('Died', 'Sold', 'Given away', 'Other')),
                event_date TEXT, note TEXT NOT NULL, recorded_on TEXT NOT NULL, restored_on TEXT
            );
            CREATE UNIQUE INDEX current_archive ON archives(orchid_id) WHERE restored_on IS NULL;
            """);
        if (enforceKinds)
            Sql(path, """
                CREATE TABLE events (
                    id INTEGER PRIMARY KEY, orchid_id INTEGER NOT NULL REFERENCES orchids(id),
                    kind TEXT NOT NULL CHECK (kind IN ('Bloom', 'Repotting', 'Division', 'General note', 'Fertilizing')),
                    event_date TEXT, note TEXT NOT NULL,
                    fertilizer TEXT NOT NULL CHECK (kind = 'Fertilizing' OR fertilizer = '')
                );
                """);
        else
            Sql(path, """
                CREATE TABLE events (
                    id INTEGER PRIMARY KEY, orchid_id INTEGER NOT NULL REFERENCES orchids(id),
                    kind TEXT, event_date TEXT, note TEXT NOT NULL, fertilizer TEXT NOT NULL
                );
                """);
        Sql(path, """
            CREATE INDEX plant_events ON events(orchid_id, event_date);
            INSERT INTO orchids VALUES (5, 'Vanda', 'Blue pot', 'Léa', 1250, '2019-03', 1, NULL);
            INSERT INTO events VALUES (9, 5, 'Division', '2020', 'Split', '');
            INSERT INTO orchids VALUES (17, 'Vanda', '', '', NULL, NULL, 0, 9);
            INSERT INTO events VALUES (11, 5, 'Bloom', '2024-02-29', 'First flower', ''),
                (12, 5, 'General note', NULL, 'New root', ''), (14, 17, 'Repotting', '2022-10', 'Bark', ''),
                (21, 17, 'Fertilizing', NULL, 'Weekly', 'Grow'), (22, 5, 'Fertilizing', '2024-02', 'Half', 'Mix');
            INSERT INTO archives VALUES (8, 17, 'Sold', '2024-03', 'Fair', '2024-03-12', NULL);
            PRAGMA user_version = 8;
            """);
    }

    internal static void CreateVersionEleven(string path, bool enforceKinds = true)
    {
        CreateVersionEight(path, enforceKinds);
        Sql(path, """
            ALTER TABLE events ADD COLUMN recorded_at TEXT;
            ALTER TABLE events ADD COLUMN session_id TEXT;
            CREATE UNIQUE INDEX event_session_plant ON events(session_id, orchid_id) WHERE session_id IS NOT NULL;
            ALTER TABLE events ADD COLUMN removed_at TEXT;
            UPDATE events SET recorded_at = '2024-02-29T13:59:59.9999999Z' WHERE id = 11;
            UPDATE events SET recorded_at = '2024-02-29T14:00:00.1234567Z',
                session_id = '65b1048ca69a4ce38b1385b5422cbcc0' WHERE id IN (21, 22);
            UPDATE events SET removed_at = '2025-01-03T11:04:59.7654321Z' WHERE id = 21;
            PRAGMA user_version = 11;
            """);
    }

    internal static void CreateUncheckedVersionTwelve(string path)
    {
        CreateVersionEleven(path, enforceKinds: false);
        Sql(path, """
            UPDATE events SET kind = 'Pest control', fertilizer = '' WHERE id IN (21, 22);
            PRAGMA user_version = 12;
            """);
    }

    internal static void AssertFamily(string path)
    {
        var store = new OrchidStore(path);
        var mother = new Orchid(5, "Vanda", "Blue pot", "Léa", 1250, "2019-03", Classification.Species);
        var child = new Orchid(17, "Vanda", Archive: new("Sold", "2024-03", "Fair"), Origin: new(9, 5, "2020"));
        Assert.Equal([child, mother], store.ListAll());
        Assert.Equal(mother, Assert.Single(store.List()));
        Assert.Equal("2024-03-12", Sql(path, "SELECT recorded_on FROM archives WHERE id = 8 AND restored_on IS NULL;"));
        Assert.Null(Sql(path, "PRAGMA foreign_key_check;"));
    }
}
