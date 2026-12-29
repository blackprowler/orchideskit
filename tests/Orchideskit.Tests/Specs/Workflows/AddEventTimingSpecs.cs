using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class AddEventTimingSpecs
{
    [Theory]
    [InlineData("Add event")]
    [InlineData("Edit")]
    [InlineData("Add child")]
    public Task SavingADuplicateBlocksHistoryCommandsOnlyUntilTheNewOrchidIsSelected(string command) =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var original = Assert.Single(app.VisibleOrchids);
            if (command != "Add event")
                app.OpenStore().SaveEvent(original.Id, new(null, "Division", "2024", "Two shoots"));
            await app.SelectOrchidAsync(original.Id);
            var originalHistory = app.TimelineEntries;
            app.DraftOrchidName(original.Name);
            await app.OpenAndCancelHistoryActionAsync(original, command);
            Assert.Equal(original.Name, app.AddDraft);

            await app.AssertHistoryActionBlockedDuringAddAsync(original, command);
            var added = Assert.Single(app.VisibleOrchids, plant => plant.Id != original.Id);
            app.AssertSelectedProfile(added);
            Assert.Equal($"Added {added.Name} #{added.Id}.", app.StatusMessage);
            Assert.True(app.AddNameFocused);
            Assert.True(string.IsNullOrEmpty(app.AddDraft));
            Assert.Empty(app.TimelineEntries);
            app.AssertEventReceipt(canReview: false);
            await app.OpenAndCancelHistoryActionAsync(added, "Add event");

            await app.SelectOrchidAsync(original.Id);
            await app.OpenAndCancelHistoryActionAsync(original, command);
            await app.ReopenAsync();
            Assert.Equal([added, original], app.VisibleOrchids);
            await app.SelectOrchidAsync(added.Id);
            Assert.Empty(app.TimelineEntries);
            await app.SelectOrchidAsync(original.Id);
            Assert.Equal(originalHistory, app.TimelineEntries);
        }, "Vanda Blue");

    [Fact]
    public Task FailedAddRestoresEventEntryForTheOriginalAndKeepsTheNameForOneRetry() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var original = Assert.Single(app.VisibleOrchids);
            await app.SelectOrchidAsync(original.Id);
            Sql(app.DatabasePath, """
                CREATE TRIGGER reject_add BEFORE INSERT ON orchids
                BEGIN SELECT RAISE(ABORT, 'Save interrupted'); END;
                """);
            app.DraftOrchidName(original.Name);
            await app.AssertHistoryActionBlockedDuringAddAsync(original, "Add event");
            Assert.Contains("try again", app.StatusMessage, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(original, Assert.Single(app.OpenStore().List()));
            app.AssertSelectedProfile(original);
            Assert.True(app.AddNameFocused);
            Assert.Equal(original.Name, app.AddDraft);
            await app.OpenAndCancelHistoryActionAsync(original, "Add event");

            Sql(app.DatabasePath, "DROP TRIGGER reject_add;");
            await app.ClickAddOrchidAsync();
            await app.WaitForTimelineLoadedAsync();
            var added = Assert.Single(app.VisibleOrchids, plant => plant.Id != original.Id);
            Assert.Equal(original.Name, added.Name);
            app.AssertSelectedProfile(added);
            await app.ReopenAsync();
            Assert.Equal([added, original], app.VisibleOrchids);
            Assert.Empty(ReadSessions(app.DatabasePath));
        }, "Vanda Blue");

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public Task BloomConfirmationAndReviewBelongOnlyToTheSavedIdEvenWhenHistoryCannotRefresh(
        bool switchBeforeFeedback, bool failRefresh) =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var original = app.VisibleOrchids[1];
            var duplicate = app.VisibleOrchids[0];
            var bloom = new HistoryEntry(null, "Bloom", "2024-02", "First spike");
            await app.SelectOrchidAsync(original.Id);
            app.OpenTimelineEvent(original);
            app.FillSession(bloom);
            await app.SaveEventBeforeHistoryRefreshAsync(switchBeforeFeedback ? duplicate : null, failRefresh);

            var committed = ReadSessions(app.DatabasePath);
            AssertSession(committed, original.Id);
            var saved = bloom with { EventId = Assert.Single(committed).EventId };
            app.AssertSelectedProfile(switchBeforeFeedback ? duplicate : original);
            if (switchBeforeFeedback)
            {
                Assert.Empty(app.TimelineEntries);
                Assert.DoesNotContain("saved", app.TimelineMessage ?? "", StringComparison.OrdinalIgnoreCase);
            }
            else
                Assert.StartsWith($"Event saved for {original.Name} #{original.Id}.", app.TimelineMessage);
            app.AssertEventReceipt(canReview: !switchBeforeFeedback);
            if (failRefresh)
            {
                Assert.Empty(app.TimelineEntries);
                Assert.Contains("Reload History", app.TimelineMessage);
                await app.ReloadHistoryAsync();
            }

            if (switchBeforeFeedback)
            {
                Assert.Equal("No events yet.", app.TimelineMessage);
                app.AssertEventReceipt(canReview: false);
                await app.OpenActivityAsync();
            }
            else
            {
                app.AssertOnlyTimelineEvent(original, saved);
                await app.ReviewEntriesAsync(byKeyboard: false);
                app.AssertActivityFocus(0);
            }
            Assert.Equal(1, app.ActivityCount);
            app.AssertActivityEntry(0, original, saved);
            await app.ReopenAsync();
            await app.SelectOrchidAsync(duplicate.Id);
            Assert.Empty(app.TimelineEntries);
            Assert.Equal("No events yet.", app.TimelineMessage);
            app.AssertEventReceipt(canReview: false);
            await app.SelectOrchidAsync(original.Id);
            app.AssertOnlyTimelineEvent(original, saved);
            app.AssertEventReceipt(canReview: false);
            Assert.Equal(committed, ReadSessions(app.DatabasePath));
        }, "Vanda Blue", "Vanda Blue");
}
