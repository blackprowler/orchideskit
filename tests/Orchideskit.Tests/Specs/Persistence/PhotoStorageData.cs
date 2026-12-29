using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PestControlData;

namespace Orchideskit.Tests.Specs.Persistence;

internal static class PhotoStorageData
{
    // Keep the historical six-kind constraint and incoming division reference independent of the current store.
    internal static void CreateVersionTwelve(string path)
    {
        CreateVersionEleven(path);
        Sql(path, """
            PRAGMA foreign_keys = OFF;
            CREATE TABLE replacement (
                id INTEGER PRIMARY KEY, orchid_id INTEGER NOT NULL REFERENCES orchids(id),
                kind TEXT NOT NULL CHECK (kind IN ('Bloom', 'Repotting', 'Division', 'General note', 'Fertilizing', 'Pest control')),
                event_date TEXT, note TEXT NOT NULL,
                fertilizer TEXT NOT NULL CHECK (kind = 'Fertilizing' OR fertilizer = ''),
                recorded_at TEXT, session_id TEXT, removed_at TEXT
            );
            INSERT INTO replacement SELECT * FROM events;
            DROP TABLE events;
            ALTER TABLE replacement RENAME TO events;
            CREATE INDEX plant_events ON events(orchid_id, event_date);
            CREATE UNIQUE INDEX event_session_plant ON events(session_id, orchid_id) WHERE session_id IS NOT NULL;
            UPDATE events SET kind = 'Pest control', fertilizer = '', note = 'Checked leaves' WHERE id IN (21, 22);
            PRAGMA user_version = 12;
            """);
        Assert.Null(Sql(path, "PRAGMA foreign_key_check;"));
    }

    internal static void AssertEmptyAlbums(string path)
    {
        Assert.Equal(13L, Sql(path, "PRAGMA user_version;"));
        Assert.Equal(0L, Sql(path, "SELECT count(*) FROM photos;"));
    }

    internal static void AssertPreserved(string path, StoredEvent[] events)
    {
        AssertFamily(path);
        Assert.Equal(events, ReadEvents(path));
        var store = new OrchidStore(path);
        Assert.Equal([events[1].Entry, events[5].Entry, events[0].Entry, events[2].Entry], store.History(5));
        Assert.Equal([new HistoryEntry(null, "Archived: Sold", "2024-03", "Fair"), events[3].Entry], store.History(17));
        AssertEmptyAlbums(path);
    }

    internal static void AssertPhotoStorage(string path) =>
        Assert.Equal("photos", Sql(path, "SELECT name FROM sqlite_schema WHERE type = 'table' AND name = 'photos';"));
}
