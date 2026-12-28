using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class ActivityBatchEditSpecs
{
    private static readonly DateTime Recorded = new DateTime(2025, 6, 12, 14, 3, 28, DateTimeKind.Utc).AddTicks(1234567);
    private static HistoryEntry Feeding => new(null, "Fertilizing", "2024-02", "Half dose", "Grow");
    private static HistoryEntry Bloom => new(null, "Bloom", "2023", "First spike");

    [Fact]
    public Task CheckingAGroupThenExcludingOneCorrectsOnlyTwoFertilizersAndUndoKeepsEachNote() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var plants = app.VisibleOrchids.ToArray();
            var originals = SeedDifferentFeedings(app, plants);
            var before = ReadSessions(app.DatabasePath);
            await app.OpenActivityAsync();
            app.ExpandActivityGroup(0);
            app.BeginActivitySelection();
            app.CheckActivityGroup(0);
            foreach (var plant in plants)
                app.AssertActivityChecked(0, plant, true);
            app.ToggleActivityCheck(0, plants[1]);
            app.AssertActivityChecked(0, plants[1], false);
            app.EditCheckedEntries();
            app.AssertBatchTargets((plants[0], Feeding.Kind), (plants[2], Feeding.Kind));
            app.AssertSharedFields(fertilizer: true);
            app.AssertMultipleValues("note");
            app.AssertMultipleValues("date");
            app.AssertMultipleValues("fertilizer");
            app.EnterBatchValue("fertilizer", "Spring mix");
            app.EnterBatchValue("note", "Temporary replacement");
            app.UndoBatchTyping();
            app.AssertMultipleValues("note");

            app.PreviewBatch();
            app.AssertBatchTargets((plants[0], Feeding.Kind), (plants[2], Feeding.Kind));
            Assert.Contains("Spring mix", app.BatchPreview);
            Assert.DoesNotContain("Temporary replacement", app.BatchPreview);
            Assert.DoesNotContain("clear note", app.BatchPreview, StringComparison.OrdinalIgnoreCase);
            app.AssertBatchNote(plants[0], originals[0].Note);
            app.AssertBatchNote(plants[2], originals[2].Note);
            AssertHistories(app, before, originals);

            await app.ApplyCorrectionAsync();
            HistoryEntry[] expected =
            [
                originals[0] with { Fertilizer = "Spring mix" },
                originals[1],
                originals[2] with { Fertilizer = "Spring mix" }
            ];
            app.SwitchToMyOrchids();
            for (var i = 0; i < plants.Length; i++)
            {
                await app.SelectOrchidAsync(plants[i].Id);
                Assert.Equal(expected[i], Assert.Single(app.TimelineEntries));
            }
            await app.ReopenAsync();
            AssertHistories(app, before, expected);
        }, "Vanda", "Vanda", "Vanda");

    [Fact]
    public Task AcrossSavesTwoEventsForOneOrchidShareOnlyDateAndNoteAndKeepTheirTypesAndGroups() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var plants = app.VisibleOrchids.ToArray();
            var target = plants[0];
            // Two different saves in the same display minute, each also containing a namesake.
            SeedSession(app.DatabasePath, Recorded, Feeding, plants);
            SeedSession(app.DatabasePath, Recorded.AddTicks(1), Bloom, plants);
            var before = ReadSessions(app.DatabasePath);
            var original = app.OpenStore().History(target.Id);
            var other = app.OpenStore().History(plants[1].Id);
            await app.OpenActivityAsync();
            app.ExpandActivityGroup(0);
            app.ExpandActivityGroup(1);
            app.BeginActivitySelection();
            app.ToggleActivityCheck(0, target);
            app.ToggleActivityCheck(1, target);
            app.AssertActivityChecked(0, target, true);
            app.AssertActivityChecked(1, target, true);
            app.EditCheckedEntries();
            app.AssertBatchTargets((target, Bloom.Kind), (target, Feeding.Kind));
            app.AssertSharedFields(fertilizer: false);
            app.AssertMultipleValues("date");
            app.AssertMultipleValues("note");
            app.EnterBatchValue("date", "2022");
            app.EnterBatchValue("note", "From paper log");

            app.PreviewBatch();
            app.AssertBatchTargets((target, Bloom.Kind), (target, Feeding.Kind));
            Assert.Contains("2022", app.BatchPreview);
            Assert.Contains("From paper log", app.BatchPreview);
            Assert.Equal(original, app.OpenStore().History(target.Id));
            await app.ApplyCorrectionAsync();
            await app.ReopenAsync();
            var expected = original.Select(e => e with { Date = "2022", Note = "From paper log" });
            Assert.Equal(expected.OrderBy(e => e.EventId), app.OpenStore().History(target.Id).OrderBy(e => e.EventId));
            Assert.Equal(other, app.OpenStore().History(plants[1].Id));
            Assert.Equal(before, ReadSessions(app.DatabasePath));
            await app.OpenActivityAsync();
            Assert.Equal(2, app.ActivityCount);
            app.AssertCollapsedGroup(0, Bloom.Kind, 2);
            app.AssertCollapsedGroup(1, Feeding.Kind, 2);
        }, "Vanda", "Vanda");

    [Fact]
    public Task KeyboardEditsTheEntireBloomGroupWithoutOfferingFertilizerOrTypeChanges() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var plants = app.VisibleOrchids.ToArray();
            SeedSession(app.DatabasePath, Recorded, Bloom, plants);
            var before = ReadSessions(app.DatabasePath);
            await app.OpenActivityAsync(byKeyboard: true);
            app.BeginActivitySelection(byKeyboard: true);
            app.CheckActivityGroup(0, byKeyboard: true);
            app.EditCheckedEntries(byKeyboard: true);
            app.AssertSharedFields(fertilizer: false);
            app.AssertBatchValue("date", "2023");
            app.AssertBatchValue("note", Bloom.Note);
            app.EnterBatchValue("note", "Winter flowers", byKeyboard: true);
            app.PreviewBatch(byKeyboard: true);
            app.AssertBatchTargets((plants[0], Bloom.Kind), (plants[1], Bloom.Kind));
            Assert.Contains("Winter flowers", app.BatchPreview);
            await app.ApplyCorrectionAsync(byKeyboard: true);
            await app.ReopenAsync();
            AssertHistories(app, before, before.Select(row => Bloom with { EventId = row.EventId, Note = "Winter flowers" }));
        }, "Alba", "Bella");

    [Theory]
    [InlineData("note")]
    [InlineData("date")]
    [InlineData("fertilizer")]
    public Task ExplicitClearPreviewsAndRemovesOnlyTheChosenMixedField(string field) =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var plants = app.VisibleOrchids.ToArray();
            var originals = SeedDifferentFeedings(app, plants);
            var before = ReadSessions(app.DatabasePath);
            await EditWholeGroupAsync(app);
            app.AssertMultipleValues(field);
            app.ClearBatchField(field);
            app.PreviewBatch();
            app.AssertPreviewClears(field);
            AssertHistories(app, before, originals);
            await app.ApplyCorrectionAsync();
            await app.ReopenAsync();
            AssertHistories(app, before, originals.Select(entry => field switch
            {
                "note" => entry with { Note = "" },
                "date" => entry with { Date = null },
                "fertilizer" => entry with { Fertilizer = "" },
                _ => throw new InvalidOperationException($"Unexpected field to clear '{field}'.")
            }));
        }, "Vanda", "Vanda", "Vanda");

    [Fact]
    public Task CancellingFromPreviewLeavesTheOriginalGroupInActivityAndOnDisk() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var plants = app.VisibleOrchids.ToArray();
            var originals = SeedDifferentFeedings(app, plants);
            var before = ReadSessions(app.DatabasePath);
            await EditWholeGroupAsync(app);
            app.EnterBatchValue("note", "Cancelled edit");
            app.PreviewBatch();
            app.AssertBatchTargets((plants[0], Feeding.Kind), (plants[1], Feeding.Kind), (plants[2], Feeding.Kind));
            Assert.Contains("Cancelled edit", app.BatchPreview);
            await app.CancelEventAsync();
            app.ShowBatchMembers(0);
            for (var i = 0; i < plants.Length; i++)
                app.AssertMemberDetails(0, plants[i], originals[i], absent: "Cancelled edit");
            await app.ReopenAsync();
            AssertHistories(app, before, originals);
        }, "Alba", "Bella", "Cora");

    [Theory]
    [InlineData("2023-02-29")]
    [InlineData("9999-12-31")]
    public Task InvalidOrFutureDateKeepsAllTargetsAndTheDraftUntilCorrected(string invalid) =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var plants = app.VisibleOrchids.ToArray();
            SeedSession(app.DatabasePath, Recorded, Feeding, plants);
            var before = ReadSessions(app.DatabasePath);
            var originals = before.Select(row => Feeding with { EventId = row.EventId }).ToArray();
            await EditWholeGroupAsync(app);
            app.EnterBatchValue("note", "Corrected date");
            app.EnterBatchValue("date", invalid);
            app.RejectBatchDate();
            app.AssertBatchTargets((plants[0], Feeding.Kind), (plants[1], Feeding.Kind));
            app.AssertBatchValue("note", "Corrected date");
            app.AssertBatchValue("date", invalid);
            AssertHistories(app, before, originals);

            app.EnterBatchValue("date", "2024-02-29");
            app.PreviewBatch();
            Assert.Contains("Corrected date", app.BatchPreview);
            await app.ApplyCorrectionAsync();
            await app.ReopenAsync();
            AssertHistories(app, before, originals.Select(e => e with { Date = "2024-02-29", Note = "Corrected date" }));
        }, "Alba", "Bella");

    private static async Task EditWholeGroupAsync(CollectionAppDriver app)
    {
        await app.OpenActivityAsync();
        app.BeginActivitySelection();
        app.CheckActivityGroup(0);
        app.EditCheckedEntries();
    }

    private static HistoryEntry[] SeedDifferentFeedings(CollectionAppDriver app, Orchid[] plants)
    {
        SeedSession(app.DatabasePath, Recorded, Feeding, plants);
        var store = app.OpenStore();
        var entries = plants.Select(p => Assert.Single(store.History(p.Id))).ToArray();
        entries[1] = entries[1] with { Note = "Full dose", Date = "2022" };
        entries[2] = entries[2] with { Note = "After watering", Date = null, Fertilizer = "Summer mix" };
        for (var i = 1; i < entries.Length; i++)
            Assert.Equal(entries[i].EventId, store.SaveEvent(plants[i].Id, entries[i]));
        return entries;
    }

    private static void AssertHistories(CollectionAppDriver app, Row[] before, IEnumerable<HistoryEntry> expected)
    {
        Assert.Equal(before, ReadSessions(app.DatabasePath));
        var store = app.OpenStore();
        var entries = expected.ToDictionary(e => CollectionAppDriver.RequireValue(e.EventId));
        foreach (var row in before)
            Assert.Equal(entries[row.EventId], Assert.Single(store.History(row.OrchidId)));
    }
}
