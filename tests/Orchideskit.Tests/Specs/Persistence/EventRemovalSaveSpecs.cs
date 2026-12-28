using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;

namespace Orchideskit.Tests.Specs.Persistence;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class EventRemovalSaveSpecs
{
    private static readonly DateTime Recorded = new DateTime(2025, 6, 12, 14, 3, 28, DateTimeKind.Utc).AddTicks(1234567);
    private static HistoryEntry Feeding => new(null, "Fertilizing", "2024-02", "After watering", "Grow");
    private static HistoryEntry Division => new(null, "Division", "2023", "Spring split");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task InterruptedWriteKeepsThePreviewAndRetryWithRepeatedSubmissionCommitsOnce(bool restoring) =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var before = await PreviewChangeAsync(app, restoring);
            Sql(app.DatabasePath, """
                CREATE TRIGGER interrupt AFTER UPDATE ON events
                BEGIN SELECT RAISE(ABORT, 'Interrupted change'); END;
                """);
            await app.ExpectEventChangeFailureAsync("try again");
            app.AssertRetryTargets(app.VisibleOrchids[0], before[0].Entry);
            Assert.Equal(before, ReadEvents(app.DatabasePath));
            Assert.Equal(0L, Sql(app.DatabasePath, "SELECT count(*) FROM writes;"));
            Sql(app.DatabasePath, "DROP TRIGGER interrupt;");
            var start = DateTime.UtcNow;
            await app.ConfirmEventChangeAsync(repeatDuringSave: true);
            var end = DateTime.UtcNow;
            await app.ReopenAsync();
            AssertCommittedOnce(app, before, restoring, start, end);
        }, "Vanda", "Vanda");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task FailedReadAfterCommitConfirmsTheChangeAndReloadNeverResubmitsIt(bool restoring) =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var before = await PreviewChangeAsync(app, restoring);
            var path = app.DatabasePath;
            var offline = path + ".saved";
            var start = DateTime.UtcNow;
            try
            {
                // Closing follows commit but precedes the first refresh of either event view.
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
            AssertCommittedOnce(app, before, restoring, start, end);
            await app.ReloadAfterEventChangeAsync(restoring);
            await app.ShowRecordedEventsAsync();
            Assert.Equal(restoring ? 2 : 1, app.ActivityCount);
            if (restoring)
                app.AssertActivityEntry(0, app.VisibleOrchids[0], before[0].Entry);
            app.AssertActivityEntry(app.ActivityCount - 1, app.VisibleOrchids[1], before[1].Entry);
            await app.ReopenAsync();
            AssertCommittedOnce(app, before, restoring, start, end);
        }, "Vanda", "Vanda");

    [Theory]
    [InlineData(false, "UPDATE events SET orchid_id = 1 WHERE id = 1;")]
    [InlineData(true, "UPDATE events SET orchid_id = 1 WHERE id = 1;")]
    [InlineData(false, "UPDATE events SET removed_at = '2025-09-10T12:15:00.1234567Z' WHERE id = 1;")]
    [InlineData(true, "UPDATE events SET removed_at = NULL WHERE id = 1;")]
    [InlineData(false, "DELETE FROM events WHERE id = 1;")]
    [InlineData(true, "DELETE FROM events WHERE id = 1;")]
    public Task AReassignedChangedOrMissingTargetInvalidatesThePreviewWithoutWriting(bool restoring, string change) =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var before = await PreviewChangeAsync(app, restoring);
            Assert.Equal(2L, before[0].OrchidId);
            Sql(app.DatabasePath, change);
            var changed = ReadEvents(app.DatabasePath);
            Assert.NotEqual(before, changed);
            Sql(app.DatabasePath, "DELETE FROM writes;");
            await app.ExpectEventChangeFailureAsync("no longer");
            await app.CancelEventAsync();
            await app.ReopenAsync();
            Assert.Equal(changed, ReadEvents(app.DatabasePath));
            Assert.Equal(0L, Sql(app.DatabasePath, "SELECT count(*) FROM writes;"));
        }, "Vanda", "Vanda");

    [Fact]
    public Task AChildLinkedAndArchivedAfterPreviewStillPreventsRemovalAtCommit() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var mother = Assert.Single(app.VisibleOrchids);
            var store = app.OpenStore();
            var division = Division with { EventId = store.SaveEvent(mother.Id, Division) };
            await app.OpenActivityAsync();
            app.SelectActivityMember(0, mother);
            app.PreviewRemoval(mother, division);
            Assert.Equal(division.EventId, store.SaveEvent(mother.Id, division, "Léa"));
            var child = store.ListAll().Single(p => p.Origin is not null);
            Assert.True(store.Archive(child.Id, "Sold", null, "Fair"));
            var plants = store.ListAll();
            var before = ReadEvents(app.DatabasePath);
            await app.ExpectEventChangeFailureAsync("child");
            app.AssertDivisionProtected(plants.Single(p => p.Id == child.Id));
            await app.CancelEventAsync();
            await app.ReopenAsync();
            Assert.Equal(plants, app.OpenStore().ListAll());
            Assert.Equal(before, ReadEvents(app.DatabasePath));
            Assert.Equal(division, Assert.Single(app.OpenStore().History(mother.Id)));
        }, "Mother");

    [Fact]
    public Task StaleTimelineEditAndAddChildCannotMutateOrLinkARemovedDivision() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var mother = Assert.Single(app.VisibleOrchids);
            var store = app.OpenStore();
            var division = Division with { EventId = store.SaveEvent(mother.Id, Division) };
            await app.OpenActivityAsync();
            app.SelectActivityMember(0, mother);
            app.PreviewRemoval(mother, division);
            await app.ConfirmEventChangeAsync();
            var removed = Assert.Single(ReadEvents(app.DatabasePath));
            Assert.NotNull(removed.RemovedAt);
            Assert.Null(store.SaveEvent(mother.Id, division with { Note = "Stale edit" }));
            Assert.Null(store.SaveEvent(mother.Id, division, "New child"));
            await app.ReopenAsync();
            Assert.Equal(mother, Assert.Single(app.OpenStore().ListAll()));
            Assert.Equal(removed, Assert.Single(ReadEvents(app.DatabasePath)));
            Assert.Empty(app.OpenStore().History(mother.Id));
        }, "Mother");

    [Fact]
    public Task RemovalAfterGroupEditPreviewRollsBackCorrectionsToEveryMember() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var plants = app.VisibleOrchids.ToArray();
            SeedSession(app.DatabasePath, Recorded, Feeding, plants);
            await app.OpenActivityAsync();
            app.AssertRecentlyRemovedAvailable();
            app.BeginActivitySelection();
            app.CheckActivityGroup(0);
            app.EditCheckedEntries();
            app.EnterBatchValue("fertilizer", "Winter mix");
            app.PreviewBatch();
            // Activity orders members by descending event ID. The last target disappears.
            Sql(app.DatabasePath, "UPDATE events SET removed_at = '2025-09-10T12:15:00.1234567Z' WHERE id = 1;");
            var changed = ReadEvents(app.DatabasePath);
            await app.ExpectBatchFailureAsync(missingTarget: true);
            app.AssertBatchTargets((plants[0], Feeding.Kind), (plants[1], Feeding.Kind));
            await app.CancelEventAsync();
            await app.ReopenAsync();
            Assert.Equal(changed, ReadEvents(app.DatabasePath));
            Assert.Empty(app.OpenStore().History(plants[0].Id));
            Assert.Equal(changed[1].Entry, Assert.Single(app.OpenStore().History(plants[1].Id)));
        }, "Vanda", "Vanda");

    private static async Task<StoredEvent[]> PreviewChangeAsync(CollectionAppDriver app, bool restoring)
    {
        var target = app.VisibleOrchids[0];
        var other = app.VisibleOrchids[1];
        SeedSession(app.DatabasePath, Recorded, Feeding, target);
        SeedSession(app.DatabasePath, Recorded.AddMinutes(-1), Feeding, other);
        await app.OpenActivityAsync();
        app.AssertRecentlyRemovedAvailable();
        if (restoring)
        {
            app.SwitchToMyOrchids();
            Sql(app.DatabasePath, "UPDATE events SET removed_at = '2025-09-10T12:15:00.1234567Z' WHERE id = 1;");
            await app.OpenActivityAsync();
            await app.OpenRecentlyRemovedAsync();
            app.SelectRemovedEntry(0, target, Feeding);
        }
        else
            app.SelectActivityMember(0, target);

        Sql(app.DatabasePath, """
            CREATE TABLE writes (event_id INTEGER);
            CREATE TRIGGER count_writes AFTER UPDATE ON events
            BEGIN INSERT INTO writes VALUES (NEW.id); END;
            """);
        var before = ReadEvents(app.DatabasePath);
        if (restoring)
            app.PreviewRestoration(target, Feeding);
        else
            app.PreviewRemoval(target, Feeding);
        Assert.Equal(before, ReadEvents(app.DatabasePath));
        return before;
    }

    private static void AssertCommittedOnce(CollectionAppDriver app, StoredEvent[] before, bool restoring,
        DateTime start, DateTime end)
    {
        var path = app.DatabasePath;
        Assert.Equal(1L, Sql(path, "SELECT count(*) FROM writes;"));
        Assert.Equal(before[0].Entry.EventId, Sql(path, "SELECT event_id FROM writes;"));
        var actual = ReadEvents(path);
        if (restoring)
            Assert.Null(actual[0].RemovedAt);
        else
            AssertRemovalTime(actual[0].RemovedAt, start, end);
        Assert.Equal([before[0] with { RemovedAt = actual[0].RemovedAt }, before[1]], actual);
        var store = app.OpenStore();
        Assert.Equal(before[1].Entry, Assert.Single(store.History(before[1].OrchidId)));
        var history = store.History(before[0].OrchidId);
        if (restoring)
            Assert.Equal(before[0].Entry, Assert.Single(history));
        else
            Assert.Empty(history);
    }
}
