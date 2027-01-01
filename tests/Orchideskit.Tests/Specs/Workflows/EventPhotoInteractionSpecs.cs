using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class EventPhotoInteractionSpecs
{
    private static readonly long[] OrchidVisitOrder = [5, 17, 5];

    [Theory]
    [InlineData(720, 600, false, true)]
    [InlineData(720, 600, true, false)]
    [InlineData(1280, 800, false, false)]
    [InlineData(1280, 800, true, true)]
    public Task GrowingDraftKeepsSaveAndCancelInReachAndHistoryReturnsToTheScrolledEvent(
        int width, int height, bool dark, bool keyboard) =>
        CollectionAppDriver.RunWithSetupAsync(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            var files = Enumerable.Range(1, 6).Select(n => Download(db, $"draft-{n}.jpg", Camera((byte)n))).ToArray();
            var store = app.OpenStore();
            var id = CollectionAppDriver.RequireValue(store.SaveEvent(5, new(null, "Bloom", "2022", "Older spike")));
            store.Import(5, id, [(files[0], null, "Old photo")]);
            for (var n = 1; n <= 10; n++)
                Assert.NotNull(store.SaveEvent(5, new(null, "Bloom", "2023", $"Newer spike {n}")));
            var saved = Rows(db);
            var events = ReadEvents(db);
            app.ShowHistoryTheme(dark);
            app.EnlargeProfileText();
            app.Search("Vanda");
            await app.SelectOrchidAsync(5);
            var draft = new HistoryEntry(null, "Bloom", "2024", "New flowers");
            app.BeginPhotographedEvent(draft);
            await app.ReviewDraftPhotosAsync(files);
            app.AssertEventRepeat(files[0], include: true);
            await app.FinishEventReviewAsync(6, keyboard);
            await app.AssertEventAssignmentsAsync(draft, 6);
            app.AssertDraftActionsReachable();
            await app.CancelEventAsync();

            var target = Assert.Single(app.TimelineEntries, entry => entry.EventId == id);
            await app.AssertEventPicturesAsync(target, 1);
            await app.CancelFromScrolledHistoryAsync(target, files[1], keyboard);
            Assert.Equal(events, ReadEvents(db));
            Assert.Equal(saved, Rows(db));
            AssertOriginals(db, Camera());
        }, new(width, height));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task FailedPreviewAfterCommitReloadsTheSavedOriginalWithoutPickingOrSavingAgain(bool fromHistory) =>
        CollectionAppDriver.RunWithSetupAsync(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            var source = Download(db, "flower.jpg", Camera(6));
            var draft = new HistoryEntry(null, "Bloom", "2022-05", "First spike");
            await app.SelectOrchidAsync(5);
            if (fromHistory)
            {
                await app.AddTimelineEventAsync(draft.Kind, draft.Date, draft.Note);
                await app.ReviewHistoryPhotosAsync(Assert.Single(app.TimelineEntries), [source]);
            }
            else
            {
                app.BeginPhotographedEvent(draft);
                await app.ReviewDraftPhotosAsync(source);
            }
            app.CaptionEventFile(source, "New bud");
            // Only the optimized directory is unavailable. The original and row can commit.
            var optimized = PreviewsFor(db);
            Directory.CreateDirectory(Path.GetDirectoryName(optimized)!);
            await File.WriteAllTextAsync(optimized, "Blocked");
            await app.FinishEventReviewAsync(1);
            if (!fromHistory)
                await app.SaveEventDraftAsync();
            await app.AssertSavedHistoryReloadAsync();
            var saved = Assert.Single(ReadEvents(db));
            var photo = Assert.Single(Rows(db));
            Assert.Equal(draft, saved.Entry with { EventId = null });
            Assert.Equal((5L, saved.Entry.EventId, "New bud"), (photo.Orchid, photo.Event, photo.Caption));
            Assert.Equal("Blocked", File.ReadAllText(optimized));
            File.Delete(source);
            File.Delete(optimized);
            await app.ReloadHistoryAsync();
            await app.AssertEventPicturesAsync(saved.Entry, 1);
            Assert.Equal(1, app.EventPhotoPickerRequests);
            await app.ReopenAsync();
            Assert.Equal(saved, Assert.Single(ReadEvents(db)));
            Assert.Equal(photo, Assert.Single(Rows(db)));
            AssertOriginals(db, Camera(6));
        });

    [Fact]
    public Task LosingHistoryAccessAsTheEditorClosesReloadsOneCommittedEventAndItsPhotos() =>
        CollectionAppDriver.RunWithSetupAsync(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            var draft = new HistoryEntry(null, "Fertilizing", "2022", "Half dose", "Grow");
            var first = Download(db, "before.jpg", Camera());
            var second = Download(db, "after.png", Picture());
            await app.SelectOrchidAsync(5);
            app.BeginPhotographedEvent(draft);
            await app.ReviewDraftPhotosAsync(first, second);
            await app.FinishEventReviewAsync(2);
            await app.AssertEventAssignmentsAsync(draft, 2);
            await app.SaveEventBeforeHistoryRefreshAsync(null, failRefresh: true);
            await app.AssertSavedHistoryReloadAsync();
            Assert.Empty(app.TimelineEntries);
            var saved = Assert.Single(ReadEvents(db));
            var photos = Rows(db);
            Assert.Equal(draft, saved.Entry with { EventId = null });
            Assert.Equal([saved.Entry.EventId, saved.Entry.EventId], photos.Select(row => row.Event));
            await app.ReloadHistoryAsync();
            await app.AssertEventPicturesAsync(Assert.Single(app.TimelineEntries), 2);
            Assert.Equal(1, app.EventPhotoPickerRequests);
            Assert.Equal(saved, Assert.Single(ReadEvents(db)));
            Assert.Equal(photos, Rows(db));
            AssertOriginals(db, Camera(), Picture());
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task PendingPickerAndSaveKeepTheLeaseAndIgnoreRepeatedCommandsAndClose(bool fromHistory) =>
        CollectionAppDriver.RunWithSetupAsync(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            var source = Download(db, "flower.jpg", Camera());
            var draft = new HistoryEntry(null, "Bloom", "2022", "One spike");
            await app.SelectOrchidAsync(5);
            if (fromHistory)
                await app.AddTimelineEventAsync(draft.Kind, draft.Date, draft.Note);
            else
                app.BeginPhotographedEvent(draft);

            var entry = app.TimelineEntries.SingleOrDefault();
            await app.HoldEventPickerAsync(entry, source);
            if (!fromHistory)
            {
                await app.FinishEventReviewAsync(1);
                await app.AssertEventAssignmentsAsync(draft, 1);
            }
            await app.RepeatEventSaveWhileBusyAsync(fromHistory);
            var saved = Assert.Single(app.TimelineEntries);
            Assert.Equal(draft, saved with { EventId = null });
            if (fromHistory)
                Assert.Equal(entry, saved);
            await app.AssertEventPicturesAsync(saved, 1, returnToAction: fromHistory);
            Assert.Equal(1, app.EventPhotoPickerRequests);
            await app.ReopenAsync(_ => Assert.False(app.HoldsCollectionLease));
            Assert.Equal(saved, Assert.Single(ReadEvents(db)).Entry);
            Assert.Equal(saved.EventId, Assert.Single(Rows(db)).Event);
            AssertOriginals(db, Camera());
        });

    [Fact]
    public Task SwitchingBetweenTwoVandasShowsOnlyThatOrchidsPicturesInImportOrder() =>
        MainPhotoSkia.RunAsync(CheckHistoryPicturesAsync);

    private static Task CheckHistoryPicturesAsync() =>
        CollectionAppDriver.RunWithSetupAsync(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            var store = app.OpenStore();
            var first = Download(db, "first.jpg", Camera());
            var other = Download(db, "other.jpg", Camera(6));
            var draft = new HistoryEntry(null, "Bloom", "2023", "Spring");
            var a = CollectionAppDriver.RequireValue(store.SaveEvent(5, draft));
            var b = CollectionAppDriver.RequireValue(store.SaveEvent(17, draft));
            store.Import(5, a, [(first, null, ""), (other, null, "")]);
            store.Import(17, b, [(other, null, "")]);
            var saved = Rows(db);
            foreach (var id in OrchidVisitOrder)
            {
                await app.OpenPhotoProfileByKeyboardAsync(id);
                var entry = Assert.Single(app.TimelineEntries);
                Assert.Equal(id == 5 ? a : b, entry.EventId);
                await app.AssertEventPicturesAsync(entry, id == 5 ? 2 : 1);
                if (id == 5)
                    app.AssertEventPixels(entry, 0, "RGBY");
                app.AssertEventPixels(entry, id == 5 ? 1 : 0, "BRYG");
                await app.AssertProfileSproutAsync();
            }
            Assert.Equal(saved, Rows(db));
        }, entryPoint: typeof(SkiaPhotoReview));
}
