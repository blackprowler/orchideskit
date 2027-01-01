using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;
using static Orchideskit.Tests.Specs.Workflows.EventPhotoCorrectionScenario;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class EventViewerActionSpecs
{
    // The middle photo is cropped and has a separately accepted copy in the same Bloom.
    private static async Task<HistoryEntry> OpenMiddleAsync(CollectionAppDriver app, bool keyboard = true)
    {
        await app.OpenPhotoProfileByKeyboardAsync(5);
        var bloom = Entry(app);
        await app.EnterHistoryDiaryAsync(bloom, 3, preview: 1, keyboard);
        await app.AssertEventDiaryAsync(bloom, numbered: true);
        app.AssertEventPictureLabel(2, 3, "Opened today");
        return bloom;
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public Task EditJustTheSecondCaptionThenCancelRemovalAndReturnToThatHistoryPicture(bool keyboard, bool archive) =>
        Run(archive ? SeedArchive : SeedHistory, async app =>
        {
            app.SetDiaryDisplay(dark: archive, larger: true);
            if (archive)
                app.SwitchToArchive();
            var bloom = await OpenMiddleAsync(app, keyboard);
            var db = app.DatabasePath;
            var saved = Rows(db);
            var events = ReadEvents(db);
            var files = ManagedFiles(db);
            await app.EditEventViewerPhotoAsync(bloom, 5, "Opened today", keyboard);
            app.ChangeEventCaption(0, "Discard");
            await app.CancelEventViewerDialogAsync("Edit photo", keyboard);
            app.AssertEventPictureLabel(2, 3, "Opened today");
            Assert.Equal(saved, Rows(db));

            await app.EditEventViewerPhotoAsync(bloom, 5, "Opened today", keyboard);
            app.ChangeEventCaption(0, "Lip detail");
            await app.SaveEventCorrectionAsync("Save changes", keyboard);
            app.AssertEventViewerActionFocused("Edit photo");
            await app.AssertEventDiaryAsync(bloom, numbered: true);
            app.AssertEventPictureLabel(2, 3, "Lip detail");
            await app.ReviewDiaryEventRemovalAsync(5, keyboard);
            await app.CancelDiaryEventRemovalAsync(keyboard);
            app.AssertEventPictureLabel(2, 3, "Lip detail");
            await app.ReturnToHistoryAsync(bloom, 3, preview: 1, keyboard);
            saved[4] = saved[4] with { Caption = "Lip detail" };
            Assert.Equal(saved, Rows(db));
            Assert.Equal(events, ReadEvents(db));
            Assert.Equal(files, ManagedFiles(db));
            AssertPicture(app.OpenStore().Preview(5), 32, 48, "BRYG");
        }, new(720, 600));

    [Fact]
    public Task AnInterruptedCaptionSaveKeepsTheDraftForRetryAndTheUndatedEventStaysUndated() =>
        Run(db =>
        {
            SeedAlbum(db);
            var file = Download(db, "undated.jpg", Camera(6));
            new OrchidStore(db).Import(5, 41, [(file, null, "Before")]);
        }, async app =>
        {
            var db = app.DatabasePath;
            await app.OpenPhotoProfileByKeyboardAsync(5);
            var bloom = Entry(app, 41);
            var saved = Rows(db);
            var events = ReadEvents(db);
            await app.EnterHistoryDiaryAsync(bloom, 1, preview: 0, keyboard: true);
            await app.AssertEventDiaryAsync(bloom);
            await app.EditEventViewerPhotoAsync(bloom, 5, "Before", keyboard: true);
            app.ChangeEventCaption(0, "New roots");
            Sql(db, """
                CREATE TRIGGER reject_caption AFTER UPDATE OF caption ON photos
                    BEGIN SELECT RAISE(ABORT, 'Interrupted caption save'); END;
                """);
            await app.RejectPhotoSaveAsync("try again");
            app.AssertEventCaptions("New roots");
            Assert.Equal(saved, Rows(db));
            Sql(db, "DROP TRIGGER reject_caption;");
            await app.SaveEventCorrectionAsync("Save changes", keyboard: true);
            await app.AssertEventDiaryAsync(bloom);
            app.AssertEventPictureLabel(1, 1, "New roots");
            saved[4] = saved[4] with { Caption = "New roots" };
            Assert.Equal(saved, Rows(db));
            Assert.Equal(events, ReadEvents(db));
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task AnOpenCaptionEditorCannotWriteThroughAMoveOrSameIdReplacement(bool replace) =>
        Run(SeedHistory, async app =>
        {
            var bloom = await OpenMiddleAsync(app);
            var db = app.DatabasePath;
            await app.EditEventViewerPhotoAsync(bloom, 5, "Opened today", keyboard: true);
            app.ChangeEventCaption(0, "Stale edit");
            var store = app.OpenStore();
            var target = Assert.Single(store.EventPictures(5), photo => photo.Id == 5);
            if (replace)
            {
                var file = Download(db, "replacement.jpg", Camera(6));
                Assert.Equal((true, false), store.ChangePicture(5, target, store.ReviewReplacement(5, 40, file)));
            }
            else
                Assert.True(store.MovePicture(5, target, 44));
            var changed = Rows(db);
            var files = ManagedFiles(db);
            await app.RejectPhotoSaveAsync("reopen");
            app.AssertEventCaptions("Stale edit");
            await app.CancelEventViewerDialogAsync("Edit photo", keyboard: true);
            Assert.Equal(changed, Rows(db));
            Assert.Equal(files, ManagedFiles(db));
        });

    [Fact]
    public Task ReplacingTheOpeningPictureRefreshesTheSameTileAndReturnsToTheSourceCount() =>
        MainPhotoSkia.RunAsync(ReplaceMiddleAsync);

    private static Task ReplaceMiddleAsync() =>
        Run(SeedHistory, async app =>
        {
            var bloom = await OpenMiddleAsync(app);
            var db = app.DatabasePath;
            var saved = Rows(db);
            var events = ReadEvents(db);
            var portrait = Picture(width: 480, height: 960);
            var path = Download(db, "portrait.png", portrait);
            await app.ReviewEventViewerReplacementAsync(5, path, keyboard: false);
            app.AssertCorrectionPixels("RGBY", confirmation: true);
            await app.CancelEventViewerDialogAsync("Replace photo", keyboard: false);
            app.AssertDiaryEventPixels(32, 48, "BRYG");
            Assert.Equal(saved, Rows(db));
            await app.OpenEventGalleryAsync(3, 1, "Opened today", keyboard: true);
            app.AssertEventTilePixels(1, "BRYG");
            app.ActivateEventTile(1, keyboard: true);
            await app.AssertEventDiaryAsync(bloom, numbered: true);
            await app.ReviewEventViewerReplacementAsync(5, path, keyboard: true);
            await app.SaveEventCorrectionAsync("Replace", keyboard: true);
            app.AssertEventViewerActionFocused("Replace photo");
            await app.AssertEventDiaryAsync(bloom, numbered: true);
            app.AssertEventPictureLabel(2, 3, "Opened today");
            app.AssertDiaryEventPixels(480, 960, "RGBY");
            await app.OpenEventGalleryAsync(3, 1, "Opened today", keyboard: true);
            app.AssertEventTilePixels(1, "RGBY");
            app.ShowCurrentEventPhoto(keyboard: true);
            await app.ReturnToHistoryAsync(bloom, 3, preview: null);
            app.AssertEventPixels(bloom, 1, "RGBY");
            var current = Rows(db);
            Assert.NotEqual(saved[4].Key, current[4].Key);
            saved[4] = saved[4] with { Key = current[4].Key, Digest = current[4].Digest };
            Assert.Equal(saved, current);
            Assert.Equal(events, ReadEvents(db));
            Assert.Equal(portrait, File.ReadAllBytes(app.OpenStore().Original(5)));
        }, entryPoint: typeof(SkiaPhotoReview));
}
