using System.Globalization;
using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class EventRemovalWorkflowSpecs
{
    private static readonly DateTime Recorded = new DateTime(2025, 6, 12, 14, 3, 28, DateTimeKind.Utc).AddTicks(1234567);
    private static HistoryEntry Feeding => new(null, "Fertilizing", "2024-02", "After watering", "Grow");
    private static HistoryEntry Division => new(null, "Division", "2023", "Spring split");

    [Theory]
    [InlineData(720, 600, true)]
    [InlineData(1280, 800, false)]
    public Task TheLastEntryCanBePreviewedCancelledRemovedAndRestoredWithoutLosingItsOrchid(
        int width, int height, bool byKeyboard) =>
        CollectionAppDriver.RunWithSetupAsync(path =>
        {
            var store = new OrchidStore(path);
            SeedSession(path, Recorded, Feeding, store.Add("Vanda"));
        }, async app =>
        {
            var plant = Assert.Single(app.VisibleOrchids);
            var entry = Assert.Single(app.OpenStore().History(plant.Id));
            if (!byKeyboard)
                await app.SelectOrchidAsync(plant.Id);
            await app.OpenActivityAsync(byKeyboard);
            app.AssertRecentlyRemovedAvailable();
            app.AssertNoEnabledAction("Remove");
            var original = Assert.Single(ReadEvents(app.DatabasePath));
            app.SelectActivityMember(0, plant, byKeyboard);
            app.PreviewRemoval(plant, entry, byKeyboard);
            Assert.Equal(original, Assert.Single(ReadEvents(app.DatabasePath)));
            await app.CancelEventChangeAsync(byKeyboard);
            app.AssertActivitySelection(0, plant, selected: true);
            app.AssertActivityEntry(0, plant, entry);
            Assert.Equal(original, Assert.Single(ReadEvents(app.DatabasePath)));

            app.PreviewRemoval(plant, entry, byKeyboard);
            var before = DateTime.UtcNow;
            await app.ConfirmEventChangeAsync(byKeyboard);
            var after = DateTime.UtcNow;
            app.AssertNoRecordedEvents();
            var removed = Assert.Single(ReadEvents(app.DatabasePath));
            AssertRemovalTime(removed.RemovedAt, before, after);
            Assert.Equal(original with { RemovedAt = removed.RemovedAt }, removed);
            Assert.Equal(plant, Assert.Single(app.OpenStore().ListAll()));
            Assert.Empty(app.OpenStore().History(plant.Id));
            if (!byKeyboard)
            {
                app.SwitchToMyOrchids();
                await app.WaitForTimelineLoadedAsync();
                Assert.Equal(plant, app.SelectedOrchid);
                Assert.Empty(app.TimelineEntries);
                await app.OpenEmptyActivityAsync();
            }

            await RestoreLastEntryAsync(app, plant, removed, byKeyboard);
            Assert.Equal(original, Assert.Single(ReadEvents(app.DatabasePath)));
            await app.ReopenAsync();
            await app.SelectOrchidAsync(plant.Id);
            Assert.Equal(entry, Assert.Single(app.TimelineEntries));
            await app.OpenActivityAsync();
            await app.OpenRecentlyRemovedAsync();
            app.AssertNothingRemoved();
        }, new(width, height));

    private static async Task RestoreLastEntryAsync(CollectionAppDriver app, Orchid plant, StoredEvent removed,
        bool byKeyboard)
    {
        await app.OpenRecentlyRemovedAsync(byKeyboard);
        Assert.Equal(1, app.RemovedCount);
        app.SelectRemovedEntry(0, plant, removed.Entry, byKeyboard);
        app.PreviewRestoration(plant, removed.Entry, byKeyboard);
        Assert.Equal(removed, Assert.Single(ReadEvents(app.DatabasePath)));
        await app.CancelEventChangeAsync(byKeyboard);
        Assert.Equal(removed, Assert.Single(ReadEvents(app.DatabasePath)));
        app.AssertRemovedEntry(0, plant, removed.Entry);
        app.PreviewRestoration(plant, removed.Entry, byKeyboard);
        await app.ConfirmEventChangeAsync(byKeyboard);
        await app.ShowRecordedEventsAsync(byKeyboard);
        Assert.Equal(1, app.ActivityCount);
        app.AssertActivityEntry(0, plant, removed.Entry);
        app.AssertRecordedAt(0, Recorded);
        app.SelectActivityMember(0, plant, byKeyboard);
        await app.InspectActivityPlantAsync(plant, byKeyboard);
        Assert.Equal(removed.Entry, Assert.Single(app.TimelineEntries));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task OnlyTheDivisionWithLinkedChildrenIsProtectedEvenWhenEveryChildIsArchived(bool archived) =>
        CollectionAppDriver.RunWithSetupAsync(path =>
        {
            var store = new OrchidStore(path);
            var mother = store.Add("Mother");
            Assert.NotNull(store.SaveEvent(mother.Id, Division, "Léa", "Léa"));
            if (archived)
                foreach (var child in store.List().Where(p => p.Origin is not null))
                    Assert.True(store.Archive(child.Id, "Sold", null, "Fair"));
            SeedSession(path, Recorded, Division with { Date = "2024", Note = "Autumn split" }, mother);
        }, async app =>
        {
            var plants = app.OpenStore().ListAll();
            var mother = plants.Single(p => p.Origin is null);
            var children = plants.Where(p => p.Origin is not null).ToArray();
            Assert.Equal(2, children.Length);
            var history = app.OpenStore().History(mother.Id);
            var linked = history.Single(e => e.EventId == children[0].Origin!.EventId);
            var free = history.Single(e => e != linked);
            await app.OpenActivityAsync();
            var index = app.ActivityText(0).Contains(linked.Note, StringComparison.Ordinal) ? 0 : 1;
            app.SelectActivityMember(index, mother);
            app.TryRemovingLinkedDivision();
            app.AssertDivisionProtected(children);
            await app.CancelEventAsync();
            app.AssertActivityEntry(index, mother, linked);
            Assert.Equal(history, app.OpenStore().History(mother.Id));
            Assert.Equal(plants, app.OpenStore().ListAll());
            Assert.All(ReadEvents(app.DatabasePath), row => Assert.Null(row.RemovedAt));

            app.SelectActivityMember(1 - index, mother);
            app.PreviewRemoval(mother, free);
            await app.ConfirmEventChangeAsync();
            Assert.Equal(1, app.ActivityCount);
            app.AssertActivityEntry(0, mother, linked);
            await app.ReopenAsync();
            Assert.Equal(plants, app.OpenStore().ListAll());
            Assert.Equal(linked, Assert.Single(app.OpenStore().History(mother.Id)));
            await app.OpenActivityAsync();
            await app.OpenRecentlyRemovedAsync();
            Assert.Equal(1, app.RemovedCount);
            app.SelectRemovedEntry(0, mother, free);
        });

    [Fact]
    public Task TodaysRemovalOfAnOlderLegacyEntryPrecedesYesterdaysGroupMembersAndNothingExpires() =>
        CollectionAppDriver.RunWithSetupAsync(path =>
        {
            var store = new OrchidStore(path);
            var first = store.Add("Vanda");
            Sql(path, """
                INSERT INTO events (orchid_id, kind, event_date, note, fertilizer)
                VALUES (1, 'Bloom', '1979', 'From an old notebook', ''), (1, 'Repotting', '1981', 'Bark', '');
                """);
            SeedSession(path, Recorded, Feeding, first, store.Add("Vanda"), store.Add("Vanda"));
        }, async app =>
        {
            await app.OpenActivityAsync();
            app.AssertRecentlyRemovedAvailable();
            var plants = app.VisibleOrchids.ToDictionary(p => p.Id);
            var legacy = new HistoryEntry(1, "Bloom", "1979", "From an old notebook");
            var oldestRemoval = new HistoryEntry(2, "Repotting", "1981", "Bark");
            SetEarlierRemovals(app.DatabasePath);
            await app.ReopenAsync();
            await app.OpenActivityAsync();
            Assert.Equal(1, app.ActivityCount);
            app.SelectActivityMember(0, plants[1]);
            app.PreviewRemoval(plants[1], legacy);
            await app.ConfirmEventChangeAsync();
            await app.ReopenAsync();
            await app.OpenEmptyActivityAsync();
            await app.OpenRecentlyRemovedAsync();
            Assert.Equal(5, app.RemovedCount);
            app.AssertRemovedEntry(0, plants[1], legacy);
            app.AssertRemovedEntry(1, plants[1], Feeding);
            app.AssertRemovedEntry(2, plants[3], Feeding);
            app.AssertRemovedEntry(3, plants[2], Feeding);
            app.AssertRemovedEntry(4, plants[1], oldestRemoval);

            app.SelectRemovedEntry(0, plants[1], legacy);
            app.PreviewRestoration(plants[1], legacy);
            await app.ConfirmEventChangeAsync();
            await app.ShowRecordedEventsAsync();
            Assert.Equal(1, app.ActivityCount);
            app.AssertActivityEntry(0, plants[1], legacy);
            var restored = ReadEvents(app.DatabasePath)[0];
            Assert.Equal(new StoredEvent(1, legacy, null, null, null), restored);
            await app.OpenRecentlyRemovedAsync();
            Assert.Equal(4, app.RemovedCount);
            app.SelectRemovedEntry(3, plants[1], oldestRemoval);
            app.PreviewRestoration(plants[1], oldestRemoval);
            await app.ConfirmEventChangeAsync();
            await app.ReopenAsync();
            Assert.Equal([oldestRemoval, legacy], app.OpenStore().History(plants[1].Id));
            Assert.Equal(3L, Sql(app.DatabasePath, "SELECT count(*) FROM events WHERE removed_at IS NOT NULL;"));
        });

    private static void SetEarlierRemovals(string path)
    {
        // A one-tick difference beats the ID tie-breaker, even within one original session.
        using var connection = Connection(path);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE events SET removed_at = CASE id
                WHEN 2 THEN '1982-03-01T10:00:00.0000000Z'
                WHEN 3 THEN $later ELSE $earlier END WHERE id > 1;
            """;
        var yesterday = DateTime.UtcNow.Date.AddDays(-1).AddHours(12);
        command.Parameters.AddWithValue("$earlier", yesterday.ToString("O", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$later", yesterday.AddTicks(1).ToString("O", CultureInfo.InvariantCulture));
        Assert.Equal(4, command.ExecuteNonQuery());
    }

    [Fact]
    public Task EditingTheRemainingGroupThenRecoveringRestoresTheArchivedMemberOnceToTheOriginalSave() =>
        CollectionAppDriver.RunWithSetupAsync(path =>
        {
            var store = new OrchidStore(path);
            Orchid[] plants = [store.Add("Vanda"), store.Add("Vanda"), store.Add("Vanda")];
            SeedSession(path, Recorded, Feeding, plants);
            SeedSession(path, Recorded.AddMinutes(2), Feeding, plants);
            Assert.True(store.Archive(plants[1].Id, "Sold", "2025", "Fair"));
        }, async app =>
        {
            var plants = app.OpenStore().ListAll().ToArray();
            var archived = plants.Single(p => p.Archive is not null);
            var active = plants.Where(p => p.Archive is null).ToArray();
            var timeline = app.OpenStore().History(archived.Id);
            await app.OpenActivityAsync();
            app.AssertRecentlyRemovedAvailable();
            var original = ReadEvents(app.DatabasePath);
            var target = original[1];
            app.ExpandActivityGroup(1);
            app.SelectActivityMember(1, archived);
            app.PreviewRemoval(archived, target.Entry);
            await app.ConfirmEventChangeAsync();
            var removed = ReadEvents(app.DatabasePath)[1];
            Assert.NotNull(removed.RemovedAt);
            Assert.Equal(target with { RemovedAt = removed.RemovedAt }, removed);
            await EditRemainingGroupAsync(app, active);
            var expected = original.Select(row =>
            {
                if (row.SessionId != target.SessionId)
                    return row;
                return row == target ? removed : row with { Entry = row.Entry with { Fertilizer = "Winter mix" } };
            }).ToArray();
            Assert.Equal(expected, ReadEvents(app.DatabasePath));
            app.SwitchToArchive();
            await app.SelectOrchidAsync(archived.Id);
            Assert.Equal(timeline.Where(e => e.EventId != target.Entry.EventId), app.TimelineEntries);

            await ReplaceAndRecoverAsync(app);
            Assert.Equal(plants, app.OpenStore().ListAll());
            Assert.Equal(expected, ReadEvents(app.DatabasePath));
            await app.OpenActivityAsync();
            app.AssertCollapsedGroup(1, Feeding.Kind, 2);
            await app.OpenRecentlyRemovedAsync();
            Assert.Equal(1, app.RemovedCount);
            app.SelectRemovedEntry(0, archived, target.Entry);
            app.PreviewRestoration(archived, target.Entry);
            await app.ConfirmEventChangeAsync();
            expected[1] = target;
            await app.ReopenAsync();
            Assert.Equal(plants, app.OpenStore().ListAll());
            Assert.Equal(expected, ReadEvents(app.DatabasePath));
            await AssertRestoredGroupAsync(app, plants, archived);
            Assert.Equal(timeline, app.TimelineEntries);
        });

    private static async Task EditRemainingGroupAsync(CollectionAppDriver app, Orchid[] active)
    {
        Assert.Equal(2, app.ActivityCount);
        app.ShowBatchMembers(1);
        app.AssertActivityMembers(1, active);
        app.BeginActivitySelection();
        app.CheckActivityGroup(1);
        app.EditCheckedEntries();
        app.AssertBatchTargets((active[0], Feeding.Kind), (active[1], Feeding.Kind));
        app.EnterBatchValue("fertilizer", "Winter mix");
        app.PreviewBatch();
        await app.ApplyCorrectionAsync();
    }

    private static async Task ReplaceAndRecoverAsync(CollectionAppDriver app)
    {
        var backup = Path.Combine(app.DataDirectory, "before.zip");
        await app.BackUpToAsync(backup);
        Assert.Equal("Backup saved with photos.", app.StatusMessage);
        var other = Path.Combine(app.DataDirectory, "other.db");
        var replacement = new OrchidStore(other);
        var plant = replacement.Add("Other collection");
        var entry = new HistoryEntry(null, "Bloom", "2023", "Different event");
        Assert.Equal(1L, replacement.SaveEvent(plant.Id, entry));
        Assert.NotNull(await app.RecoverFromAsync(other));
        await app.OpenActivityAsync();
        Assert.Equal(1, app.ActivityCount);
        app.SelectActivityMember(0, plant);
        await app.InspectActivityPlantAsync(plant);
        Assert.NotNull(await app.RecoverFromAsync(backup));
        await app.OpenActivityAsync();
        app.AssertNoEnabledAction("Remove");
        app.AssertNoEnabledAction("Edit");
        app.AssertCollapsedGroup(1, Feeding.Kind, 2);
        await app.ReopenAsync();
    }

    private static async Task AssertRestoredGroupAsync(CollectionAppDriver app, Orchid[] plants, Orchid archived)
    {
        await app.OpenActivityAsync();
        Assert.Equal(2, app.ActivityCount);
        app.AssertGroupRecording(0, Recorded.AddMinutes(2));
        app.AssertGroupRecording(1, Recorded);
        app.ExpandActivityGroup(0);
        app.AssertActivityMembers(0, plants);
        foreach (var plant in plants)
            app.AssertMemberDetails(0, plant, Feeding);
        app.ExpandActivityGroup(1);
        app.AssertActivityMembers(1, plants);
        foreach (var plant in plants)
            app.AssertMemberDetails(1, plant, plant == archived ? Feeding : Feeding with { Fertilizer = "Winter mix" });
        app.SelectActivityMember(1, archived);
        await app.InspectActivityPlantAsync(archived);
        Assert.Equal("Archive", app.CurrentSection);
    }
}
