using Microsoft.Data.Sqlite;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PestControlData;

namespace Orchideskit.Tests.Specs.Persistence;

public sealed class PestControlMigrationSpecs : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("orchideskit-pest-migration-");
    private string Database => Path.Combine(_directory.FullName, "collection.db");

    private const string InsertPestControl = """
        INSERT INTO events (orchid_id, kind, event_date, note, fertilizer)
        VALUES (5, 'Pest control', '2024-03', 'Checked leaves', '');
        """;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UpgradeOrRecoveryWidensTheRealVersionElevenConstraintWithoutChangingAnySavedFact(bool recover)
    {
        var source = recover ? Database + ".backup" : Database;
        CreateVersionEleven(source);
        AssertCheckViolation(source, InsertPestControl);
        var original = File.ReadAllBytes(source);
        var expected = ReadEvents(source);

        if (recover)
            new OrchidStore(Database).Recover(source);
        else
            _ = new OrchidStore(Database);

        Assert.Equal(expected, ReadEvents(Database));
        AssertVersionThirteen();
        AssertFamily(Database);
        var reopened = new OrchidStore(Database);
        Assert.Equal([expected[1].Entry, expected[5].Entry, expected[0].Entry, expected[2].Entry], reopened.History(5));
        Assert.Equal([new HistoryEntry(null, "Archived: Sold", "2024-03", "Fair"), expected[3].Entry], reopened.History(17));
        Assert.Equal(expected[4], Assert.Single(ReadEvents(Database), row => row.RemovedAt is not null));

        var pest = new HistoryEntry(null, "Pest control", "2024-03", "Checked leaves");
        Assert.Equal(23L, reopened.SaveEvent(5, pest));
        AssertFamily(Database);
        var rows = ReadEvents(Database);
        Assert.Equal(expected, rows.Take(expected.Length));
        var added = Assert.Single(rows.Skip(expected.Length));
        Assert.Equal(pest with { EventId = 23 }, added.Entry);
        Assert.Null(added.RemovedAt);
        AssertSession([ReadSessions(Database)[^1]], 5);
        if (recover)
            Assert.Equal(original, File.ReadAllBytes(source));
    }

    [Fact]
    public void ABackupWithReorderedTimestampColumnsKeepsRecordingAndRemovalSeparate()
    {
        var source = Database + ".backup";
        CreateVersionEleven(source);
        var expected = ReadEvents(source);
        // Exchange the physical positions while keeping the same values under each column name.
        Sql(source, """
            ALTER TABLE events RENAME COLUMN recorded_at TO old_recording;
            ALTER TABLE events RENAME COLUMN removed_at TO recorded_at;
            ALTER TABLE events RENAME COLUMN old_recording TO removed_at;
            UPDATE events SET recorded_at = removed_at, removed_at = recorded_at;
            """);
        Assert.Equal(expected, ReadEvents(source));
        var original = File.ReadAllBytes(source);
        new OrchidStore(Database).Recover(source);
        Assert.Equal(original, File.ReadAllBytes(source));
        Assert.Equal(expected, ReadEvents(Database));
        AssertVersionThirteen();
        AssertFamily(Database);
    }

    [Fact]
    public void FreshSqliteConstraintAcceptsPestControlButRejectsUnknownKindsAndMisplacedFertilizer()
    {
        var store = new OrchidStore(Database);
        Sql(Database, "INSERT INTO orchids (id, name) VALUES (5, 'Vanda');");
        Sql(Database, InsertPestControl);
        AssertVersionThirteen();
        AssertCheckViolation(Database, "UPDATE events SET kind = 'Watering';");
        AssertCheckViolation(Database, "UPDATE events SET fertilizer = 'Grow';");
        Assert.Equal(new HistoryEntry(1, "Pest control", "2024-03", "Checked leaves"), Assert.Single(store.History(5)));
    }

    [Fact]
    public void MigratedSqliteStillRejectsUnknownKindsMisplacedFertilizerAndDuplicateRecipientsIncludingRemovedOnes()
    {
        CreateVersionEleven(Database);
        _ = new OrchidStore(Database);
        Sql(Database, InsertPestControl);
        var before = ReadEvents(Database);
        AssertCheckViolation(Database, "UPDATE events SET kind = 'Watering' WHERE id = 23;");
        AssertCheckViolation(Database, "UPDATE events SET fertilizer = 'Grow' WHERE id = 23;");
        var duplicate = Assert.Throws<SqliteException>(() => Sql(Database, """
            INSERT INTO events (orchid_id, kind, note, fertilizer, recorded_at, session_id)
            SELECT orchid_id, 'Pest control', 'Duplicate', '', recorded_at, session_id FROM events WHERE id = 21;
            """));
        Assert.Equal(2067, duplicate.SqliteExtendedErrorCode); // SQLITE_CONSTRAINT_UNIQUE
        Assert.Equal(before, ReadEvents(Database));
    }

    [Fact]
    public void PestControlCannotReplaceAnArchivedChildsDivisionOrCarryChildrenOrFertilizer()
    {
        CreateVersionEleven(Database);
        var store = new OrchidStore(Database);
        var pest = new HistoryEntry(null, "Pest control", null, "");
        var before = ReadEvents(Database);
        Assert.Null(store.SaveEvent(5, pest with { EventId = 9 }));
        Assert.Throws<ArgumentException>(() => store.SaveEvent(5, pest, "Child"));
        Assert.Throws<ArgumentException>(() => store.SaveEvent(5, pest with { Fertilizer = "Grow" }));
        Assert.Throws<ArgumentException>(() => store.SaveEvent(5, pest with { Kind = "Watering" }));
        Assert.Equal(before, ReadEvents(Database));
        AssertFamily(Database);
    }

    [Theory]
    [InlineData(8)]
    [InlineData(11)]
    public void FailureRecreatingThePlantIndexRestoresTheWholeFileUntilTheConflictIsRemoved(int version)
    {
        if (version == 8)
            CreateVersionEight(Database);
        else
            CreateVersionEleven(Database);
        // An index on a different table survives dropping events and blocks the final index build.
        Sql(Database, "DROP INDEX plant_events; CREATE INDEX plant_events ON orchids(name);");
        var original = File.ReadAllBytes(Database);
        var failure = Assert.Throws<SqliteException>(() => new OrchidStore(Database));
        Assert.Contains("plant_events", failure.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(original, File.ReadAllBytes(Database));
        Assert.Equal((long)version, Sql(Database, "PRAGMA user_version;"));
        AssertCheckViolation(Database, InsertPestControl);
        Assert.Equal(9L, Sql(Database, "SELECT division_id FROM orchids WHERE id = 17;"));

        Sql(Database, "DROP INDEX plant_events; CREATE INDEX plant_events ON events(orchid_id, event_date);");
        var store = new OrchidStore(Database);
        AssertVersionThirteen();
        AssertFamily(Database);
        Assert.Equal(23L, store.SaveEvent(5, new(null, "Pest control", "2024", "Retry")));
        var latest = new OrchidStore(Database);
        Assert.Equal(new HistoryEntry(23, "Pest control", "2024", "Retry"), Assert.Single(latest.History(5),
            entry => entry.Kind == "Pest control"));
        var rows = ReadEvents(Database);
        if (version == 8)
            Assert.All(rows, row => Assert.Null(row.RemovedAt));
        else
            Assert.Equal(21L, Assert.Single(rows, row => row.RemovedAt is not null).Entry.EventId);
    }

    [Theory]
    [InlineData("ALTER TABLE events ADD COLUMN unexpected TEXT DEFAULT 'do not discard';")]
    [InlineData("UPDATE events SET kind = 'Watering' WHERE id = 11;")]
    [InlineData("UPDATE events SET kind = 'Pest control', fertilizer = '' WHERE id = 21;")]
    [InlineData("UPDATE orchids SET division_id = 11 WHERE id = 17;")]
    [InlineData("UPDATE events SET removed_at = '2025-01-03T11:04:59.7654321Z' WHERE id = 9;")]
    [InlineData("PRAGMA foreign_keys = OFF; UPDATE events SET orchid_id = 999 WHERE id = 11;")]
    public void ARebuildCannotSilentlyRepairOrDiscardInvalidVersionElevenData(string damage)
    {
        CreateVersionEleven(Database, enforceKinds: false);
        Sql(Database, damage);
        var original = File.ReadAllBytes(Database);
        var error = Record.Exception(() => new OrchidStore(Database));
        Assert.True(error is IOException or SqliteException, $"Expected a rejected upgrade, got {error}.");
        Assert.Equal(original, File.ReadAllBytes(Database));
        Assert.Equal(11L, Sql(Database, "PRAGMA user_version;"));
    }

    private static void AssertCheckViolation(string path, string sql)
    {
        var failure = Assert.Throws<SqliteException>(() => Sql(path, sql));
        Assert.Equal(275, failure.SqliteExtendedErrorCode); // SQLITE_CONSTRAINT_CHECK
    }

    private void AssertVersionThirteen()
    {
        Assert.Equal(13L, Sql(Database, "PRAGMA user_version;"));
        Assert.Equal(9L, Sql(Database, "SELECT count(*) FROM pragma_table_xinfo('events');"));
        Assert.Equal("orchid_id,event_date", Sql(Database, """
            SELECT group_concat(name) FROM (SELECT name FROM pragma_index_info('plant_events') ORDER BY seqno);
            """));
        Assert.Equal("session_id,orchid_id", Sql(Database, """
            SELECT group_concat(name) FROM (SELECT name FROM pragma_index_info('event_session_plant') ORDER BY seqno);
            """));
        Assert.Equal(1L, Sql(Database, """
            SELECT count(*) FROM pragma_index_list('events')
            WHERE name = 'event_session_plant' AND "unique" = 1 AND partial = 1;
            """));
        Assert.Equal(1L, Sql(Database, """
            SELECT count(*) FROM pragma_foreign_key_list('events')
            WHERE "from" = 'orchid_id' AND "table" = 'orchids' AND "to" = 'id';
            """));
        Assert.Equal(1L, Sql(Database, """
            SELECT count(*) FROM pragma_foreign_key_list('orchids')
            WHERE "from" = 'division_id' AND "table" = 'events' AND "to" = 'id';
            """));
        Assert.Null(Sql(Database, "PRAGMA foreign_key_check;"));
    }

    public void Dispose() => _directory.Delete(recursive: true);
}
