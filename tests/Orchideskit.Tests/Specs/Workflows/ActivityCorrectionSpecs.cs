using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class ActivityCorrectionSpecs
{
    private static readonly DateTime Recorded = new DateTime(2025, 6, 12, 14, 3, 28, DateTimeKind.Utc).AddTicks(1234567);
    private static HistoryEntry Feeding => new(null, "Fertilizing", "2024-02", "Half dose", "Grow");

    [Theory]
    [InlineData(720, 600, true, false)]
    [InlineData(1280, 800, false, true)]
    public Task InspectingADuplicateReturnsToTheSameSelectedAndFocusedMemberAndReadingPosition(
        int width, int height, bool byKeyboard, bool archived) =>
        CollectionAppDriver.RunWithSetupAsync(path =>
        {
            var store = new OrchidStore(path);
            var target = store.Add("Vanda");
            var other = store.Add("Vanda");
            Assert.True(store.SaveNotes(target.Id, "Blue pot"));
            if (archived)
                Assert.True(store.Archive(target.Id, "Sold", "2025", "Kept on file"));
            for (var i = 0; i < 24; i++)
                SeedSession(path, Recorded.AddMinutes(i), Feeding with { Note = $"Dose {i}" }, target, other);
        }, async app =>
        {
            var plants = app.OpenStore().ListAll();
            var target = plants.Single(p => p.Notes == "Blue pot");
            var other = plants.Single(p => p.Id != target.Id);
            var before = ReadSessions(app.DatabasePath);
            await app.OpenActivityAsync(byKeyboard);
            app.ExpandActivityGroup(0, byKeyboard);
            app.AssertActivityMembers(0, target, other);
            var last = app.ActivityCount - 1;
            if (byKeyboard)
                app.GoToLastActivityGroupByKeyboard();
            else
                app.RevealActivityGroup(last);
            app.ExpandActivityGroup(last, byKeyboard);
            app.SelectActivityMember(last, target, byKeyboard);
            app.AssertActivitySelection(last, other, selected: false);
            var position = app.FocusedMemberPosition(last, target);
            Assert.True(position.Offset > 0);
            if (byKeyboard)
            {
                app.TabOutOfActivityList();
                app.AssertActivitySelection(last, target, selected: true);
                app.AssertActivitySelection(last, other, selected: false);
            }

            await app.InspectActivityPlantAsync(target, byKeyboard);
            Assert.Equal(archived ? "Archive" : "My orchids", app.CurrentSection);
            Assert.Equal(target, app.SelectedOrchid);
            Assert.Contains("Blue pot", app.VisibleProfileText);
            Assert.Equal(app.OpenStore().History(target.Id), app.TimelineEntries);

            await app.ReturnFromInspectionAsync(byKeyboard);
            app.AssertActivityMembers(last, target, other);
            app.AssertActivitySelection(last, target, selected: true);
            app.AssertActivitySelection(last, other, selected: false);
            Assert.Equal(position, app.FocusedMemberPosition(last, target));
            app.AssertMemberDetails(last, target, Feeding with { Note = "Dose 0" });
            app.RevealActivityGroup(0);
            app.AssertActivityMembers(0, target, other);
            app.AssertCollapsedGroup(1, Feeding.Kind, 2);
            Assert.Equal(before, ReadSessions(app.DatabasePath));
            Assert.Equal(plants, app.OpenStore().ListAll());
        }, new(width, height));

    [Fact]
    public Task CancellingThePreviewLeavesBothTheVisibleEntryAndTheReopenedHistoryIntact() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var plant = Assert.Single(app.VisibleOrchids);
            SeedSession(app.DatabasePath, Recorded, Feeding, plant);
            var before = ReadSessions(app.DatabasePath);
            var original = Assert.Single(app.OpenStore().History(plant.Id));
            await app.OpenActivityAsync();
            app.SelectActivityMember(0, plant);
            app.EditActivityEntry(plant, original);
            var draft = original with { Date = "2024-02-29", Note = "After watering", Fertilizer = "Mix" };
            app.FillSession(draft);
            app.PreviewCorrection(plant, draft);
            Assert.Equal(original, Assert.Single(app.OpenStore().History(plant.Id)));

            await app.CancelEventAsync();
            app.AssertActivityEntry(0, plant, original);
            Assert.DoesNotContain(draft.Note, app.ActivityText(0));
            await app.ReopenAsync();
            await app.SelectOrchidAsync(plant.Id);
            Assert.Equal(original, Assert.Single(app.TimelineEntries));
            Assert.Equal(before, ReadSessions(app.DatabasePath));
        }, "Vanda");

    [Fact]
    public Task OnlyOneMemberOfTheOlderSaveBecomesABloomAndTheMixedGroupKeepsItsRecordingAndMembers() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var plants = app.VisibleOrchids.ToArray();
            var target = plants[1];
            // Both the plant labels and the displayed recording minute match across saves.
            SeedSession(app.DatabasePath, Recorded.AddTicks(1), Feeding, plants);
            SeedSession(app.DatabasePath, Recorded, Feeding, plants);
            var before = ReadSessions(app.DatabasePath);
            var original = before.Skip(plants.Length).Single(row => row.OrchidId == target.Id);
            var bloom = new HistoryEntry(original.EventId, "Bloom", "2023", "First flower");
            await app.OpenActivityAsync(byKeyboard: true);
            app.GoToLastActivityGroupByKeyboard();
            app.ExpandActivityGroup(1, byKeyboard: true);
            app.SelectActivityMember(1, target, byKeyboard: true);
            app.EditActivityEntry(target, Feeding, byKeyboard: true);
            Assert.True(app.CanChangeEventType);
            app.FillSession(bloom);
            app.PreviewCorrection(target, bloom, byKeyboard: true);
            app.AssertFertilizerRemovalInPreview();
            AssertAllFeedings(app, before);

            await app.ApplyCorrectionAsync(byKeyboard: true);
            Assert.Equal(2, app.ActivityCount);
            app.AssertCollapsedGroup(0, Feeding.Kind, plants.Length);
            app.AssertMixedGroup(1, plants);
            app.AssertMemberDetails(1, target, bloom, absent: Feeding.Fertilizer);
            foreach (var other in plants.Where(p => p != target))
                app.AssertMemberDetails(1, other, Feeding);
            app.SwitchToMyOrchids();
            await app.SelectOrchidAsync(target.Id);
            var newerId = before.Take(plants.Length).Single(row => row.OrchidId == target.Id).EventId;
            Assert.Equal([Feeding with { EventId = newerId }, bloom], app.TimelineEntries);

            await app.ReopenAsync();
            Assert.Equal(before, ReadSessions(app.DatabasePath));
            AssertAllFeedings(app, before, bloom);
            await app.OpenActivityAsync();
            app.AssertCollapsedGroup(0, Feeding.Kind, plants.Length);
            app.AssertCollapsedGroup(1, "Multiple event types", plants.Length);
        }, "Vanda", "Vanda", "Vanda");

    [Fact]
    public Task BackdatingInHistoryFollowsTheEventAndReturningToActivityShowsItsNewDetailsInRecordingOrder() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var plant = Assert.Single(app.VisibleOrchids);
            for (var i = 0; i < 18; i++)
                SeedSession(app.DatabasePath, Recorded.AddMinutes(-i - 1),
                    new(null, "Bloom", "2022", $"Flower {i}"), plant);
            SeedSession(app.DatabasePath, Recorded, Feeding, plant);
            var before = ReadSessions(app.DatabasePath);
            var history = app.OpenStore().History(plant.Id);
            await app.OpenActivityAsync();
            app.SelectActivityMember(0, plant);
            await app.InspectActivityPlantAsync(plant);
            Assert.Equal(history, app.TimelineEntries);

            var corrected = history[0] with { Date = "2021-08", Note = "Summer" };
            await app.EditTimelineEventAsync(0, date: corrected.Date, note: corrected.Note);
            Assert.Equal(history.Skip(1).Append(corrected), app.TimelineEntries);
            app.AssertVisibleTimelineEditFocus(corrected);
            await app.ReturnFromInspectionAsync();
            app.AssertActivityEntry(0, plant, corrected);
            app.AssertRecordedAt(0, Recorded);
            Assert.DoesNotContain(Feeding.Note, app.ActivityText(0));
            Assert.Equal(history.Count, app.ActivityCount);

            await app.ReopenAsync();
            Assert.Equal(before, ReadSessions(app.DatabasePath));
            Assert.Equal(history.Skip(1).Append(corrected), app.OpenStore().History(plant.Id));
        }, "Alba");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task OnlyTheLinkedDivisionLocksItsTypeAndTheChildFollowsItsCorrectedDate(bool archivedChild) =>
        CollectionAppDriver.RunWithSetupAsync(path =>
        {
            var store = new OrchidStore(path);
            var mother = store.Add("Alba");
            var linked = new HistoryEntry(null, "Division", "2023", "Spring");
            var divisionId = CollectionAppDriver.RequireValue(store.SaveEvent(mother.Id, linked, "Léa"));
            var child = Assert.Single(store.ListAll(), p => p.Origin?.EventId == divisionId);
            if (archivedChild)
                Assert.True(store.Archive(child.Id, "Sold", null, ""));
            SeedSession(path, Recorded, linked with { Note = "Autumn" }, mother);
        }, async app =>
        {
            var plants = app.OpenStore().ListAll();
            var mother = plants.Single(p => p.Origin is null);
            var child = plants.Single(p => p.Origin is not null);
            var before = ReadSessions(app.DatabasePath);
            var history = app.OpenStore().History(mother.Id);
            var linked = history.Single(e => e.EventId == child.Origin!.EventId);
            var free = history.Single(e => e != linked);
            await app.OpenActivityAsync();
            var index = app.ActivityText(0).Contains(linked.Note, StringComparison.Ordinal) ? 0 : 1;
            app.SelectActivityMember(1 - index, mother);
            app.EditActivityEntry(mother, free);
            Assert.True(app.CanChangeEventType);
            await app.CancelEventAsync();

            app.SelectActivityMember(index, mother);
            app.EditActivityEntry(mother, linked);
            Assert.False(app.CanChangeEventType);
            app.AssertLinkedDivisionExplanation();
            var correction = linked with { Date = "2024-03", Note = "Three growths" };
            app.FillSession(correction);
            app.PreviewCorrection(mother, correction);
            await app.ApplyCorrectionAsync();
            app.AssertActivityEntry(index, mother, correction);
            app.AssertActivityEntry(1 - index, mother, free);
            app.SwitchToMyOrchids();
            await app.SelectOrchidAsync(mother.Id);
            Assert.Contains("Division · March 2024", app.VisibleProfileText);
            Assert.Equal([correction, free], app.TimelineEntries);

            await app.ReopenAsync();
            Assert.Equal(before, ReadSessions(app.DatabasePath));
            var reopened = app.OpenStore();
            Assert.Equal([correction, free], reopened.History(mother.Id));
            Assert.Contains(child with { Origin = child.Origin! with { Date = correction.Date } }, reopened.ListAll());
        });

    [Theory]
    [InlineData("2023-02-29")]
    [InlineData("9999-12-31")]
    public Task InvalidOrFutureDatesKeepTheDraftAndTargetForCorrection(string date) =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var plant = Assert.Single(app.VisibleOrchids);
            SeedSession(app.DatabasePath, Recorded, Feeding, plant);
            var before = ReadSessions(app.DatabasePath);
            await app.OpenActivityAsync();
            app.SelectActivityMember(0, plant);
            app.EditActivityEntry(plant, Feeding);
            var draft = Feeding with { Date = date, Note = "After watering" };
            app.FillSession(draft);
            app.AssertRejectedPreview(plant, draft);
            AssertAllFeedings(app, before);
            var fixedDate = draft with { Date = "2024-02-29" };
            app.FillSession(fixedDate);
            app.PreviewCorrection(plant, fixedDate);
            await app.ApplyCorrectionAsync();
            app.AssertActivityEntry(0, plant, fixedDate);
            await app.ReopenAsync();
            Assert.Equal(before, ReadSessions(app.DatabasePath));
            Assert.Equal(fixedDate with { EventId = before[0].EventId }, Assert.Single(app.OpenStore().History(plant.Id)));
        }, "Vanda");

    [Fact]
    public Task InterruptedApplyRetainsTheCorrectionAndRepeatedSubmissionCommitsOnce() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var plants = app.VisibleOrchids.ToArray();
            var plant = plants[0];
            SeedSession(app.DatabasePath, Recorded, Feeding, plants);
            var before = ReadSessions(app.DatabasePath);
            var corrected = Feeding with { EventId = before[0].EventId, Note = "Full dose" };
            CountWrites(app);
            Sql(app.DatabasePath, """
                CREATE TRIGGER interrupt AFTER UPDATE ON events
                BEGIN SELECT RAISE(ABORT, 'interrupted'); END;
                """);
            await app.OpenActivityAsync();
            app.ExpandActivityGroup(0);
            app.SelectActivityMember(0, plant);
            app.EditActivityEntry(plant, Feeding);
            app.FillSession(corrected);
            app.PreviewCorrection(plant, corrected);
            await app.ExpectFailedApplyAsync(plant, corrected);
            AssertAllFeedings(app, before);
            Assert.Equal(0L, Sql(app.DatabasePath, "SELECT COUNT(*) FROM writes;"));

            Sql(app.DatabasePath, "DROP TRIGGER interrupt;");
            await app.ApplyCorrectionAsync(repeatDuringSave: true);
            app.AssertMemberDetails(0, plant, corrected);
            app.AssertMemberDetails(0, plants[1], Feeding);
            await app.ReopenAsync();
            Assert.Equal(before, ReadSessions(app.DatabasePath));
            AssertAllFeedings(app, before, corrected);
            Assert.Equal(1L, Sql(app.DatabasePath, "SELECT COUNT(*) FROM writes;"));
        }, "Vanda", "Vanda");

    [Fact]
    public Task ReloadAfterAFailedActivityRefreshReadsTheCommittedCorrectionWithoutApplyingItAgain() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var plant = Assert.Single(app.VisibleOrchids);
            SeedSession(app.DatabasePath, Recorded, Feeding, plant);
            var before = ReadSessions(app.DatabasePath);
            var corrected = Feeding with { EventId = before[0].EventId, Fertilizer = "Orchid mix" };
            CountWrites(app);
            await app.OpenActivityAsync();
            app.SelectActivityMember(0, plant);
            app.EditActivityEntry(plant, Feeding);
            app.FillSession(corrected);
            app.PreviewCorrection(plant, corrected);

            // Interrupt only the first read, after the editor has committed and started closing.
            var path = app.DatabasePath;
            try
            {
                await app.ApplyCorrectionAsync(onClosing: () =>
                {
                    File.Move(path, path + ".saved");
                    Directory.CreateDirectory(path);
                });
                app.AssertCorrectionSavedButRefreshFailed(plant);
            }
            finally
            {
                if (File.Exists(path + ".saved"))
                {
                    if (Directory.Exists(path))
                        Directory.Delete(path);
                    File.Move(path + ".saved", path);
                }
            }

            Assert.Equal(1L, Sql(path, "SELECT COUNT(*) FROM writes;"));
            AssertAllFeedings(app, before, corrected);
            await app.ReloadActivityAsync();
            app.AssertActivityEntry(0, plant, corrected);
            Assert.DoesNotContain(Feeding.Fertilizer, app.ActivityText(0));
            await app.ReopenAsync();
            Assert.Equal(1L, Sql(path, "SELECT COUNT(*) FROM writes;"));
            Assert.Equal(before, ReadSessions(path));
            AssertAllFeedings(app, before, corrected);
        }, "Alba");

    private static void CountWrites(CollectionAppDriver app) =>
        Sql(app.DatabasePath, """
            CREATE TABLE writes (event_id INTEGER);
            CREATE TRIGGER count_writes AFTER UPDATE ON events
            BEGIN INSERT INTO writes VALUES (NEW.id); END;
            """);

    private static void AssertAllFeedings(CollectionAppDriver app, Row[] before, HistoryEntry? corrected = null)
    {
        var store = app.OpenStore();
        foreach (var group in before.GroupBy(row => row.OrchidId))
        {
            var expected = group.Select(row => corrected is not null && row.EventId == corrected.EventId
                ? corrected : Feeding with { EventId = row.EventId });
            Assert.Equal(expected.OrderBy(e => e.EventId), store.History(group.Key).OrderBy(e => e.EventId));
        }
    }
}
