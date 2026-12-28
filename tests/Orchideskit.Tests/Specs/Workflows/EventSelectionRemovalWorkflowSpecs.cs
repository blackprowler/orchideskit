using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class EventSelectionRemovalWorkflowSpecs
{
    private static readonly DateTime Recorded = new(2025, 6, 12, 14, 3, 28, DateTimeKind.Utc);
    private static HistoryEntry Feeding => new(null, "Fertilizing", "2024-02", "After watering", "Grow");
    private static HistoryEntry Bloom => new(null, "Bloom", "2024", "First spike");
    private static HistoryEntry Division => new(null, "Division", "2023", "Spring split");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task NeitherEntryIsRemovedUntilTheLinkedDivisionIsReplacedByAnotherEventForTheSameOrchid(
        bool archivedChildren) =>
        CollectionAppDriver.RunWithSetupAsync(path =>
        {
            var store = new OrchidStore(path);
            var mother = store.Add("Mother");
            SeedSession(path, Recorded, Feeding, mother);
            SeedSession(path, Recorded.AddMinutes(-1), Division, mother);
            SeedSession(path, Recorded.AddMinutes(-2), Bloom, mother);
            var division = store.History(mother.Id).Single(entry => entry.Kind == Division.Kind);
            Assert.Equal(division.EventId, store.SaveEvent(mother.Id, division, "Léa", "Belle"));
            if (archivedChildren)
                foreach (var child in store.List().Where(p => p.Origin is not null))
                    Assert.True(store.Archive(child.Id, "Sold", null, "Fair"));
        }, async app =>
        {
            var before = ReadEvents(app.DatabasePath);
            var plants = app.OpenStore().ListAll();
            var mother = plants.Single(p => p.Origin is null);
            var children = plants.Where(p => p.Origin is not null).ToArray();
            Assert.Equal(2, children.Length);
            Assert.All(children, child =>
            {
                Assert.Equal(archivedChildren, child.Archive is not null);
                Assert.Equal(before[1].Entry.EventId, child.Origin!.EventId);
            });

            await app.OpenActivityAsync();
            app.BeginActivitySelection();
            app.AssertNoEnabledAction("Remove entries");
            app.ToggleActivityCheck(0, mother);
            app.ToggleActivityCheck(1, mother);
            app.ReviewCheckedEntries(restoring: false);
            app.AssertPairProtected(children);
            Assert.Equal(before, ReadEvents(app.DatabasePath));
            Assert.Equal(plants, app.OpenStore().ListAll());
            await app.CancelEventChangeAsync(byKeyboard: false);
            app.AssertActivityChecked(0, mother, true);
            app.AssertActivityChecked(1, mother, true);
            app.ToggleActivityCheck(1, mother);
            app.ToggleActivityCheck(2, mother);
            app.ReviewCheckedEntries(restoring: false);
            app.AssertSelectionPreview(false, (mother, Feeding), (mother, Bloom));
            Assert.DoesNotContain(Division.Note, app.BatchPreview);
            Assert.Equal(before, ReadEvents(app.DatabasePath));
            await app.ConfirmEventChangeAsync();
            Assert.Equal(1, app.ActivityCount);
            app.AssertActivityEntry(0, mother, Division);
            await app.ReopenAsync();
            Assert.Equal(plants, app.OpenStore().ListAll());
            Assert.Equal(before[1].Entry, Assert.Single(app.OpenStore().History(mother.Id)));
            var after = ReadEvents(app.DatabasePath);
            Assert.NotNull(after[0].RemovedAt);
            Assert.NotNull(after[2].RemovedAt);
            Assert.Equal([before[0] with { RemovedAt = after[0].RemovedAt }, before[1],
                before[2] with { RemovedAt = after[2].RemovedAt }], after);
        });

    [Fact]
    public Task CheckingDifferentNamesakesAcrossTwoGroupsKeepsEachUncheckedEntry() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var plants = app.VisibleOrchids.ToArray();
            SeedSession(app.DatabasePath, Recorded, Feeding, plants);
            SeedSession(app.DatabasePath, Recorded.AddMinutes(1), Bloom, plants);
            var before = ReadEvents(app.DatabasePath);
            await app.OpenActivityAsync();
            app.ExpandActivityGroup(0);
            app.ExpandActivityGroup(1);
            app.BeginActivitySelection();
            app.ToggleActivityCheck(0, plants[0]);
            app.ToggleActivityCheck(1, plants[1]);
            app.ReviewCheckedEntries(restoring: false);
            app.AssertSelectionPreview(false, (plants[0], Bloom), (plants[1], Feeding));
            Assert.Equal(before, ReadEvents(app.DatabasePath));
            await app.ConfirmEventChangeAsync();
            Assert.Equal(2, app.ActivityCount);
            app.AssertActivityEntry(0, plants[1], Bloom);
            app.AssertActivityEntry(1, plants[0], Feeding);
            await app.ReopenAsync();
            var after = ReadEvents(app.DatabasePath);
            Assert.NotNull(after[1].RemovedAt);
            Assert.NotNull(after[2].RemovedAt);
            Assert.Equal([before[0], before[1] with { RemovedAt = after[1].RemovedAt },
                before[2] with { RemovedAt = after[2].RemovedAt }, before[3]], after);
            Assert.Equal(before[0].Entry, Assert.Single(app.OpenStore().History(plants[0].Id)));
            Assert.Equal(before[3].Entry, Assert.Single(app.OpenStore().History(plants[1].Id)));
        }, "Vanda", "Vanda");

    [Theory]
    [InlineData(720, 600, true)]
    [InlineData(1280, 800, false)]
    public Task CancelEitherPreviewThenRemoveAGroupAndRestoreOnlyTwoNamesakesToTheirOriginalSession(
        int width, int height, bool byKeyboard) =>
        CollectionAppDriver.RunWithSetupAsync(path =>
        {
            var store = new OrchidStore(path);
            Orchid[] plants = [store.Add("Vanda"), store.Add("Vanda"), store.Add("Vanda")];
            SeedSession(path, Recorded, Feeding, plants);
            SeedSession(path, Recorded.AddMinutes(-1), Bloom, plants[0]);
            Assert.True(store.Archive(plants[2].Id, "Sold", "2025", "Fair"));
        }, async app =>
        {
            var before = ReadEvents(app.DatabasePath);
            var plants = app.OpenStore().ListAll();
            var first = plants.Single(p => p.Id == before[0].OrchidId);
            var other = plants.Single(p => p.Id == before[1].OrchidId);
            var archived = plants.Single(p => p.Archive is not null);
            var originalHistory = app.OpenStore().History(archived.Id);
            await app.OpenActivityAsync(byKeyboard);
            app.BeginActivitySelection(byKeyboard);
            app.CheckActivityGroup(0, byKeyboard);
            app.ReviewCheckedEntries(false, byKeyboard);
            app.AssertSelectionPreview(false, (first, Feeding), (other, Feeding), (archived, Feeding));
            Assert.DoesNotContain(Bloom.Note, app.BatchPreview);
            await app.CancelEventChangeAsync(byKeyboard);
            Assert.Equal(before, ReadEvents(app.DatabasePath));
            Assert.Equal(plants, app.OpenStore().ListAll());

            app.ReviewCheckedEntries(false, byKeyboard);
            app.AssertSelectionPreview(false, (first, Feeding), (other, Feeding), (archived, Feeding));
            await app.ConfirmEventChangeAsync(byKeyboard);
            Assert.Equal(1, app.ActivityCount);
            app.AssertActivityEntry(0, first, Bloom);
            Assert.Equal(plants, app.OpenStore().ListAll());
            Assert.Equal(before[3].Entry, Assert.Single(app.OpenStore().History(first.Id)));
            Assert.Empty(app.OpenStore().History(other.Id));
            Assert.Equal(originalHistory.Where(e => e.EventId is null), app.OpenStore().History(archived.Id));
            var removed = ReadEvents(app.DatabasePath);
            Assert.Equal(before[3], removed[3]);
            for (var i = 0; i < 3; i++)
            {
                Assert.NotNull(removed[i].RemovedAt);
                Assert.Equal(before[i] with { RemovedAt = removed[i].RemovedAt }, removed[i]);
            }

            await RestoreSubsetAsync(app, removed, plants, byKeyboard);
            await app.ReopenAsync();
            Assert.Equal([before[0], removed[1], before[2], before[3]], ReadEvents(app.DatabasePath));
            Assert.Equal(plants, app.OpenStore().ListAll());
            Assert.Empty(app.OpenStore().History(other.Id));
            app.SwitchToArchive();
            await app.SelectOrchidAsync(archived.Id);
            Assert.Equal(originalHistory, app.TimelineEntries);
        }, new(width, height));

    private static async Task RestoreSubsetAsync(CollectionAppDriver app, StoredEvent[] removed,
        IReadOnlyList<Orchid> plants, bool byKeyboard)
    {
        var first = plants.Single(p => p.Id == removed[0].OrchidId);
        var other = plants.Single(p => p.Id == removed[1].OrchidId);
        var archived = plants.Single(p => p.Archive is not null);
        await app.OpenRecentlyRemovedAsync(byKeyboard);
        Assert.Equal(3, app.RemovedCount);
        app.BeginRemovedSelection(byKeyboard);
        var newest = removed[..3].OrderByDescending(row => row.RemovedAt, StringComparer.Ordinal)
            .ThenByDescending(row => row.Entry.EventId).ToArray();
        app.CheckRemovedEntry(Array.IndexOf(newest, removed[2]), archived, Feeding, byKeyboard);
        app.CheckRemovedEntry(Array.IndexOf(newest, removed[0]), first, Feeding, byKeyboard);
        app.ReviewCheckedEntries(true, byKeyboard);
        app.AssertSelectionPreview(true, (first, Feeding), (archived, Feeding));
        await app.CancelEventChangeAsync(byKeyboard);
        Assert.Equal(removed, ReadEvents(app.DatabasePath));
        Assert.Equal(plants, app.OpenStore().ListAll());

        app.ReviewCheckedEntries(true, byKeyboard);
        app.AssertSelectionPreview(true, (first, Feeding), (archived, Feeding));
        await app.ConfirmEventChangeAsync(byKeyboard);
        Assert.Equal(1, app.RemovedCount);
        app.AssertRemovedEntry(0, other, Feeding);
        await app.ShowRecordedEventsAsync(byKeyboard);
        Assert.Equal(2, app.ActivityCount);
        app.AssertGroupRecording(0, Recorded);
        app.ExpandActivityGroup(0, byKeyboard);
        app.AssertActivityMembers(0, first, archived);
        app.AssertMemberDetails(0, first, Feeding);
        app.AssertMemberDetails(0, archived, Feeding);
    }
}
