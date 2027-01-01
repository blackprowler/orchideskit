using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class EventPhotoEditingSpecs
{
    [Fact]
    public Task RemovingOneDraftPictureReleasesItsDuplicateWarningAndLeavesTheOthersInReviewOrder() =>
        CollectionAppDriver.RunWithSetupAsync(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            var first = Download(db, "bud.jpg", Camera());
            var second = Download(db, "stem.png", Picture());
            var third = Download(db, "petal.jpg", Camera(6));
            var draft = new HistoryEntry(null, "Bloom", "2022-05", "First spike");
            await app.SelectOrchidAsync(5);
            app.BeginPhotographedEvent(draft);
            await app.ReviewDraftPhotosAsync(first, second, third);
            app.CaptionEventFile(first, "Closed bud");
            app.CaptionEventFile(second, "Discard me");
            await app.FinishEventReviewAsync(3);
            await app.AssertEventAssignmentsAsync(draft, 3);

            app.RemoveDraftPicture(1, keyboard: true);
            await app.AssertEventAssignmentsAsync(draft, 2);
            app.AssertDraftCaptions("Closed bud", absent: "Discard me");
            Assert.Empty(ReadEvents(db));
            Assert.Empty(Rows(db));
            AssertNoDebris(db);
            Assert.Equal(Picture(), File.ReadAllBytes(second));
            await app.ReviewDraftPhotosAsync(second);
            app.AssertNoEventRepeat(second);
            await app.FinishEventReviewAsync(0);
            await app.AssertEventAssignmentsAsync(draft, 2);
            await app.SaveEventDraftAsync();
            await app.ReopenAsync();
            await app.SelectOrchidAsync(5);
            var entry = Assert.Single(app.TimelineEntries);
            Assert.Equal(draft, entry with { EventId = null });
            await app.AssertEventPicturesAsync(entry, 2);
            Assert.All(Rows(db), row => Assert.Equal(entry.EventId, row.Event));
            Assert.Equal(["Closed bud", ""], Rows(db).Select(row => row.Caption));
            AssertOriginals(db, Camera(), Camera(6));
            Assert.Equal(Picture(), File.ReadAllBytes(second));
        });

    [Fact]
    public Task RemovingTheLastPictureAllowsSavingJustTheEvent() =>
        CollectionAppDriver.RunWithSetupAsync(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            var path = Download(db, "roots.png", Picture());
            var draft = new HistoryEntry(null, "Repotting", "2023", "Fresh bark");
            await app.SelectOrchidAsync(5);
            app.BeginPhotographedEvent(draft);
            await app.ReviewDraftPhotosAsync(path);
            await app.FinishEventReviewAsync(1);
            await app.AssertEventAssignmentsAsync(draft, 1);
            app.RemoveDraftPicture(0, keyboard: false);
            await app.AssertEventAssignmentsAsync(draft, 0);
            await app.SaveEventDraftAsync();
            await app.ReopenAsync();
            await app.SelectOrchidAsync(5);
            var entry = Assert.Single(app.TimelineEntries);
            Assert.Equal(draft, entry with { EventId = null });
            await app.AssertEventPicturesAsync(entry, 0);
            Assert.Empty(Rows(db));
            AssertNoDebris(db);
            Assert.Equal(Picture(), File.ReadAllBytes(path));
        });

    [Fact]
    public Task AChangedFileRequiresFreshReviewAndKeepsTheRestOfTheDraft() =>
        CollectionAppDriver.RunWithSetupAsync(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            var first = Download(db, "roots.jpg", Camera());
            var second = Download(db, "pot.jpg", Camera(3));
            var draft = new HistoryEntry(null, "Repotting", null, "Trimmed one root");
            await app.SelectOrchidAsync(5);
            app.BeginPhotographedEvent(draft);
            await app.ReviewDraftPhotosAsync(first, second);
            app.CaptionEventFile(first, "Keep these roots");
            await app.FinishEventReviewAsync(2);
            await app.AssertEventAssignmentsAsync(draft, 2);
            File.WriteAllBytes(second, Camera(6));
            await app.RejectChangedEventSourceAsync("pot.jpg");
            await app.AssertEventAssignmentsAsync(draft, 2);
            Assert.Empty(ReadEvents(db));
            Assert.Empty(Rows(db));
            AssertNoDebris(db);

            app.RemoveDraftPicture(1, keyboard: false);
            await app.ReviewDraftPhotosAsync(second);
            app.AssertNoEventRepeat(second);
            await app.FinishEventReviewAsync(1);
            await app.SaveEventDraftAsync();
            await app.ReopenAsync();
            await app.SelectOrchidAsync(5);
            var entry = Assert.Single(app.TimelineEntries);
            Assert.Equal(draft, entry with { EventId = null });
            await app.AssertEventPicturesAsync(entry, 2);
            Assert.Equal(["Keep these roots", ""], Rows(db).Select(row => row.Caption));
            AssertOriginals(db, Camera(), Camera(6));
        });

    [Fact]
    public Task TheSameFilenameAndAnotherVandasEventAlbumDoNotMakeADuplicate() =>
        CollectionAppDriver.RunWithSetupAsync(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            var source = Download(db, "flower.jpg", Camera());
            var store = app.OpenStore();
            var other = CollectionAppDriver.RequireValue(store.SaveEvent(17, new(null, "Bloom", "2022", "")));
            store.Import(17, other, [(source, null, "White basket")]);
            var saved = Assert.Single(Rows(db));
            await app.SelectOrchidAsync(5);
            await app.AddTimelineEventAsync("Bloom", "2022");
            var entry = Assert.Single(app.TimelineEntries);
            await app.ReviewHistoryPhotosAsync(entry, [source]);
            app.AssertNoEventRepeat(source);
            await app.FinishEventReviewAsync(1);
            await app.AssertEventPicturesAsync(entry, 1, returnToAction: true);
            File.WriteAllBytes(source, Camera(6));
            await app.ReviewHistoryPhotosAsync(entry, [source]);
            app.AssertNoEventRepeat(source);
            app.CaptionEventFile(source, "New picture");
            await app.FinishEventReviewAsync(1);
            await app.AssertEventPicturesAsync(entry, 2, returnToAction: true);
            var rows = Rows(db);
            Assert.Equal(saved, rows[0]);
            Assert.All(rows[1..], row => Assert.Equal((5L, entry.EventId), (row.Orchid, row.Event)));
            Assert.Equal(["White basket", "", "New picture"], rows.Select(row => row.Caption));
            AssertOriginals(db, Camera(), Camera(), Camera(6));
        });

    [Fact]
    public Task CaptionsCanBeCancelledEditedAndClearedIndependentlyOnAnArchivedEventAfterRestart() =>
        CollectionAppDriver.RunWithSetupAsync(db =>
        {
            SeedAlbum(db);
            var store = new OrchidStore(db);
            var copy = Download(db, "same.png", Picture());
            var uncaptioned = Download(db, "bud.jpg", Camera(3));
            store.Import(5, 40, [(copy, null, "Second copy"), (uncaptioned, null, "")]);
            Assert.True(store.Archive(5, "Sold", "2025", ""));
        }, async app =>
        {
            var db = app.DatabasePath;
            var before = Rows(db);
            var events = ReadEvents(db);
            var plants = app.OpenStore().ListAll();
            app.SwitchToArchive();
            await app.SelectOrchidAsync(5);
            var entry = Assert.Single(app.TimelineEntries, item => item.EventId == 40);
            await app.StartCaptionEditAsync(entry, keyboard: true, "Bloom caption", "Second copy", "");
            app.ChangeEventCaption(1, "Discard");
            await app.FinishCaptionEditAsync(entry, save: false);
            Assert.Equal(before, Rows(db));

            await app.StartCaptionEditAsync(entry, keyboard: false, "Bloom caption", "Second copy", "");
            app.ChangeEventCaption(1, "Open flower");
            await app.FinishCaptionEditAsync(entry, save: true);
            before[4] = before[4] with { Caption = "Open flower" };
            Assert.Equal(before, Rows(db));
            await app.ReopenAsync();
            app.SwitchToArchive();
            await app.SelectOrchidAsync(5);
            await app.StartCaptionEditAsync(entry, keyboard: true, "Bloom caption", "Open flower", "");
            app.ChangeEventCaption(1, "");
            await app.FinishCaptionEditAsync(entry, save: true);
            before[4] = before[4] with { Caption = "" };
            await app.ReopenAsync();
            app.SwitchToArchive();
            await app.SelectOrchidAsync(5);
            await app.StartCaptionEditAsync(entry, keyboard: false, "Bloom caption", "", "");
            await app.FinishCaptionEditAsync(entry, save: false);
            Assert.Equal(before, Rows(db));
            Assert.Equal(events, ReadEvents(db));
            Assert.Equal(plants, app.OpenStore().ListAll());
            AssertOriginals(db, Camera(), Picture(), Picture(), Camera(), Picture(), Camera(3));
        });

    [Fact]
    public Task AnInterruptedCaptionBatchKeepsBothChangesForOneRetryOnTheExactEvent() =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var second = Download(db, "another.png", Picture());
            app.OpenStore().Import(5, 40, [(second, null, "Other")]);
            var saved = Rows(db);
            var events = ReadEvents(db);
            await app.SelectOrchidAsync(5);
            var entry = Assert.Single(app.TimelineEntries, item => item.EventId == 40);
            await app.StartCaptionEditAsync(entry, keyboard: false, "Bloom caption", "Other");
            app.ChangeEventCaption(0, "Early");
            app.ChangeEventCaption(1, "Late");
            Sql(db, """
                CREATE TRIGGER reject_caption AFTER UPDATE OF caption ON photos WHEN NEW.caption = 'Late'
                    BEGIN SELECT RAISE(ABORT, 'Interrupted caption batch'); END;
                """);
            await app.RejectPhotoSaveAsync("try again");
            app.AssertEventCaptions("Early", "Late");
            Assert.Equal(saved, Rows(db));
            Sql(db, "DROP TRIGGER reject_caption;");
            await app.FinishCaptionEditAsync(entry, save: true);
            await app.ReopenAsync();
            saved[2] = saved[2] with { Caption = "Early" };
            saved[4] = saved[4] with { Caption = "Late" };
            Assert.Equal(saved, Rows(db));
            Assert.Equal(events, ReadEvents(db));
            AssertNoDebris(db);
        });
}
