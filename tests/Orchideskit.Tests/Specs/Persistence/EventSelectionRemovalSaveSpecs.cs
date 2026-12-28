using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;

namespace Orchideskit.Tests.Specs.Persistence;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class EventSelectionRemovalSaveSpecs
{
    private static readonly DateTime Recorded = new(2025, 6, 12, 14, 3, 28, DateTimeKind.Utc);
    private static HistoryEntry Feeding => new(null, "Fertilizing", "2024-02", "After watering", "Grow");
    private static HistoryEntry Bloom => new(null, "Bloom", "2024", "First spike");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task FailureOnTheSecondUpdateRollsBackBothEntriesAndTheSamePreviewCanBeRetriedOnce(bool restoring) =>
        CollectionAppDriver.RunWithSetupAsync(path => SeedPair(path, restoring), async app =>
        {
            var path = app.DatabasePath;
            var plants = app.OpenStore().ListAll();
            var before = await PreviewPairAsync(app, restoring, plants);
            Sql(path, """
                CREATE TRIGGER interrupt BEFORE UPDATE ON events
                WHEN (SELECT count(*) FROM writes) = 1
                BEGIN SELECT RAISE(ABORT, 'Second change interrupted'); END;
                """);
            await app.ExpectEventChangeFailureAsync("try again");
            AssertPairPreview(app, restoring, plants);
            AssertUnchanged(app, before, plants);

            Sql(path, "DROP TRIGGER interrupt;");
            var start = DateTime.UtcNow;
            await app.ConfirmEventChangeAsync(repeatDuringSave: true);
            var end = DateTime.UtcNow;
            await app.ReopenAsync();
            AssertCommittedOnce(app, before, plants, start, end);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ASilentlyIgnoredSecondUpdateCannotCommitTheFirstOrReportSuccess(bool restoring) =>
        CollectionAppDriver.RunWithSetupAsync(path => SeedPair(path, restoring), async app =>
        {
            var plants = app.OpenStore().ListAll();
            var before = await PreviewPairAsync(app, restoring, plants);
            Sql(app.DatabasePath, """
                CREATE TRIGGER skip_one BEFORE UPDATE ON events
                WHEN (SELECT count(*) FROM writes) = 1
                BEGIN SELECT RAISE(IGNORE); END;
                """);
            await app.ExpectEventChangeFailureAsync("no longer");
            await app.CancelEventChangeAsync(byKeyboard: false);
            await app.ReopenAsync();
            AssertUnchanged(app, before, plants);
        });

    [Theory]
    [InlineData(false, "DELETE FROM events WHERE id = 1;")]
    [InlineData(true, "DELETE FROM events WHERE id = 1;")]
    [InlineData(false, "UPDATE events SET orchid_id = 3 WHERE id = 1;")]
    [InlineData(true, "UPDATE events SET orchid_id = 3 WHERE id = 1;")]
    [InlineData(false, "UPDATE events SET note = 'Corrected later' WHERE id = 1;")]
    [InlineData(true, "UPDATE events SET note = 'Corrected later' WHERE id = 1;")]
    [InlineData(false, "UPDATE events SET removed_at = '2025-09-11T12:15:00.1234567Z' WHERE id = 1;")]
    [InlineData(true, "UPDATE events SET removed_at = NULL WHERE id = 1;")]
    [InlineData(true, "UPDATE events SET removed_at = '2025-09-10T12:15:00.1234568Z' WHERE id = 1;")]
    public Task AChangedReassignedOrMissingEntryInvalidatesTheEntirePreview(bool restoring, string change) =>
        CollectionAppDriver.RunWithSetupAsync(path => SeedPair(path, restoring), async app =>
        {
            var plants = app.OpenStore().ListAll();
            var before = await PreviewPairAsync(app, restoring, plants);
            Sql(app.DatabasePath, change);
            var changed = ReadEvents(app.DatabasePath);
            Assert.NotEqual(before, changed);
            Sql(app.DatabasePath, "DELETE FROM writes;");
            await app.ExpectEventChangeFailureAsync("no longer");
            await app.CancelEventChangeAsync(byKeyboard: false);
            await app.ReopenAsync();
            AssertUnchanged(app, changed, plants);
        });

    [Fact]
    public Task ChildrenLinkedAndArchivedAfterThePreviewProtectBothEntriesAtConfirmation() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var mother = Assert.Single(app.VisibleOrchids);
            var store = app.OpenStore();
            var division = new HistoryEntry(null, "Division", "2023", "Spring split");
            SeedSession(app.DatabasePath, Recorded, division, mother);
            SeedSession(app.DatabasePath, Recorded.AddMinutes(1), Feeding, mother);
            var before = ReadEvents(app.DatabasePath);
            await app.OpenActivityAsync();
            app.BeginActivitySelection();
            app.ToggleActivityCheck(0, mother);
            app.ToggleActivityCheck(1, mother);
            app.ReviewCheckedEntries(restoring: false);
            app.AssertSelectionPreview(false, (mother, Feeding), (mother, division));

            var target = before[0].Entry;
            Assert.Equal(target.EventId, store.SaveEvent(mother.Id, target, "Léa", "Léa"));
            foreach (var child in store.List().Where(p => p.Origin is not null))
                Assert.True(store.Archive(child.Id, "Sold", null, "Fair"));
            var plants = store.ListAll();
            var children = plants.Where(p => p.Origin is not null).ToArray();
            Assert.Equal(2, children.Length);
            TrackWrites(app.DatabasePath);
            await app.ExpectEventChangeFailureAsync("Neither entry was removed");
            app.AssertPairProtected(children);
            await app.CancelEventChangeAsync(byKeyboard: false);
            await app.ReopenAsync();
            AssertUnchanged(app, before, plants);
        }, "Mother");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ReloadAfterCommitReadsTheSavedSelectionWithoutResubmittingEitherEntry(bool restoring) =>
        CollectionAppDriver.RunWithSetupAsync(path => SeedPair(path, restoring), async app =>
        {
            var plants = app.OpenStore().ListAll();
            var before = await PreviewPairAsync(app, restoring, plants);
            var path = app.DatabasePath;
            var offline = path + ".saved";
            var start = DateTime.UtcNow;
            try
            {
                // Closing follows commit but precedes the first refresh.
                await app.ConfirmEventChangeAsync(onClosing: () =>
                {
                    File.Move(path, offline);
                    Directory.CreateDirectory(path);
                });
            }
            finally
            {
                if (File.Exists(offline))
                {
                    if (Directory.Exists(path))
                        Directory.Delete(path);
                    File.Move(offline, path);
                }
            }

            var end = DateTime.UtcNow;
            AssertCommittedOnce(app, before, plants, start, end);
            await app.ReloadAfterEventChangeAsync(restoring);
            if (restoring)
                app.AssertNothingRemoved();
            await app.ShowRecordedEventsAsync();
            Assert.Equal(restoring ? 2 : 1, app.ActivityCount);
            if (restoring)
                app.AssertCollapsedGroup(0, Feeding.Kind, 2);
            app.AssertActivityEntry(app.ActivityCount - 1, plants.Single(p => p.Id == before[2].OrchidId), Bloom);
            await app.ReopenAsync();
            AssertCommittedOnce(app, before, plants, start, end);
        });

    private static void SeedPair(string path, bool restoring)
    {
        var store = new OrchidStore(path);
        var first = store.Add("Vanda");
        var second = store.Add("Vanda");
        SeedSession(path, Recorded, Feeding, first, second);
        SeedSession(path, Recorded.AddMinutes(-1), Bloom, store.Add("Vanda"));
        Assert.True(store.Archive(second.Id, "Sold", "2025", "Fair"));
        if (restoring)
            Sql(path, "UPDATE events SET removed_at = '2025-09-10T12:15:00.1234567Z' WHERE id IN (1, 2);");
        TrackWrites(path);
    }

    private static void TrackWrites(string path) => Sql(path, """
        CREATE TABLE writes (event_id INTEGER);
        CREATE TRIGGER count_writes AFTER UPDATE ON events
        BEGIN INSERT INTO writes VALUES (NEW.id); END;
        """);

    private static async Task<StoredEvent[]> PreviewPairAsync(CollectionAppDriver app, bool restoring,
        IReadOnlyList<Orchid> plants)
    {
        var before = ReadEvents(app.DatabasePath);
        await app.OpenActivityAsync();
        if (restoring)
        {
            await app.OpenRecentlyRemovedAsync();
            app.BeginRemovedSelection();
            app.CheckRemovedEntry(0, plants.Single(p => p.Id == 2), Feeding);
            app.CheckRemovedEntry(1, plants.Single(p => p.Id == 1), Feeding);
        }
        else
        {
            app.BeginActivitySelection();
            app.CheckActivityGroup(0);
        }
        app.ReviewCheckedEntries(restoring);
        AssertPairPreview(app, restoring, plants);
        AssertUnchanged(app, before, plants);
        return before;
    }

    private static void AssertPairPreview(CollectionAppDriver app, bool restoring, IReadOnlyList<Orchid> plants) =>
        app.AssertSelectionPreview(restoring, (plants.Single(p => p.Id == 1), Feeding),
            (plants.Single(p => p.Id == 2), Feeding));

    private static void AssertUnchanged(CollectionAppDriver app, StoredEvent[] expected, IReadOnlyList<Orchid> plants)
    {
        Assert.Equal(0L, Sql(app.DatabasePath, "SELECT count(*) FROM writes;"));
        Assert.Equal(expected, ReadEvents(app.DatabasePath));
        Assert.Equal(plants, app.OpenStore().ListAll());
    }

    private static void AssertCommittedOnce(CollectionAppDriver app, StoredEvent[] before, IReadOnlyList<Orchid> plants,
        DateTime start, DateTime end)
    {
        var restoring = before[0].RemovedAt is not null;
        var path = app.DatabasePath;
        Assert.Equal(2L, Sql(path, "SELECT count(*) FROM writes;"));
        Assert.Equal(2L, Sql(path, "SELECT count(DISTINCT event_id) FROM writes WHERE event_id IN (1, 2);"));
        var after = ReadEvents(path);
        for (var i = 0; i < 2; i++)
        {
            if (restoring)
                Assert.Null(after[i].RemovedAt);
            else
                AssertRemovalTime(after[i].RemovedAt, start, end);
        }
        Assert.Equal([before[0] with { RemovedAt = after[0].RemovedAt },
            before[1] with { RemovedAt = after[1].RemovedAt }, before[2]], after);
        Assert.Equal(plants, app.OpenStore().ListAll());
    }
}
