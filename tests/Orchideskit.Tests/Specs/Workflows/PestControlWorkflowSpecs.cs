using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class PestControlWorkflowSpecs
{
    private static HistoryEntry Pest => new(null, "Pest control", "2024-02", "Checked leaves");

    [Fact]
    public Task TheSixthChoiceRecordsADayWithoutANoteForOnlyTheSelectedDuplicate() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var other = app.VisibleOrchids[0];
            var chosen = app.VisibleOrchids[1];
            await app.SelectOrchidAsync(chosen.Id);
            app.OpenTimelineEvent(chosen);
            app.AssertEventChoices("Bloom", "Repotting", "Division", "General note", "Fertilizing", "Pest control");
            var draft = Pest with { Date = "2024-02-29", Note = "" };
            app.FillSession(draft);
            app.AssertNoFertilizerField();
            app.AssertNoChildEntry();
            await app.SaveEventDraftAsync();
            var rows = ReadSessions(app.DatabasePath);
            var recorded = AssertSession(rows, chosen.Id);
            var saved = draft with { EventId = Assert.Single(rows).EventId };
            app.AssertOnlyTimelineEvent(chosen, saved);

            await app.ReopenAsync();
            await app.SelectOrchidAsync(other.Id);
            Assert.Empty(app.TimelineEntries);
            await app.SelectOrchidAsync(chosen.Id);
            app.AssertOnlyTimelineEvent(chosen, saved);
            await app.OpenActivityAsync();
            Assert.Equal(1, app.ActivityCount);
            app.AssertActivityEntry(0, chosen, saved);
            app.AssertRecordedAt(0, recorded);
            Assert.Equal(rows, ReadSessions(app.DatabasePath));
        }, "Vanda", "Vanda");

    [Fact]
    public Task CorrectingAnInvalidDateKeepsBothRecipientsAndTheSavedGroupExcludesTheUncheckedDuplicate() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var first = app.VisibleOrchids[0];
            var other = app.VisibleOrchids[1];
            var second = app.VisibleOrchids[2];
            app.BeginOrchidSelection();
            app.ClickChoice(first);
            app.ClickChoice(second);
            app.OpenSelectionEvent(2);
            app.AssertRecipients(first, second);
            var invalid = Pest with { Date = "9999" };
            app.FillSession(invalid);
            app.AssertSessionDraft(invalid);
            app.AssertNoFertilizerField();
            app.AssertNoChildEntry();
            Assert.Contains("date", await app.AttemptRejectedSessionAsync(2), StringComparison.OrdinalIgnoreCase);
            app.AssertSessionDraft(invalid);
            app.AssertRecipients(first, second);
            Assert.Empty(ReadEvents(app.DatabasePath));

            app.FillSession(Pest);
            await app.SaveSessionAsync(2);
            app.AssertSavedRecipients(Pest.Kind, first, second);
            await app.ReopenAsync();
            var rows = ReadSessions(app.DatabasePath);
            var recorded = AssertSession(rows, first.Id, second.Id);
            foreach (var plant in new[] { first, second })
            {
                var id = Assert.Single(rows, row => row.OrchidId == plant.Id).EventId;
                await app.SelectOrchidAsync(plant.Id);
                app.AssertOnlyTimelineEvent(plant, Pest with { EventId = id });
            }
            await app.SelectOrchidAsync(other.Id);
            Assert.Empty(app.TimelineEntries);
            Assert.Empty(app.OpenStore().History(other.Id));
            await app.OpenActivityAsync();
            Assert.Equal(1, app.ActivityCount);
            app.AssertCollapsedGroup(0, Pest.Kind, 2);
            app.AssertGroupRecording(0, recorded);
            app.ExpandActivityGroup(0);
            app.AssertActivityMembers(0, first, second);
            app.AssertMemberDetails(0, first, Pest);
            app.AssertMemberDetails(0, second, Pest);
        }, "Vanda", "Vanda", "Alba");

    [Fact]
    public Task CorrectingOneFeedingClearsOnlyItsFertilizerThenSharedEditsKeepBothIdsAndTheOriginalSession() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var first = app.VisibleOrchids[0];
            var second = app.VisibleOrchids[1];
            var feeding = new HistoryEntry(null, "Fertilizing", "2024", "Monthly", "Grow");
            var recorded = new DateTime(2025, 6, 12, 14, 3, 28, DateTimeKind.Utc).AddTicks(1234567);
            SeedSession(app.DatabasePath, recorded, feeding, first, second);
            var before = ReadSessions(app.DatabasePath);
            var corrected = Pest with { EventId = before[0].EventId };
            var kept = feeding with { EventId = before[1].EventId };
            await app.OpenActivityAsync(byKeyboard: true);
            app.GoToLastActivityGroupByKeyboard();
            app.ExpandActivityGroup(0, byKeyboard: true);
            app.SelectActivityMember(0, first, byKeyboard: true);
            app.EditActivityEntry(first, feeding, byKeyboard: true);
            app.FillSession(corrected);
            app.AssertSessionDraft(corrected);
            app.AssertNoFertilizerField();
            app.PreviewCorrection(first, corrected, byKeyboard: true);
            app.AssertFertilizerRemovalInPreview();
            await app.ApplyCorrectionAsync(byKeyboard: true);
            app.AssertMixedGroup(0, first, second);
            app.AssertMemberDetails(0, first, corrected, absent: feeding.Fertilizer);
            app.AssertMemberDetails(0, second, kept);
            Assert.Equal([corrected, kept], ReadEvents(app.DatabasePath).Select(row => row.Entry));
            Assert.Equal(before, ReadSessions(app.DatabasePath));

            app.BeginActivitySelection();
            app.CheckActivityGroup(0);
            app.EditCheckedEntries();
            app.AssertSharedFields(fertilizer: false);
            app.AssertMultipleValues("date");
            app.AssertMultipleValues("note");
            app.EnterBatchValue("date", "2023");
            app.EnterBatchValue("note", "From paper log");
            app.PreviewBatch();
            app.AssertBatchTargets((first, Pest.Kind), (second, feeding.Kind));
            await app.ApplyCorrectionAsync();
            await app.ReopenAsync();
            Assert.Equal(before, ReadSessions(app.DatabasePath));
            await app.SelectOrchidAsync(first.Id);
            app.AssertOnlyTimelineEvent(first, corrected with { Date = "2023", Note = "From paper log" });
            await app.SelectOrchidAsync(second.Id);
            app.AssertOnlyTimelineEvent(second, kept with { Date = "2023", Note = "From paper log" });
        }, "Vanda", "Vanda");

    [Fact]
    public Task ANewPestControlSessionSurvivesRemovalAndRestorationOfOneMemberAcrossRestarts() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var chosen = app.VisibleOrchids[0];
            var other = app.VisibleOrchids[1];
            await app.RecordSessionAsync(Pest, chosen, other);
            var before = ReadEvents(app.DatabasePath);
            var target = Assert.Single(before, row => row.OrchidId == chosen.Id);
            var kept = Assert.Single(before, row => row.OrchidId == other.Id);
            Assert.Equal(Pest, target.Entry with { EventId = null });
            Assert.Equal(Pest, kept.Entry with { EventId = null });
            AssertSession(ReadSessions(app.DatabasePath), chosen.Id, other.Id);
            await app.OpenActivityAsync();
            app.ExpandActivityGroup(0);
            app.SelectActivityMember(0, chosen);
            app.PreviewRemoval(chosen, target.Entry);
            await app.ConfirmEventChangeAsync();
            await app.ReopenAsync();
            await app.SelectOrchidAsync(chosen.Id);
            Assert.Empty(app.TimelineEntries);
            var removed = Assert.Single(ReadEvents(app.DatabasePath), row => row.OrchidId == chosen.Id);
            Assert.NotNull(removed.RemovedAt);
            Assert.Equal(target, removed with { RemovedAt = null });
            Assert.Contains(kept, ReadEvents(app.DatabasePath));
            await app.OpenActivityAsync();
            Assert.Equal(1, app.ActivityCount);
            app.AssertActivityEntry(0, other, kept.Entry);
            await app.OpenRecentlyRemovedAsync();
            Assert.Equal(1, app.RemovedCount);
            app.SelectRemovedEntry(0, chosen, target.Entry);
            app.PreviewRestoration(chosen, target.Entry);
            await app.ConfirmEventChangeAsync();

            await app.ReopenAsync();
            Assert.Equal(before, ReadEvents(app.DatabasePath));
            await app.SelectOrchidAsync(chosen.Id);
            app.AssertOnlyTimelineEvent(chosen, target.Entry);
            await app.OpenActivityAsync();
            Assert.Equal(1, app.ActivityCount);
            app.AssertCollapsedGroup(0, Pest.Kind, 2);
            app.ExpandActivityGroup(0);
            app.AssertActivityMembers(0, chosen, other);
            await app.OpenRecentlyRemovedAsync();
            app.AssertNothingRemoved();
        }, "Vanda", "Vanda");
}
