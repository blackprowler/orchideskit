using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PestControlData;

namespace Orchideskit.Tests.Specs.Persistence;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class PestControlRecoverySpecs : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("orchideskit-pest-recovery-");
    private string Database => Path.Combine(_directory.FullName, "collection.db");
    private string Backup => Path.Combine(_directory.FullName, "saved.db");

    [Theory]
    [InlineData("UPDATE events SET kind = 'Pest control' WHERE id = 11;")]
    [InlineData("UPDATE events SET kind = 'Pest control', fertilizer = '' WHERE id = 21;")]
    [InlineData("UPDATE events SET kind = 'Watering' WHERE id = 12;")]
    [InlineData("ALTER TABLE events ADD COLUMN unexpected TEXT DEFAULT 'do not discard';")]
    [InlineData("""
        ALTER TABLE events RENAME COLUMN removed_at TO original;
        ALTER TABLE events ADD COLUMN removed_at BLOB;
        UPDATE events SET removed_at = original;
        ALTER TABLE events DROP COLUMN original;
        """)]
    [InlineData("""
        UPDATE orchids SET division_id = NULL;
        ALTER TABLE events RENAME COLUMN removed_at TO original;
        ALTER TABLE events ADD COLUMN removed_at TEXT NOT NULL DEFAULT '2025-01-03T11:04:59.7654321Z';
        ALTER TABLE events DROP COLUMN original;
        """)]
    [InlineData("""
        CREATE TABLE saved_rows AS SELECT * FROM events;
        UPDATE orchids SET division_id = NULL;
        DROP TABLE events;
        CREATE TABLE events (id INTEGER UNIQUE, orchid_id INTEGER NOT NULL REFERENCES orchids(id),
            kind TEXT, event_date TEXT, note TEXT NOT NULL, fertilizer TEXT NOT NULL,
            recorded_at TEXT, session_id TEXT, removed_at TEXT);
        INSERT INTO events SELECT * FROM saved_rows;
        DROP TABLE saved_rows;
        UPDATE orchids SET division_id = 9 WHERE id = 17;
        """)]
    public void VersionElevenRejectsIllegalKindsAndMalformedColumnsBeforeTheRebuildCanHideThem(string damage)
    {
        CreateVersionEleven(Backup, enforceKinds: false);
        var live = ImportValidBackup();
        Sql(Backup, damage);
        AssertRefusedBeforeReplacement(live);
    }

    [Theory]
    [InlineData("UPDATE events SET kind = 'Watering' WHERE id = 22;")]
    [InlineData("UPDATE events SET kind = 'Pest Control' WHERE id = 21;")]
    [InlineData("UPDATE events SET kind = NULL WHERE id = 21;")]
    [InlineData("UPDATE events SET fertilizer = 'Grow' WHERE id = 22;")]
    [InlineData("UPDATE events SET fertilizer = 'Grow' WHERE id = 21;")]
    public void VersionTwelveWithoutChecksMustStillValidateActiveAndRemovedEntriesBeforeReplacement(string damage)
    {
        var clean = Path.Combine(_directory.FullName, "clean.db");
        CreateUncheckedVersionTwelve(clean);
        var original = File.ReadAllBytes(clean);
        File.Copy(clean, Backup);
        Sql(Backup, damage);
        var live = new OrchidStore(Database);
        var kept = live.Add("Keep me");
        Assert.NotNull(live.SaveEvent(kept.Id, new(null, "Bloom", "2024-01", "Before recovery")));
        var previous = ReadEvents(Database);
        AssertRefusedBeforeReplacement(live);

        // Rejecting every v12 file would also reject the damaged copy. Its clean twin must replace safely.
        var (plants, safety) = live.Recover(clean, replace: true);
        Assert.NotNull(safety);
        var saved = PortableBackupDriver.ExtractDatabase(safety);
        Assert.Equal(kept, Assert.Single(new OrchidStore(saved).ListAll()));
        Assert.Equal(previous, ReadEvents(saved));
        Assert.Equal(original, File.ReadAllBytes(clean));
        AssertFamily(Database);
        Assert.Equal(live.ListAll(), plants);
        var rows = ReadEvents(Database);
        Assert.Equal(ReadEvents(clean), rows);
        var active = Assert.Single(rows, row => row.Entry.Kind == "Pest control" && row.RemovedAt is null);
        Assert.Contains(active.Entry, live.History(active.OrchidId));
        var removed = Assert.Single(rows, row => row.RemovedAt is not null);
        Assert.Equal("Pest control", removed.Entry.Kind);
        Assert.DoesNotContain(removed.Entry, live.History(removed.OrchidId));
    }

    [Fact]
    public void ANewerCollectionWithRecognizablePestControlEntriesCannotBeOpenedOrImported()
    {
        CreateUncheckedVersionTwelve(Backup);
        Sql(Backup, "PRAGMA user_version = 14;");
        var original = File.ReadAllBytes(Backup);
        Assert.Throws<IOException>(() => new OrchidStore(Backup));
        Assert.Equal(original, File.ReadAllBytes(Backup));
        var live = new OrchidStore(Database);
        live.Add("Keep me");
        AssertRefusedBeforeReplacement(live);
    }

    [Fact]
    public Task TwoPestControlSavesKeepTheirMembersThroughRemovalRecoveryRestorationAndUndo() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var store = app.OpenStore();
            var mother = app.VisibleOrchids[0];
            var other = app.VisibleOrchids[1];
            var division = store.SaveEvent(mother.Id, new(null, "Division", "2022", "Split"), "Vanda");
            var child = Assert.Single(store.List(), plant => plant.Origin is not null);
            Assert.Equal(division, child.Origin!.EventId);
            Assert.True(store.Archive(child.Id, "Sold", "2023", "Fair"));
            var family = store.ListAll();
            var pest = new HistoryEntry(null, "Pest control", "2024-02", "Checked leaves");
            await app.ReopenAsync();
            await app.RecordSessionAsync(pest, mother, other);
            await app.ReopenAsync();
            await app.RecordSessionAsync(pest, mother, other);
            var sessions = ReadSessions(app.DatabasePath);
            AssertSession(sessions[1..3], mother.Id, other.Id);
            AssertSession(sessions[3..], mother.Id, other.Id);
            Assert.NotEqual(sessions[1].SessionId, sessions[3].SessionId);
            var first = Assert.Single(sessions[1..3], row => row.OrchidId == mother.Id).EventId;
            var second = Assert.Single(sessions[3..], row => row.OrchidId == mother.Id).EventId;
            var target = await RemoveEarlierEntryAsync(app, mother, pest with { EventId = first });
            var expected = ReadEvents(app.DatabasePath);
            store.Backup(Backup);
            var original = File.ReadAllBytes(Backup);
            Assert.Equal(13L, Sql(Backup, "PRAGMA user_version;"));
            Assert.Equal(expected, ReadEvents(Backup));

            await RestoreEntryAsync(app, mother, target);
            Assert.Equal(first, store.SaveEvent(mother.Id, target.Entry with { Note = "Later" }));
            var later = ReadEvents(app.DatabasePath);
            var (plants, safety) = store.Recover(Backup, replace: true);
            Assert.Equal(family, plants);
            Assert.NotNull(safety);
            Assert.Equal(later, ReadEvents(PortableBackupDriver.ExtractDatabase(safety)));
            Assert.Equal(original, File.ReadAllBytes(Backup));
            await app.ReopenAsync();
            Assert.Equal(expected, ReadEvents(app.DatabasePath));
            Assert.Equal(family, app.OpenStore().ListAll());
            await app.OpenActivityAsync();
            await RestoreEntryAsync(app, mother, target);
            await app.ReopenAsync();
            Assert.Equal(sessions, ReadSessions(app.DatabasePath));
            Assert.Equal(expected.Select(row => row with { RemovedAt = null }), ReadEvents(app.DatabasePath));
            long?[] expectedIds = [second, first, division];
            Assert.Equal(expectedIds, app.OpenStore().History(mother.Id).Select(entry => entry.EventId));
            store.Recover(safety, replace: true);
            await app.ReopenAsync();
            Assert.Equal(family, app.OpenStore().ListAll());
            Assert.Equal(later, ReadEvents(app.DatabasePath));
        }, "Vanda", "Vanda");

    private static async Task<StoredEvent> RemoveEarlierEntryAsync(CollectionAppDriver app, Orchid mother, HistoryEntry entry)
    {
        var target = Assert.Single(ReadEvents(app.DatabasePath), row => row.Entry == entry);
        Assert.Equal(mother.Id, target.OrchidId);
        Assert.Null(target.RemovedAt);
        await app.OpenActivityAsync();
        app.AssertCollapsedGroup(1, entry.Kind, 2);
        app.ExpandActivityGroup(1);
        app.SelectActivityMember(1, mother);
        app.PreviewRemoval(mother, entry);
        await app.ConfirmEventChangeAsync();
        var removed = Assert.Single(ReadEvents(app.DatabasePath), row => row.RemovedAt is not null);
        Assert.Equal(target, removed with { RemovedAt = null });
        return target;
    }

    private static async Task RestoreEntryAsync(CollectionAppDriver app, Orchid mother, StoredEvent target)
    {
        await app.OpenRecentlyRemovedAsync();
        Assert.Equal(1, app.RemovedCount);
        app.SelectRemovedEntry(0, mother, target.Entry);
        app.PreviewRestoration(mother, target.Entry);
        await app.ConfirmEventChangeAsync();
        var rows = ReadEvents(app.DatabasePath);
        Assert.All(rows, row => Assert.Null(row.RemovedAt));
        Assert.Contains(target, rows);
    }

    private OrchidStore ImportValidBackup()
    {
        var original = File.ReadAllBytes(Backup);
        var live = new OrchidStore(Database);
        live.Recover(Backup);
        Assert.Equal(original, File.ReadAllBytes(Backup));
        AssertFamily(Database);
        Assert.Equal(ReadEvents(Backup), ReadEvents(Database));
        live.Add("Keep me");
        return live;
    }

    private void AssertRefusedBeforeReplacement(OrchidStore live)
    {
        var original = File.ReadAllBytes(Backup);
        var before = File.ReadAllBytes(Database);
        Assert.Throws<IOException>(() => live.Recover(Backup, replace: true));
        Assert.Equal(original, File.ReadAllBytes(Backup));
        Assert.Equal(before, File.ReadAllBytes(Database));
        Assert.Empty(_directory.GetDirectories());
    }

    public void Dispose() => _directory.Delete(recursive: true);
}
