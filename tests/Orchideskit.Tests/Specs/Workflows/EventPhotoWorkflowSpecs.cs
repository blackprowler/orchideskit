using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class EventPhotoWorkflowSpecs
{
    [Theory]
    [InlineData("Bloom", "2022-05", "First spike", "")]
    [InlineData("Repotting", "2021", "", "")]
    [InlineData("Division", null, "Split in two", "")]
    [InlineData("General note", "2023-02-28", "Two new roots", "")]
    [InlineData("Fertilizing", "2024-06", "Half dose", "Grow")]
    [InlineData("Pest control", null, "", "")]
    public Task AttachWhileRecordingThenAddFromHistoryAndReturnToJustThatEventOnTheOlderVanda(
        string kind, string? date, string note, string fertilizer) =>
        CollectionAppDriver.RunWithSetupAsync(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            var first = Download(db, "first.jpg", Camera());
            var later = Download(db, "later.jpg", Camera(capture: "2020:03:04 08:09:10"));
            var draft = new HistoryEntry(null, kind, date, note, fertilizer);
            var plants = app.VisibleOrchids;
            await app.SelectOrchidAsync(5);
            app.BeginPhotographedEvent(draft);
            await app.ReviewDraftPhotosAsync(first);
            await app.FinishEventReviewAsync(1);
            await app.AssertEventAssignmentsAsync(draft, 1);
            Assert.Empty(ReadEvents(db));
            Assert.Empty(Rows(db));

            await app.SaveEventDraftAsync();
            var entry = Assert.Single(app.TimelineEntries);
            var id = CollectionAppDriver.RequireValue(entry.EventId);
            Assert.Equal(draft with { EventId = id }, entry);
            await app.AssertEventPicturesAsync(entry, 1);
            Assert.Equal(id, Assert.Single(Rows(db)).Event);
            var saved = Assert.Single(ReadEvents(db));
            Assert.Equal(5, saved.OrchidId);
            Assert.Equal(entry, saved.Entry);

            await app.ReviewHistoryPhotosAsync(entry, [later]);
            await app.FinishEventReviewAsync(1);
            await app.AssertEventPicturesAsync(entry, 2, returnToAction: true);
            await app.ReopenAsync();
            await app.SelectOrchidAsync(17);
            Assert.Empty(app.TimelineEntries);
            await app.SelectOrchidAsync(5);
            Assert.Equal(plants, app.VisibleOrchids);
            Assert.Equal(entry, Assert.Single(app.TimelineEntries));
            await app.AssertEventPicturesAsync(entry, 2);
            Assert.Equal(saved, Assert.Single(ReadEvents(db)));
            AssertTargets(db, id, id);
        });

    [Fact]
    public Task CancellingASecondPickerKeepsBothAssignmentsAndEscapingTheEditorDiscardsEverything() =>
        CollectionAppDriver.RunWithSetupAsync(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            var first = Download(db, "before.jpg", Camera());
            var second = Download(db, "after.png", Picture());
            var draft = new HistoryEntry(null, "Fertilizing", "2022-05", "Half strength", "Grow");
            await app.SelectOrchidAsync(5);
            app.BeginPhotographedEvent(draft);
            await app.ReviewDraftPhotosAsync(first, second);
            await app.FinishEventReviewAsync(2);
            await app.AssertEventAssignmentsAsync(draft, 2);
            await app.CancelEventPickerAsync();
            await app.AssertEventAssignmentsAsync(draft, 2);
            await app.CancelEventAsync();

            Assert.Equal(5L, app.SelectedOrchid?.Id);
            Assert.Empty(app.TimelineEntries);
            app.BeginPhotographedEvent(draft);
            await app.AssertEventAssignmentsAsync(draft, 0);
            await app.CancelEventAsync();
            await app.ReopenAsync();
            await app.SelectOrchidAsync(5);
            Assert.Empty(app.TimelineEntries);
            Assert.Empty(ReadEvents(db));
            Assert.Empty(Rows(db));
            Assert.Equal(Camera(), File.ReadAllBytes(first));
            Assert.Equal(Picture(), File.ReadAllBytes(second));
        });

    [Fact]
    public Task CancelAMixedReviewThenRejectAnUnreadableSelectionAndContinueWithJustTheReadablePictures() =>
        CollectionAppDriver.RunWithSetupAsync(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            var first = Download(db, "roots.jpg", Camera());
            var broken = Download(db, "broken.png", [1, 2, 3]);
            var last = Download(db, "bark.png", Picture());
            var draft = new HistoryEntry(null, "Repotting", "2023", "New medium");
            await app.SelectOrchidAsync(5);
            app.BeginPhotographedEvent(draft);
            await app.ReviewDraftPhotosAsync(first, broken, last);
            app.AssertUnreadableEventFile(broken);
            await app.FinishEventReviewAsync(0);
            await app.AssertEventAssignmentsAsync(draft, 0);

            await app.ReviewDraftPhotosAsync(broken);
            app.AssertUnreadableEventFile(broken, onlyFile: true);
            await app.FinishEventReviewAsync(0);
            await app.AssertEventAssignmentsAsync(draft, 0);
            Assert.Empty(ReadEvents(db));
            Assert.Empty(Rows(db));

            await app.ReviewDraftPhotosAsync(first, broken, last);
            app.AssertUnreadableEventFile(broken);
            await app.FinishEventReviewAsync(2);
            await app.AssertEventAssignmentsAsync(draft, 2);
            await app.SaveEventDraftAsync();
            var entry = Assert.Single(app.TimelineEntries);
            await app.AssertEventPicturesAsync(entry, 2);
            var id = CollectionAppDriver.RequireValue(entry.EventId);
            AssertTargets(db, id, id);
            var store = app.OpenStore();
            var rows = Rows(db);
            Assert.Equal(Camera(), File.ReadAllBytes(store.Original(rows[0].Id)));
            Assert.Equal(Picture(), File.ReadAllBytes(store.Original(rows[1].Id)));
        });

    [Fact]
    public Task ATemporarySourceFailureKeepsTheEventAndItsAssignmentsEditableForOneRetryWithoutPickingAgain() =>
        CollectionAppDriver.RunWithSetupAsync(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            var first = Download(db, "bud.jpg", Camera());
            var second = Download(db, "petal.png", Picture());
            var draft = new HistoryEntry(null, "Bloom", null, "White lip");
            await app.SelectOrchidAsync(5);
            app.BeginPhotographedEvent(draft);
            await app.ReviewDraftPhotosAsync(first, second);
            await app.FinishEventReviewAsync(2);
            await app.AssertEventAssignmentsAsync(draft, 2);

            File.Move(second, second + ".away");
            try
            {
                Assert.Contains("try again", await app.AttemptRejectedSaveAsync(), StringComparison.OrdinalIgnoreCase);
                await app.AssertEventAssignmentsAsync(draft, 2);
                Assert.Empty(ReadEvents(db));
                Assert.Empty(Rows(db));
            }
            finally
            {
                File.Move(second + ".away", second);
            }

            await app.SaveEventDraftAsync();
            Assert.Equal(1, app.EventPhotoPickerRequests);
            await app.ReopenAsync();
            await app.SelectOrchidAsync(5);
            var entry = Assert.Single(app.TimelineEntries);
            Assert.Equal(draft, entry with { EventId = null });
            await app.AssertEventPicturesAsync(entry, 2);
            var id = CollectionAppDriver.RequireValue(entry.EventId);
            AssertTargets(db, id, id);
            Assert.Equal(entry, Assert.Single(ReadEvents(db)).Entry);
        });

    [Fact]
    public Task SkipRepeatsOnAnotherEventAndWithinTheBatchThenAcceptThePendingCopyByName() =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var saved = Rows(db);
            var profileOnly = Download(db, "plant.jpg", Camera());
            var repeat = Download(db, "renamed.jpg", Camera());
            var otherBloom = Download(db, "different-name.png", Picture());
            var draft = new HistoryEntry(null, "General note", "2023-04", "Roots only");
            await app.SelectOrchidAsync(5);
            app.BeginPhotographedEvent(draft);
            await app.ReviewDraftPhotosAsync(profileOnly, repeat, otherBloom);
            app.AssertNoEventRepeat(profileOnly);
            app.AssertEventRepeat(repeat, include: false);
            app.AssertEventRepeat(otherBloom, include: false);
            await app.FinishEventReviewAsync(1);
            await app.AssertEventAssignmentsAsync(draft, 1);

            await app.ReviewDraftPhotosAsync(repeat);
            app.AssertEventRepeat(repeat, include: true);
            await app.FinishEventReviewAsync(1);
            await app.AssertEventAssignmentsAsync(draft, 2);
            Assert.Equal(saved, Rows(db));
            await app.SaveEventDraftAsync();
            var entry = Assert.Single(app.TimelineEntries, item => item.Kind == draft.Kind);
            await app.AssertEventPicturesAsync(entry, 2);
            var rows = Rows(db);
            Assert.Equal(saved, rows[..saved.Length]);
            var accepted = rows[saved.Length..];
            Assert.Equal([entry.EventId, entry.EventId], accepted.Select(row => row.Event));
            Assert.Equal(accepted[0].Digest, accepted[1].Digest);
            Assert.NotEqual(accepted[0].Key, accepted[1].Key);
        });

    [Fact]
    public Task SixPicturesStayWithTheirOwnNoteWhenAnotherBloomSharesItsDate() =>
        CollectionAppDriver.RunWithSetupAsync(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            await app.SelectOrchidAsync(5);
            await app.AddTimelineEventAsync("Bloom", "2022-05", "First spike");
            var first = Assert.Single(app.TimelineEntries);
            await app.AddTimelineEventAsync("Bloom", "2022-05", "Second spike");
            var second = Assert.Single(app.TimelineEntries, item => item.Note == "Second spike");
            var files = Enumerable.Range(1, 6).Select(index =>
                Download(db, $"flower-{index}.jpg", Camera((byte)index))).ToArray();
            await app.ReviewHistoryPhotosAsync(first, files);
            await app.FinishEventReviewAsync(6);
            await app.AssertEventPicturesAsync(first, 6, returnToAction: true);
            await app.AssertEventPicturesAsync(second, 0);
            app.AssertHistoryReflow(first, second);
            var id = CollectionAppDriver.RequireValue(first.EventId);
            AssertTargets(db, id, id, id, id, id, id);
        }, new(1280, 800));

    [Fact]
    public Task RepeatedAddsByKeyboardAndPointerReachTheRightNotelessBloomInArchive() =>
        CollectionAppDriver.RunWithSetupAsync(SeedMatchingBlooms, async app =>
        {
            var db = app.DatabasePath;
            var a = Download(db, "one.jpg", Camera());
            var b = Download(db, "two.png", Picture());
            var repeat = Download(db, "other-name.jpg", Camera());
            app.SwitchToArchive();
            await app.SelectOrchidAsync(5);
            var first = Assert.Single(app.TimelineEntries, entry => entry.EventId == 401);
            var second = Assert.Single(app.TimelineEntries, entry => entry.EventId == 4012);
            app.AssertAutomaticHistoryReadOnly();
            app.AssertDistinctPhotoTargets(first, second);
            var events = ReadEvents(db);
            await app.ReviewHistoryPhotosAsync(first, [a], keyboard: true);
            await app.FinishEventReviewAsync(1, keyboard: true);
            await app.AssertEventPicturesAsync(first, 1, returnToAction: true);
            await app.CancelEventPickerAsync(first);
            await app.AssertEventPicturesAsync(first, 1, returnToAction: true);
            await app.ReviewHistoryPhotosAsync(first, [b]);
            await app.FinishEventReviewAsync(0);
            await app.AssertEventPicturesAsync(first, 1, returnToAction: true);
            AssertTargets(db, 401);
            await app.ReviewHistoryPhotosAsync(first, [b]);
            await app.FinishEventReviewAsync(1);
            await app.AssertEventPicturesAsync(first, 2, returnToAction: true);
            await app.ReviewHistoryPhotosAsync(second, [repeat]);
            app.AssertEventRepeat(repeat, include: true);
            await app.FinishEventReviewAsync(1);
            await app.AssertEventPicturesAsync(second, 1, returnToAction: true);

            await app.ReopenAsync();
            app.SwitchToArchive();
            await app.SelectOrchidAsync(5);
            Assert.Equal("Archive", app.CurrentSection);
            Assert.Equal(5L, app.SelectedOrchid?.Id);
            app.AssertAutomaticHistoryReadOnly();
            app.AssertDistinctPhotoTargets(first, second);
            await app.AssertEventPicturesAsync(first, 2);
            await app.AssertEventPicturesAsync(second, 1);
            Assert.Equal(events, ReadEvents(db));
            AssertTargets(db, 401, 401, 4012);
            AssertOriginals(db, Camera(), Picture(), Camera());
            await app.StartCaptionEditAsync(second, keyboard: true, "");
            app.ChangeEventCaption(0, "Second bloom");
            await app.FinishCaptionEditAsync(second, save: true);
            Assert.Equal(["", "", "Second bloom"], Rows(db).Select(row => row.Caption));
            Assert.Equal(events, ReadEvents(db));
        });

    private static void SeedMatchingBlooms(string database)
    {
        SeedPair(database);
        Sql(database, """
            INSERT INTO events (id, orchid_id, kind, event_date, note, fertilizer) VALUES
                (401, 5, 'Bloom', '2022-05', '', ''), (4012, 5, 'Bloom', '2022-05', '', ''),
                (403, 17, 'Bloom', '2022-05', '', '');
            """);
        var store = new OrchidStore(database);
        Assert.True(store.Archive(5, "Sold", "2023", ""));
        Assert.True(store.Restore(5));
        Assert.True(store.Archive(5, "Given away", "2025", ""));
    }

    private static void AssertTargets(string database, params long[] expectedEvents)
    {
        var photos = Rows(database);
        Assert.Equal(expectedEvents.Select(id => (long?)id), photos.Select(photo => photo.Event));
        Assert.All(photos, photo =>
        {
            Assert.Equal(5, photo.Orchid);
            Assert.Null(photo.Main);
            Assert.Null(photo.Date);
            Assert.Empty(photo.Caption);
        });
    }
}
