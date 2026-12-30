using Microsoft.Data.Sqlite;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;

namespace Orchideskit.Tests.Specs.Persistence;

public sealed class EventSessionMigrationSpecs : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("orchideskit-sessions-");
    private string Database => Path.Combine(_directory.FullName, "collection.db");

    [Theory]
    [InlineData(8, false)]
    [InlineData(9, false)]
    [InlineData(8, true)]
    [InlineData(9, true)]
    public void UpgradeOrRecoveryPreservesLegacyHistoryWithoutInferringSessions(int version, bool recover)
    {
        var source = recover ? Database + ".backup" : Database;
        CreateLegacyCollection(source, version);
        if (recover)
        {
            var original = File.ReadAllBytes(source);
            new OrchidStore(Database).Recover(source);
            Assert.Equal(original, File.ReadAllBytes(source));
        }

        var store = new OrchidStore(Database);
        Assert.Equal(13L, Sql(Database, "PRAGMA user_version;"));
        Orchid[] family =
        [
            new(17, "Vanda Blue", Origin: new(9, 5, "2023")),
            new(5, "Vanda Blue", "Chipped pot", "Léa", 1250, "2022-03", Classification.Species,
                new("Sold", "2024-02", "Fair"))
        ];
        Assert.Equal(family, store.ListAll());
        Assert.Equal("2024-02-29", Sql(Database, "SELECT recorded_on FROM archives WHERE id = 8;"));
        Assert.Equal([new HistoryEntry(null, "Archived: Sold", "2024-02", "Fair"),
            new(9, "Division", "2023", "Split")], store.History(5));
        var feeding = new HistoryEntry(21, "Fertilizing", null, "Weekly", "Mix");
        Assert.Equal(feeding, Assert.Single(store.History(17)));
        var legacy = ReadSessions(Database);
        Assert.Equal([9L, 21L], legacy.Select(row => row.EventId));
        Assert.All(legacy, row =>
        {
            Assert.Null(row.SessionId);
            Assert.Equal(version == 8 ? null : "2024-02-29T14:00:00.1234567Z", row.RecordedAt);
        });

        var reopened = new OrchidStore(Database);
        var corrected = feeding with { Note = "Monthly" };
        Assert.Equal(21L, reopened.SaveEvent(17, corrected));
        var id = reopened.SaveEvent(17, new(null, "Bloom", "2024-02-14", "Pink"));
        var latest = new OrchidStore(Database);
        Assert.Equal(family, latest.ListAll());
        Assert.Equal([new HistoryEntry(id, "Bloom", "2024-02-14", "Pink"), corrected], latest.History(17));
        var rows = ReadSessions(Database);
        Assert.Equal(legacy, rows.Take(2));
        var added = Assert.Single(rows.Skip(2));
        Assert.Equal(id, added.EventId);
        AssertSession([added], 17);
    }

    [Theory]
    [InlineData(8)]
    [InlineData(9)]
    public void IndexConflictRollsBackEveryPendingStepIncludingTheVersion(int version)
    {
        CreateLegacyCollection(Database, version);
        // Fail after adding the session column. The v8 upgrade also has a recording-time step to undo.
        Sql(Database, "CREATE INDEX event_session_plant ON events(kind);");
        var before = File.ReadAllBytes(Database);
        Assert.Throws<SqliteException>(() => new OrchidStore(Database));
        Assert.Equal(before, File.ReadAllBytes(Database));
        Assert.Equal((long)version, Sql(Database, "PRAGMA user_version;"));
        Assert.Equal(0L, Sql(Database, "SELECT count(*) FROM pragma_table_info('events') WHERE name = 'session_id';"));
        Assert.Equal(version == 8 ? 0L : 1L,
            Sql(Database, "SELECT count(*) FROM pragma_table_info('events') WHERE name = 'recorded_at';"));
        Assert.Equal(9L, Sql(Database, "SELECT division_id FROM orchids WHERE id = 17;"));
        Assert.Equal("Weekly", Sql(Database, "SELECT note FROM events WHERE id = 21;"));
    }

    [Fact]
    public void NewerCollectionCannotBeOpenedOrImportedOverExistingPlants()
    {
        var newer = Database + ".newer";
        CreateLegacyCollection(newer, 9);
        Sql(newer, "PRAGMA user_version = 14;");
        var original = File.ReadAllBytes(newer);
        var live = new OrchidStore(Database);
        var plant = live.Add("Keep me");

        Assert.Throws<IOException>(() => new OrchidStore(newer));
        Assert.Throws<IOException>(() => live.Recover(newer, replace: true));
        Assert.Equal(original, File.ReadAllBytes(newer));
        Assert.Equal(plant, Assert.Single(new OrchidStore(Database).ListAll()));
        Assert.Empty(_directory.GetDirectories());
    }

    [Fact]
    public void TheSamePlantCannotReceiveTwoEntriesInOneSession()
    {
        var store = new OrchidStore(Database);
        var plant = store.Add("Vanda");
        var draft = new HistoryEntry(null, "Bloom", "2024", "Spike");
        var id = store.SaveEvent(plant.Id, draft);
        Assert.NotNull(id);
        Assert.Equal(13L, Sql(Database, "PRAGMA user_version;"));
        AssertSession(ReadSessions(Database), plant.Id);

        var duplicate = Assert.Throws<SqliteException>(() => Sql(Database, """
            INSERT INTO events (orchid_id, kind, event_date, note, fertilizer, recorded_at, session_id)
            SELECT orchid_id, kind, event_date, note, fertilizer, recorded_at, session_id FROM events;
            """));
        Assert.Equal(19, duplicate.SqliteErrorCode); // SQLITE_CONSTRAINT
        Assert.Equal(draft with { EventId = id }, Assert.Single(new OrchidStore(Database).History(plant.Id)));
    }

    [Fact]
    public void FreshSingleSavesGetSeparateSessionsThatSurviveEditingAndAddingAChild()
    {
        var store = new OrchidStore(Database);
        var mother = store.Add("Vanda");
        var draft = new HistoryEntry(null, "Division", "2022", "Split");
        var first = store.SaveEvent(mother.Id, draft);
        var second = store.SaveEvent(mother.Id, draft);
        Assert.Equal(13L, Sql(Database, "PRAGMA user_version;"));
        var rows = ReadSessions(Database);
        Assert.Equal([first, second], rows.Select(row => (long?)row.EventId));
        AssertSession([rows[0]], mother.Id);
        AssertSession([rows[1]], mother.Id);
        Assert.NotEqual(rows[0].SessionId, rows[1].SessionId);

        var correction = draft with { EventId = first, Date = "2022-04" };
        Assert.Equal(first, store.SaveEvent(mother.Id, correction, "Child"));
        var reopened = new OrchidStore(Database);
        Assert.Equal(new DivisionOrigin(rows[0].EventId, mother.Id, "2022-04"), reopened.List()[0].Origin);
        Assert.Equal(rows, ReadSessions(Database));
    }

    [Theory]
    [InlineData("UPDATE events SET session_id = 'bad';")]
    [InlineData("UPDATE events SET session_id = '00000000000000000000000000000000';")]
    [InlineData("UPDATE events SET recorded_at = NULL WHERE id = 9;")]
    [InlineData("UPDATE events SET recorded_at = '2024-02-29T14:00:00.1234568Z' WHERE id = 9;")]
    [InlineData("DROP INDEX event_session_plant; UPDATE events SET orchid_id = 5 WHERE id = 21;")]
    public void RecoveryAcceptsACorrectedSessionButRejectsADamagedCopyBeforeReplacement(string damage)
    {
        var backup = Database + ".backup";
        CreateLegacyCollection(backup, 9);
        Sql(backup, """
            UPDATE orchids SET division_id = NULL WHERE id = 17;
            ALTER TABLE events ADD COLUMN session_id TEXT;
            CREATE UNIQUE INDEX event_session_plant ON events(session_id, orchid_id) WHERE session_id IS NOT NULL;
            UPDATE events SET session_id = '15bf8bca7ca449a9a57572c66bca4eb2';
            PRAGMA user_version = 10;
            """);
        // The valid version has different event details, as it could after an individual correction.
        var live = new OrchidStore(Database);
        live.Recover(backup);
        Assert.Equal(ReadSessions(backup), ReadSessions(Database));
        var original = live.Add("Keep this orchid");
        var before = File.ReadAllBytes(Database);

        Sql(backup, damage);
        var damaged = File.ReadAllBytes(backup);
        Assert.Throws<IOException>(() => live.Recover(backup, replace: true));
        Assert.Equal(damaged, File.ReadAllBytes(backup));
        Assert.Equal(before, File.ReadAllBytes(Database));
        Assert.Contains(original, new OrchidStore(Database).ListAll());
        Assert.Empty(_directory.GetDirectories());
    }

    private static void CreateLegacyCollection(string path, int version)
    {
        Sql(path, """
            CREATE TABLE orchids (id INTEGER PRIMARY KEY, name TEXT NOT NULL, notes TEXT DEFAULT '',
                seller TEXT DEFAULT '', purchase_price_cents INTEGER, acquisition_date TEXT, classification INTEGER DEFAULT 0,
                division_id INTEGER REFERENCES events(id));
            CREATE TABLE events (id INTEGER PRIMARY KEY, orchid_id INTEGER REFERENCES orchids(id), kind TEXT,
                event_date TEXT, note TEXT, fertilizer TEXT);
            CREATE TABLE archives (id INTEGER PRIMARY KEY, orchid_id INTEGER REFERENCES orchids(id), reason TEXT,
                event_date TEXT, note TEXT, recorded_on TEXT, restored_on TEXT);
            INSERT INTO orchids VALUES (5, 'Vanda Blue', 'Chipped pot', 'Léa', 1250, '2022-03', 1, NULL);
            INSERT INTO events VALUES (9, 5, 'Division', '2023', 'Split', '');
            INSERT INTO orchids VALUES (17, 'Vanda Blue', '', '', NULL, NULL, 0, 9);
            INSERT INTO events VALUES (21, 17, 'Fertilizing', NULL, 'Weekly', 'Mix');
            INSERT INTO archives VALUES (8, 5, 'Sold', '2024-02', 'Fair', '2024-02-29', NULL);
            PRAGMA user_version = 8;
            """);
        if (version == 9)
            Sql(path, """
                ALTER TABLE events ADD COLUMN recorded_at TEXT;
                UPDATE events SET recorded_at = '2024-02-29T14:00:00.1234567Z';
                PRAGMA user_version = 9;
                """);
    }

    public void Dispose() => _directory.Delete(recursive: true);
}
