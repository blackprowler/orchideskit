using Microsoft.Data.Sqlite;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;

namespace Orchideskit.Tests.Specs.Persistence;

public sealed class EventRemovalMigrationSpecs : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("orchideskit-removal-");
    private string Database => Path.Combine(_directory.FullName, "collection.db");

    private const string Recorded = "2024-02-29T14:00:00.1234567Z";
    private const string Session = "65b1048ca69a4ce38b1385b5422cbcc0";
    private const string Removed = "2025-01-03T11:04:59.7654321Z";

    private static Orchid[] Family =>
    [
        new(17, "Vanda", Archive: new("Sold", "2024-03", "Fair"), Origin: new(9, 5, "2023")),
        new(5, "Vanda", "Chipped pot", "Léa", 1250, "2022-03", Classification.Species)
    ];

    [Theory]
    [InlineData(8, false)]
    [InlineData(9, false)]
    [InlineData(10, false)]
    [InlineData(8, true)]
    [InlineData(9, true)]
    [InlineData(10, true)]
    public void UpgradeOrImportLeavesEveryOldEntryActiveAndPreservesOnlyKnownTimesAndGroups(int version, bool recover)
    {
        var source = recover ? Database + ".backup" : Database;
        CreateCollection(source, version);
        var original = File.ReadAllBytes(source);
        if (recover)
            new OrchidStore(Database).Recover(source);

        var store = new OrchidStore(Database);
        AssertSchema();
        AssertFamily(store);
        var expected = OriginalEvents(version);
        Assert.Equal(expected, ReadEvents(Database));
        Assert.Equal([new HistoryEntry(null, "Archived: Sold", "2024-03", "Fair"), expected[1].Entry],
            store.History(17));
        Assert.Equal([expected[2].Entry, expected[0].Entry], store.History(5));

        var reopened = new OrchidStore(Database);
        Assert.Equal(23L, reopened.SaveEvent(17, new(null, "Bloom", "2024-02-14", "Pink")));
        var latest = new OrchidStore(Database);
        AssertFamily(latest);
        var after = ReadEvents(Database);
        Assert.Equal(expected, after.Take(3));
        var added = Assert.Single(after.Skip(3));
        Assert.Null(added.RemovedAt);
        Assert.Equal(new HistoryEntry(23, "Bloom", "2024-02-14", "Pink"), added.Entry);
        Assert.Contains(added.Entry, latest.History(17));
        AssertSession([ReadSessions(Database)[^1]], 17);
        if (recover)
            Assert.Equal(original, File.ReadAllBytes(source));
    }

    [Fact]
    public void FreshCollectionStartsAtThirteenAndNewEntriesStayActiveAcrossReopen()
    {
        var store = new OrchidStore(Database);
        var plant = store.Add("Vanda");
        var draft = new HistoryEntry(null, "Bloom", null, "First spike");
        var id = store.SaveEvent(plant.Id, draft);
        AssertSchema();
        Assert.Null(Assert.Single(ReadEvents(Database)).RemovedAt);
        Assert.Equal(draft with { EventId = id }, Assert.Single(new OrchidStore(Database).History(plant.Id)));
    }

    [Theory]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    public void ConflictAtTheRemovalStepRollsBackAllPendingColumnsIndexesAndVersions(int version)
    {
        CreateCollection(Database, version);
        // Force the last ALTER to fail after any recording and session steps have run.
        Sql(Database, "ALTER TABLE events ADD COLUMN removed_at TEXT DEFAULT 'pre-existing';");
        var before = File.ReadAllBytes(Database);
        Assert.Throws<SqliteException>(() => new OrchidStore(Database));
        Assert.Equal(before, File.ReadAllBytes(Database));
        Assert.Equal((long)version, Sql(Database, "PRAGMA user_version;"));
        Assert.Equal(version == 10 ? 1L : 0L,
            Sql(Database, "SELECT count(*) FROM sqlite_schema WHERE name = 'event_session_plant';"));
        Assert.Equal(9L, Sql(Database, "SELECT division_id FROM orchids WHERE id = 17;"));
        Assert.Equal("pre-existing", Sql(Database, "SELECT removed_at FROM events WHERE id = 21;"));
    }

    [Fact]
    public void NewerVersionCannotBeOpenedOrImportedEvenWhenAllNineEventColumnsArePresent()
    {
        var source = Database + ".newer";
        CreateCollection(source, 11);
        Sql(source, "PRAGMA user_version = 14;");
        var original = File.ReadAllBytes(source);
        Assert.Throws<IOException>(() => new OrchidStore(source));
        Assert.Equal(original, File.ReadAllBytes(source));
        var live = new OrchidStore(Database);
        live.Add("Keep me");
        AssertRefusedWithoutReplacement(live, source);
    }

    [Fact]
    public void RecoveryAndItsSafetyCopyKeepDifferentRemovalStatesForTheSameIdsAfterRestart()
    {
        CreateCollection(Database, 11);
        var store = new OrchidStore(Database);
        var backup = Database + ".backup";
        store.Backup(backup);
        var expected = OriginalEvents(11);
        Assert.Equal(expected, ReadEvents(backup));
        var original = File.ReadAllBytes(backup);

        Sql(Database, """
            UPDATE events SET removed_at = NULL WHERE id = 21;
            UPDATE events SET removed_at = '2025-03-01T10:00:00.0000001Z', note = 'Later' WHERE id = 22;
            """);
        var later = ReadEvents(Database);
        var (plants, safety) = store.Recover(backup, replace: true);
        Assert.Equal(Family, plants);
        Assert.NotNull(safety);
        Assert.Equal(later, ReadEvents(Harness.PortableBackupDriver.ExtractDatabase(safety)));
        Assert.Equal(original, File.ReadAllBytes(backup));
        var reopened = new OrchidStore(Database);
        AssertFamily(reopened);
        Assert.Equal(expected, ReadEvents(Database));
        Assert.Equal(new HistoryEntry(null, "Archived: Sold", "2024-03", "Fair"), Assert.Single(reopened.History(17)));
        Assert.Equal([expected[2].Entry, expected[0].Entry], reopened.History(5));

        reopened.Recover(safety, replace: true);
        var undone = new OrchidStore(Database);
        AssertFamily(undone);
        Assert.Equal(later, ReadEvents(Database));
        Assert.Contains(expected[1].Entry, undone.History(17));
        Assert.Equal(expected[0].Entry, Assert.Single(undone.History(5)));
    }

    [Theory]
    [InlineData("ALTER TABLE events RENAME COLUMN removed_at TO unrelated;")]
    [InlineData("ALTER TABLE events ADD COLUMN unexpected TEXT;")]
    [InlineData("UPDATE events SET removed_at = '2025-02-29T11:04:59.7654321Z' WHERE id = 21;")]
    [InlineData("UPDATE events SET removed_at = '2025-01-03T11:04:59.7654321' WHERE id = 21;")]
    [InlineData("UPDATE events SET removed_at = '2025-01-03T11:04:59.7654321+01:00' WHERE id = 21;")]
    [InlineData("UPDATE events SET removed_at = CAST(removed_at AS BLOB) WHERE id = 21;")]
    [InlineData("UPDATE events SET removed_at = '2025-01-03T11:04:59.7654321Z' WHERE id = 9;")]
    [InlineData("UPDATE events SET recorded_at = '2024-02-29T14:00:00.1234568Z' WHERE id = 21;")]
    [InlineData("DROP INDEX event_session_plant; UPDATE events SET orchid_id = 5 WHERE id = 21;")]
    public void ValidBackupImportsButInvalidRemovalSchemaTimeLinkOrSessionStopsBeforeReplacement(string damage)
    {
        var backup = Database + ".backup";
        CreateCollection(backup, 11);
        var live = new OrchidStore(Database);
        live.Recover(backup);
        Assert.Equal(OriginalEvents(11), ReadEvents(Database));
        live.Add("Keep me");
        Sql(backup, damage);
        AssertRefusedWithoutReplacement(live, backup);
    }

    [Fact]
    public void InterruptedReplacementRollsBackTheOldCollectionAndTheSameBackupCanBeRetried()
    {
        var backup = Database + ".backup";
        CreateCollection(backup, 11);
        var live = new OrchidStore(Database);
        live.Recover(backup);
        var keep = live.Add("Survivor");
        var before = ReadEvents(Database);
        // The extra live index accepts the original data but prevents copying the second equal note.
        Sql(Database, "CREATE UNIQUE INDEX distinct_notes ON events(note);");
        Sql(backup, "UPDATE events SET note = 'Same' WHERE id IN (21, 22);");
        var original = File.ReadAllBytes(backup);
        Assert.Throws<SqliteException>(() => live.Recover(backup, replace: true));
        Assert.Equal(original, File.ReadAllBytes(backup));
        var reopened = new OrchidStore(Database);
        Assert.Equal(Family.Prepend(keep), reopened.ListAll());
        Assert.Equal(before, ReadEvents(Database));
        Sql(Database, "DROP INDEX distinct_notes;");
        reopened.Recover(backup, replace: true);
        AssertFamily(new OrchidStore(Database));
        Assert.Equal(ReadEvents(backup), ReadEvents(Database));
    }

    private void AssertSchema()
    {
        Assert.Equal(13L, Sql(Database, "PRAGMA user_version;"));
        Assert.Equal(1L, Sql(Database, """
            SELECT count(*) FROM pragma_table_info('events')
            WHERE name = 'removed_at' AND type = 'TEXT' AND "notnull" = 0;
            """));
    }

    private void AssertFamily(OrchidStore store)
    {
        Assert.Equal(Family, store.ListAll());
        Assert.Equal(Family[1], Assert.Single(store.List()));
        Assert.Equal("2024-03-12", Sql(Database, "SELECT recorded_on FROM archives WHERE id = 8;"));
    }

    private void AssertRefusedWithoutReplacement(OrchidStore live, string source)
    {
        var original = File.ReadAllBytes(source);
        var before = File.ReadAllBytes(Database);
        Assert.Throws<IOException>(() => live.Recover(source, replace: true));
        Assert.Equal(original, File.ReadAllBytes(source));
        Assert.Equal(before, File.ReadAllBytes(Database));
        Assert.Empty(_directory.GetDirectories());
    }

    private static StoredEvent[] OriginalEvents(int version)
    {
        var recorded = version >= 9 ? Recorded : null;
        var session = version >= 10 ? Session : null;
        return
        [
            new(5, new(9, "Division", "2023", "Split"), null, null, null),
            new(17, new(21, "Fertilizing", null, "Weekly", "Grow"), recorded, session, version == 11 ? Removed : null),
            new(5, new(22, "Fertilizing", "2024-02", "Monthly", "Mix"), recorded, session, null)
        ];
    }

    private static void CreateCollection(string path, int version)
    {
        Sql(path, """
            CREATE TABLE orchids (id INTEGER PRIMARY KEY, name TEXT NOT NULL, notes TEXT DEFAULT '',
                seller TEXT DEFAULT '', purchase_price_cents INTEGER, acquisition_date TEXT, classification INTEGER DEFAULT 0,
                division_id INTEGER REFERENCES events(id));
            CREATE TABLE events (id INTEGER PRIMARY KEY, orchid_id INTEGER REFERENCES orchids(id), kind TEXT,
                event_date TEXT, note TEXT, fertilizer TEXT);
            CREATE TABLE archives (id INTEGER PRIMARY KEY, orchid_id INTEGER REFERENCES orchids(id), reason TEXT,
                event_date TEXT, note TEXT, recorded_on TEXT, restored_on TEXT);
            INSERT INTO orchids VALUES (5, 'Vanda', 'Chipped pot', 'Léa', 1250, '2022-03', 1, NULL);
            INSERT INTO events VALUES (9, 5, 'Division', '2023', 'Split', '');
            INSERT INTO orchids VALUES (17, 'Vanda', '', '', NULL, NULL, 0, 9);
            INSERT INTO events VALUES (21, 17, 'Fertilizing', NULL, 'Weekly', 'Grow');
            INSERT INTO events VALUES (22, 5, 'Fertilizing', '2024-02', 'Monthly', 'Mix');
            INSERT INTO archives VALUES (8, 17, 'Sold', '2024-03', 'Fair', '2024-03-12', NULL);
            PRAGMA user_version = 8;
            """);
        if (version >= 9)
            Sql(path, """
                ALTER TABLE events ADD COLUMN recorded_at TEXT;
                UPDATE events SET recorded_at = '2024-02-29T14:00:00.1234567Z' WHERE id IN (21, 22);
                PRAGMA user_version = 9;
                """);
        if (version >= 10)
            Sql(path, """
                ALTER TABLE events ADD COLUMN session_id TEXT;
                CREATE UNIQUE INDEX event_session_plant ON events(session_id, orchid_id) WHERE session_id IS NOT NULL;
                UPDATE events SET session_id = '65b1048ca69a4ce38b1385b5422cbcc0' WHERE id IN (21, 22);
                PRAGMA user_version = 10;
                """);
        if (version >= 11)
            Sql(path, """
                ALTER TABLE events ADD COLUMN removed_at TEXT;
                UPDATE events SET removed_at = '2025-01-03T11:04:59.7654321Z' WHERE id = 21;
                PRAGMA user_version = 11;
                """);
    }

    public void Dispose() => _directory.Delete(recursive: true);
}
