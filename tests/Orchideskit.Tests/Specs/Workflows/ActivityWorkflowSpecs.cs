using Avalonia;
using Avalonia.Styling;
using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class ActivityWorkflowSpecs
{
    private static HistoryEntry Feeding => new(null, "Fertilizing", "2024-02", "Half dose", "Grow");

    [Theory]
    [InlineData(720, 600, true)]
    [InlineData(1280, 800, false)]
    public Task ActivityOpensBetweenMyOrchidsAndArchiveAndTheHeadingFollowsTheCurrentSection(
        int width, int height, bool largeDark) =>
        CollectionAppDriver.RunWithSetupAsync(path =>
        {
            var store = new OrchidStore(path);
            store.SaveEvent(store.Add("Vanda").Id, Feeding);
        }, async app =>
        {
            app.Window.RequestedThemeVariant = largeDark ? ThemeVariant.Dark : ThemeVariant.Light;
            if (largeDark)
            {
                var resources = CollectionAppDriver.Require(Application.Current).Resources;
                resources["SectionSize"] = 22d;
                resources["CaptionSize"] = 17d;
                app.Window.UpdateLayout();
            }

            var plant = Assert.Single(app.VisibleOrchids);
            app.AssertSectionNavigation("My orchids");
            await app.OpenActivityAsync();
            app.AssertSectionNavigation("Activity");
            app.AssertActivityEntry(0, plant, Feeding);
            app.SwitchToArchive();
            app.AssertSectionNavigation("Archive");
            await app.OpenActivityAsync();
            app.AssertSectionNavigation("Activity");
            app.AssertActivityEntry(0, plant, Feeding);
            app.SwitchToMyOrchids();
            app.AssertSectionNavigation("My orchids");
        }, new(width, height));

    [Fact]
    public Task EmptyActivityExplainsThatThereAreNoEventsUntilTheFirstRecording() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var plant = Assert.Single(app.VisibleOrchids);
            await app.OpenEmptyActivityAsync();
            app.SwitchToMyOrchids();
            await app.SelectOrchidAsync(plant.Id);
            await app.AddTimelineEventAsync(Feeding.Kind, Feeding.Date, Feeding.Note, Feeding.Fertilizer);

            await app.OpenActivityAsync();
            Assert.Equal(1, app.ActivityCount);
            app.AssertActivityEntry(0, plant, Feeding);
        }, "Alba");

    [Fact]
    public Task FailedActivityReadHidesEarlierResultsAndReloadShowsTheCurrentEntriesExactlyOnce() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var first = app.VisibleOrchids[0];
            var second = app.VisibleOrchids[1];
            var recorded = new DateTime(2025, 4, 4, 9, 10, 11, DateTimeKind.Utc);
            SeedSession(app.DatabasePath, recorded, Feeding, first);
            await app.OpenActivityAsync();
            Assert.Equal(1, app.ActivityCount);
            app.AssertActivityEntry(0, first, Feeding);
            app.SwitchToMyOrchids();

            try
            {
                TakeDatabaseOffline(app.DatabasePath);
                await app.OpenActivityExpectingReadFailureAsync(Feeding.Note);
            }
            finally
            {
                RestoreDatabaseAccess(app.DatabasePath);
            }

            // A cached result would miss both a correction and a new recording.
            var store = app.OpenStore();
            var corrected = Assert.Single(store.History(first.Id)) with { Note = "Quarter dose" };
            Assert.Equal(corrected.EventId, store.SaveEvent(first.Id, corrected));
            var bloom = new HistoryEntry(null, "Bloom", "2024", "New spike");
            SeedSession(app.DatabasePath, recorded.AddMinutes(1), bloom, second);
            var beforeRetry = ReadSessions(app.DatabasePath);

            await app.ReloadActivityAsync();
            Assert.Equal(2, app.ActivityCount);
            app.AssertActivityEntry(0, second, bloom);
            app.AssertActivityEntry(1, first, corrected);
            Assert.DoesNotContain(Feeding.Note, app.ActivityText(1));
            await app.ReopenAsync();
            Assert.Equal(beforeRetry, ReadSessions(app.DatabasePath));
            Assert.Equal(corrected, Assert.Single(app.OpenStore().History(first.Id)));
            Assert.Equal(bloom, Assert.Single(app.OpenStore().History(second.Id)) with { EventId = null });
        }, "Alba", "Vanda");

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public Task ReviewEntriesFocusesTheExactSaveEvenAfterAnotherSaveForSameNameOrchids(
        bool several, bool sameRecipients) =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var plants = app.VisibleOrchids;
            Orchid[] saved = several ? [plants[0], plants[1]] : [plants[0]];
            if (several)
            {
                app.BeginOrchidSelection();
                foreach (var plant in saved)
                    app.ClickChoice(plant);
                app.Search("missing");
                app.OpenSelectionEvent(saved.Length);
                app.FillSession(Feeding);
                await app.SaveSessionAsync(saved.Length);
            }
            else
            {
                await app.SelectOrchidAsync(saved[0].Id);
                await app.AddTimelineEventAsync(Feeding.Kind, Feeding.Date, Feeding.Note, Feeding.Fertilizer);
            }
            var committed = ReadSessions(app.DatabasePath);
            var recorded = AssertSession(committed, saved.Select(p => p.Id).ToArray());

            // Even the newest save with the very same IDs and details is the wrong destination.
            Orchid[] others = several ? [plants[1], plants[2]] : [plants[2]];
            var later = sameRecipients ? saved : others;
            SeedSession(app.DatabasePath, recorded.AddMinutes(1), Feeding, later);
            var beforeReview = ReadSessions(app.DatabasePath);
            var intervening = beforeReview[committed.Length..];
            Assert.NotEqual(committed[0].SessionId, intervening[0].SessionId);
            var newer = AssertSession(intervening, later.Select(p => p.Id).ToArray());
            Assert.True(newer > recorded);

            await app.ReviewEntriesAsync(byKeyboard: several);
            Assert.Equal(2, app.ActivityCount);
            app.AssertActivityFocus(1);
            app.AssertRecordedAt(0, newer);
            app.AssertRecordedAt(1, recorded);
            if (several)
            {
                app.AssertActivityMembers(1, saved);
                app.AssertCollapsedGroup(0, Feeding.Kind, later.Length);
            }
            else
            {
                app.AssertActivityEntry(1, saved[0], Feeding);
                app.AssertActivityEntry(0, later[0], Feeding);
            }
            await app.ReopenAsync();
            Assert.Equal(beforeReview, ReadSessions(app.DatabasePath));
        }, "Vanda Blue", "Vanda Blue", "Vanda Blue");

    [Fact]
    public Task AFailedHistoryReadAfterCommitStillLetsMeReviewTheSavedGroupWithoutAnotherWrite() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var plants = app.VisibleOrchids.ToArray();
            app.BeginOrchidSelection();
            foreach (var plant in plants)
                app.ClickChoice(plant);
            app.OpenSelectionEvent(plants.Length);
            app.FillSession(Feeding);
            try
            {
                // The editor closes after commit, before the first History read.
                await app.SaveSessionAsync(plants.Length, onClosing: () => TakeDatabaseOffline(app.DatabasePath));
                Assert.Contains("Reload History", app.TimelineMessage);
                Assert.Empty(app.TimelineEntries);
            }
            finally
            {
                RestoreDatabaseAccess(app.DatabasePath);
            }

            var committed = ReadSessions(app.DatabasePath);
            AssertSession(committed, plants[0].Id, plants[1].Id);
            await app.ReviewEntriesAsync(byKeyboard: false);
            Assert.Equal(1, app.ActivityCount);
            app.AssertActivityFocus(0);
            app.AssertActivityMembers(0, plants);
            await app.ReopenAsync();
            Assert.Equal(committed, ReadSessions(app.DatabasePath));
        }, "Alba", "Vanda");

    private static void TakeDatabaseOffline(string path)
    {
        File.Move(path, path + ".offline");
        Directory.CreateDirectory(path);
    }

    private static void RestoreDatabaseAccess(string path)
    {
        if (!File.Exists(path + ".offline"))
            return;
        if (Directory.Exists(path))
            Directory.Delete(path);
        File.Move(path + ".offline", path);
    }

    [Fact]
    public Task IdenticalSessionsShowTheLaterRecordingFirstEvenWhenItsEventIdsAreLower() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var plants = app.VisibleOrchids.ToArray();
            var later = new DateTime(2025, 3, 16, 23, 59, 49, DateTimeKind.Utc);
            var earlier = later.AddMinutes(-11);
            SeedSession(app.DatabasePath, later, Feeding, plants);
            SeedSession(app.DatabasePath, earlier, Feeding, plants);

            await app.OpenActivityAsync();
            Assert.Equal(2, app.ActivityCount);
            app.AssertGroupRecording(0, later);
            app.AssertGroupRecording(1, earlier);
            for (var index = 0; index < 2; index++)
            {
                app.AssertCollapsedGroup(index, Feeding.Kind, 2);
                app.ClickActivityGroup(index);
                app.AssertActivityMembers(index, plants);
                app.AssertCollapsedGroup(1 - index, Feeding.Kind, 2);
                app.ClickActivityGroup(index);
                app.AssertCollapsedGroup(index, Feeding.Kind, 2);
            }
        }, "Vanda Blue", "Alba");

    [Fact]
    public Task LocalMinuteLabelsHideSecondsButTheFullUtcInstantOrdersSavesWithinThatMinute() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var plants = app.VisibleOrchids;
            Orchid[] oldest = [plants[0], plants[1]];
            Orchid[] middle = [plants[1], plants[2]];
            Orchid[] newest = [plants[2], plants[0]];
            var instant = new DateTime(2025, 6, 12, 23, 58, 59, DateTimeKind.Utc).AddTicks(1234567);
            // A tick apart, in neither chronological nor reverse chronological insertion order.
            SeedSession(app.DatabasePath, instant.AddTicks(-1), Feeding, oldest);
            SeedSession(app.DatabasePath, instant.AddTicks(1), Feeding, newest);
            SeedSession(app.DatabasePath, instant, Feeding, middle);
            var precise = ReadSessions(app.DatabasePath);

            await app.OpenActivityAsync();
            Assert.Equal(3, app.ActivityCount);
            Orchid[][] expected = [newest, middle, oldest];
            for (var index = 0; index < expected.Length; index++)
            {
                app.AssertGroupRecording(index, instant);
                app.ClickActivityGroup(index);
                app.AssertActivityMembers(index, expected[index]);
                app.ClickActivityGroup(index);
            }

            await app.ReopenAsync();
            Assert.Equal(precise, ReadSessions(app.DatabasePath));
        }, "Vanda", "Vanda", "Vanda");

    [Fact]
    public Task EqualRecordingInstantsDoNotMergeOverlappingSessionsOrExchangeSameNamePlants() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var plants = app.VisibleOrchids;
            Orchid[] first = [plants[0], plants[1]];
            Orchid[] second = [plants[0], plants[2], plants[3]];
            var instant = new DateTime(2025, 4, 4, 9, 10, 11, DateTimeKind.Utc);
            SeedSession(app.DatabasePath, instant, Feeding, first);
            SeedSession(app.DatabasePath, instant, Feeding, second);
            // A correction on one timeline must not split that member from the session.
            var store = app.OpenStore();
            var entry = Assert.Single(store.History(plants[3].Id));
            Assert.Equal(entry.EventId, store.SaveEvent(plants[3].Id, entry with { Note = "Full dose" }));

            await app.OpenActivityAsync();
            Assert.Equal(2, app.ActivityCount);
            // Tied instants may appear in either order.
            var pair = app.ActivityText(0).Contains("2 orchids", StringComparison.Ordinal) ? 0 : 1;
            app.AssertCollapsedGroup(pair, Feeding.Kind, 2);
            app.AssertCollapsedGroup(1 - pair, Feeding.Kind, 3);
            app.ClickActivityGroup(pair);
            app.AssertActivityMembers(pair, first);
            app.ClickActivityGroup(pair);
            app.ClickActivityGroup(1 - pair);
            app.AssertActivityMembers(1 - pair, second);
            Assert.Contains("Full dose", app.ActivityText(1 - pair));
        }, "Vanda Blue", "Vanda Blue", "Vanda Blue", "Alba");

    [Fact]
    public Task TodaysBackdatedBloomLeadsActivityButStaysBelowTheLaterEventOnTheTimeline() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var plant = Assert.Single(app.VisibleOrchids);
            var repot = new HistoryEntry(null, "Repotting", "2024-03", "Bark");
            var bloom = new HistoryEntry(null, "Bloom", "2021", "First spike");
            SeedSession(app.DatabasePath, new DateTime(2024, 4, 5, 5, 30, 45, DateTimeKind.Utc), repot, plant);
            await app.SelectOrchidAsync(plant.Id);
            await app.AddTimelineEventAsync(bloom.Kind, bloom.Date, bloom.Note);
            Assert.Equal(["Repotting", "Bloom"], app.TimelineEntries.Select(e => e.Kind));
            var rows = ReadSessions(app.DatabasePath);

            await app.OpenActivityAsync();
            Assert.Equal(2, app.ActivityCount);
            app.AssertActivityEntry(0, plant, bloom);
            app.AssertRecordedAt(0, AssertSession([rows[1]], plant.Id));
            app.AssertActivityEntry(1, plant, repot);
            app.AssertRecordedAt(1, AssertSession([rows[0]], plant.Id));
        }, "Alba");

    [Fact]
    public Task EarlierEntriesStayIndividualWithUnknownRecordingTimesOrMatchingTimesWithoutSessionIds() =>
        CollectionAppDriver.RunWithSetupAsync(path =>
        {
            var store = new OrchidStore(path);
            store.Add("Vanda");
            store.Add("Vanda");
            Sql(path, """
                INSERT INTO events (orchid_id, kind, event_date, note, fertilizer, recorded_at) VALUES
                    (1, 'Bloom', '2024-03', 'East', '', '2025-03-12T10:14:37.0000000Z'),
                    (2, 'Bloom', '2024-03', 'West', '', '2025-03-12T10:14:37.0000000Z'),
                    (1, 'Bloom', '2025-05', 'North', '', NULL),
                    (2, 'Bloom', '2025-05', 'South', '', NULL);
                """);
        }, async app =>
        {
            var plants = app.VisibleOrchids;
            await app.OpenActivityAsync();
            Assert.Equal(4, app.ActivityCount);
            foreach (var plant in plants)
            {
                foreach (var entry in app.OpenStore().History(plant.Id))
                {
                    var index = Assert.Single(Enumerable.Range(0, 4), i => app.ActivityText(i).Contains(entry.Note));
                    app.AssertActivityEntry(index, plant, entry);
                    if (entry.Date == "2025-05")
                    {
                        Assert.Contains("Recording time unknown", app.ActivityText(index));
                        Assert.DoesNotMatch(@"\b\d{1,2}:\d{2}\b", app.ActivityText(index));
                    }
                    else
                        app.AssertRecordedAt(index, new DateTime(2025, 3, 12, 10, 14, 37, DateTimeKind.Utc));
                }
            }
        });

    [Fact]
    public Task ArchiveAndRestoreStayOnTheTimelineAndRecordedEventsOnArchivedPlantsStayInActivity() =>
        CollectionAppDriver.RunWithSetupAsync(path =>
        {
            var store = new OrchidStore(path);
            var plant = store.Add("Vanda");
            store.SaveEvent(plant.Id, Feeding);
            Assert.True(store.Archive(plant.Id, "Sold", "2024", "First archive"));
            Assert.True(store.Restore(plant.Id));
            Assert.True(store.Archive(plant.Id, "Other", null, "Second archive"));
        }, async app =>
        {
            app.SwitchToArchive();
            var plant = Assert.Single(app.VisibleOrchids);
            await app.SelectOrchidAsync(plant.Id);
            var history = app.TimelineEntries;
            Assert.Contains(history, entry => entry.Kind == "Restored");
            Assert.Equal(2, history.Count(entry => entry.Kind.StartsWith("Archived:", StringComparison.Ordinal)));

            await app.OpenActivityAsync();
            Assert.Equal(1, app.ActivityCount);
            app.AssertActivityEntry(0, plant, Feeding);
            Assert.DoesNotContain("Archived:", app.ActivityText(0));
            Assert.DoesNotContain("Restored", app.ActivityText(0));
            await app.ReopenAsync();
            Assert.Empty(app.VisibleOrchids);
            app.SwitchToArchive();
            Assert.Equal(plant, Assert.Single(app.VisibleOrchids));
            await app.SelectOrchidAsync(plant.Id);
            Assert.Equal(history, app.TimelineEntries);
        });
}
