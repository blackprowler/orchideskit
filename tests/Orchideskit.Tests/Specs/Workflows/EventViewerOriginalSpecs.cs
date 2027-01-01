using Avalonia;
using Orchideskit.Tests.Harness;
using Orchideskit.Tests.Specs.Persistence;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableBackupData;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;
using static Orchideskit.Tests.Specs.Workflows.EventPhotoCorrectionScenario;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class EventViewerOriginalSpecs
{
    private static void SeedDetails(string db)
    {
        SeedPair(db);
        Sql(db, """
            INSERT INTO events (id, orchid_id, kind, event_date, note, fertilizer) VALUES
                (40, 5, 'Repotting', '2022-05', 'Roots', ''),
                (41, 5, 'Bloom', NULL, 'Bud', ''),
                (42, 17, 'Repotting', '2022-05', 'Roots', '');
            """);
        var store = new OrchidStore(db);
        var wide = Download(db, "wide.png", Picture(width: 3072, height: 1536));
        var camera = Download(db, "spike.jpg", Camera(6));
        var tall = Download(db, "tall.png", Picture(width: 480, height: 960));
        var other = Download(db, "other.jpg", Camera(3));
        store.Import(5, 40, [(wide, null, "Old roots"), (camera, null, "Spike"), (tall, null, "New roots")]);
        store.Import(5, 41, [(other, null, "Bud detail")]);
        store.Import(17, 42, [(other, null, "Other Vanda")]);
        Sql(db, """
            UPDATE photos SET crop_x = 768, crop_y = 384, crop_width = 1536, crop_height = 768, quarter_turns = 1
            WHERE id = 1;
            """);
        AssertPicture(store.Preview(1), 768, 1536, "BRYG");
        File.Delete(wide);
        File.Delete(camera);
    }

    private static async Task<HistoryEntry> OpenDetailsAsync(CollectionAppDriver app, bool keyboard = true)
    {
        await app.OpenPhotoProfileByKeyboardAsync(5);
        var entry = Entry(app);
        await app.EnterHistoryDiaryAsync(entry, 3, preview: 0, keyboard);
        await app.AssertEventDiaryAsync(entry);
        app.AssertDiaryEventPixels(768, 1536, "BRYG");
        app.AssertEventPictureLabel(1, 3, "Old roots");
        return entry;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task InspectingAnEventShowsAllPixelsWithCameraOrientationAndLeavesSavedFramingUntouched(bool keyboard) =>
        MainPhotoSkia.RunAsync(InspectDetailsAsync, keyboard);

    private static Task InspectDetailsAsync(bool keyboard) =>
        CollectionAppDriver.RunWithSetupAsync(SeedDetails, async app =>
        {
            var entry = await OpenDetailsAsync(app, keyboard);
            var before = LiveFiles(app.DatabasePath);
            await app.InspectOriginalAsync(keyboard);
            app.AssertDiaryEventPixels(3072, 1536, "RGBY");
            app.AssertEventPictureLabel(1, 3, "Old roots");
            app.MagnifyPicture(keyboard);
            if (keyboard)
                app.EscapeOriginal();
            else
                await app.BackToPreviewAsync(keyboard);
            await app.AssertEventDiaryAsync(entry);
            app.AssertFittedPicture();
            app.AssertDiaryEventPixels(768, 1536, "BRYG");
            app.AssertEventPictureLabel(1, 3, "Old roots");

            app.StepInViewer(next: true, keyboard);
            await app.AssertEventDiaryAsync(entry);
            await app.InspectOriginalAsync(keyboard);
            app.AssertDiaryEventPixels(64, 96, "BRYG");
            app.AssertEventPictureLabel(2, 3, "Spike");
            app.MagnifyPicture(keyboard);
            app.StepInViewer(next: true, keyboard);
            await app.AssertEventDiaryAsync(entry);
            app.AssertFittedPicture();
            app.AssertDiaryEventPixels(480, 960, "RGBY");
            app.AssertEventPictureLabel(3, 3, "New roots");
            await app.ReturnToHistoryAsync(entry, 3, preview: 0, keyboard);
            Assert.Equal(before, LiveFiles(app.DatabasePath));
        }, entryPoint: typeof(SkiaPhotoReview));

    private static async Task<HistoryEntry> OpenBloomAsync(CollectionAppDriver app)
    {
        await app.OpenPhotoProfileByKeyboardAsync(5);
        await app.WaitForMainPreviewAsync();
        var bloom = Entry(app);
        await app.EnterHistoryDiaryAsync(bloom, 1, preview: 0, keyboard: true);
        await app.AssertEventDiaryAsync(bloom);
        app.AssertEventPictureLabel(1, 1, "Bloom caption");
        return bloom;
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("changed")]
    [InlineData("linked")]
    public Task AnUnavailableOrUnsafeOriginalKeepsTheEventPreviewForRetry(string fault) =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            var bloom = await OpenBloomAsync(app);
            var db = app.DatabasePath;
            var eventPhoto = Assert.Single(Rows(db), row => row.Event == 40);
            var path = Path.Combine(OriginalsFor(db), eventPhoto.Key);
            var bytes = File.ReadAllBytes(path);
            var intact = LiveFiles(db);
            string? link = null;
            if (fault == "missing")
                File.Delete(path);
            else if (fault == "changed")
                File.WriteAllBytes(path, Camera(6));
            else
                link = AddLink(app.DataDirectory, path);

            var interrupted = LiveFiles(db);
            var warning = await app.RejectEventOriginalAsync();
            await app.AssertEventDiaryAsync(bloom);
            app.AssertEventPictureLabel(1, 1, "Bloom caption");
            Assert.Equal(interrupted, LiveFiles(db));
            if (link is not null)
                File.Delete(link);
            else
                File.WriteAllBytes(path, bytes);
            await app.InspectOriginalAsync(keyboard: true);
            Assert.DoesNotContain(warning, app.VisibleAlbumText);
            await app.BackToPreviewAsync(keyboard: true);
            await app.ReturnToHistoryAsync(bloom, 1, preview: 0);
            Assert.Equal(intact, LiveFiles(db));
        });

    [Theory]
    [InlineData("orchid")]
    [InlineData("album")]
    [InlineData("removed event")]
    [InlineData("move")]
    [InlineData("replacement")]
    public Task AStaleSelectionCannotOpenAnOtherwiseReadableEventOriginal(string change) =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            await OpenBloomAsync(app);
            var db = app.DatabasePath;
            if (change == "orchid")
            {
                // Keep the same event, photo and file key on the other Vanda.
                Sql(db, """
                    BEGIN;
                    PRAGMA defer_foreign_keys = ON;
                    UPDATE events SET orchid_id = 17 WHERE id = 40;
                    UPDATE photos SET orchid_id = 17 WHERE event_id = 40;
                    COMMIT;
                    """);
            }
            else if (change == "album")
                Sql(db, "UPDATE photos SET event_id = NULL WHERE id = 3;");
            else if (change == "removed event")
                app.OpenStore().ChangeActivityRemoval(40, restore: false);
            else
                CorrectBloomPhoto(db, replace: change == "replacement");

            var before = LiveFiles(db);
            await app.RejectEventOriginalAsync();
            Assert.Equal(before, LiveFiles(db));
        });

    private static void CorrectBloomPhoto(string db, bool replace)
    {
        var store = new OrchidStore(db);
        var target = Assert.Single(store.EventPictures(5));
        Assert.Equal(3L, target.Id);
        if (replace)
        {
            var file = Download(db, "new.jpg", Camera(6));
            var replacement = store.ReviewReplacement(5, 40, file);
            Assert.Equal((true, false), store.ChangePicture(5, target, replacement));
            Assert.NotEqual(target.Key, Assert.Single(store.EventPictures(5)).Key);
        }
        else
            Assert.True(store.MovePicture(5, target, 41));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task MovingOrReplacingAfterReadingTheBytesInvalidatesThePendingOriginal(bool replace) =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            await OpenBloomAsync(app);
            var db = app.DatabasePath;
            (string Path, string Hash)[]? corrected = null;
            await app.RejectEventOriginalAsync(id =>
            {
                Assert.Equal(3L, id);
                CorrectBloomPhoto(db, replace);
                corrected = LiveFiles(db);
            });
            Assert.NotNull(corrected);
            Assert.Equal(corrected, LiveFiles(db));
        });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task RapidStepsPastAPendingOriginalShowOnlyTheFinalFittedPreview(bool returnToFirst) =>
        MainPhotoSkia.RunAsync(StepWhileReadingAsync, returnToFirst);

    private static Task StepWhileReadingAsync(bool returnToFirst) =>
        CollectionAppDriver.RunWithSetupAsync(SeedDetails, async app =>
        {
            var entry = await OpenDetailsAsync(app);
            var before = LiveFiles(app.DatabasePath);
            var displayed = await app.HoldEventOriginalAsync(id =>
            {
                Assert.Equal(1L, id);
                app.StepInViewer(next: true, keyboard: true);
                app.StepInViewer(next: !returnToFirst, keyboard: true);
                return Task.CompletedTask;
            }, () => app.AssertEventDiaryAsync(entry));
            // Returning to the first photo reuses every ID and the file key, but the
            // original request was abandoned when the collector stepped away.
            var preview = returnToFirst ? new PixelSize(768, 1536) : new PixelSize(480, 960);
            var original = returnToFirst ? new PixelSize(3072, 1536) : preview;
            Assert.NotEmpty(displayed);
            Assert.All(displayed, size => Assert.Equal(preview, size));
            app.AssertEventPictureLabel(returnToFirst ? 1 : 3, 3, returnToFirst ? "Old roots" : "New roots");
            app.AssertFittedPicture();
            app.AssertDiaryEventPixels(preview.Width, preview.Height, returnToFirst ? "BRYG" : "RGBY");
            await app.InspectOriginalAsync(keyboard: true);
            app.AssertDiaryEventPixels(original.Width, original.Height, "RGBY");
            Assert.Equal(before, LiveFiles(app.DatabasePath));
        }, entryPoint: typeof(SkiaPhotoReview));

    [Fact]
    public Task SwitchingToProfilePhotosDuringAnArchivedBloomReadKeepsTheProfileSelection() =>
        MainPhotoSkia.RunAsync(SwitchAlbumsAsync);

    private static Task SwitchAlbumsAsync() =>
        CollectionAppDriver.RunWithSetupAsync(db =>
        {
            SeedAlbum(db);
            var store = new OrchidStore(db);
            var portrait = Download(db, "portrait.jpg", Camera(6));
            store.Import(5, null, [(portrait, "2024", "Profile portrait")]);
            Assert.True(store.Archive(5, "Sold", "2024", ""));
        }, async app =>
        {
            app.SwitchToArchive();
            var bloom = await OpenBloomAsync(app);
            var displayed = await app.HoldEventOriginalAsync(id =>
            {
                Assert.Equal(3L, id);
                app.SwitchDiaryAlbum(toEvents: false, keyboard: true);
                return Task.CompletedTask;
            }, () => app.AssertAlbumPixelsAsync(5, 64, 96, "BRYG"));
            Assert.DoesNotContain(new PixelSize(96, 64), displayed);
            app.AssertFittedPicture();
            await app.ReturnToHistoryAsync(bloom, 1, preview: 0);
        }, entryPoint: typeof(SkiaPhotoReview));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ADelayedOriginalCannotFlashOverAnotherEventOrASameNameOrchid(bool changeOrchid) =>
        MainPhotoSkia.RunAsync(SwitchWhileReadingAsync, changeOrchid);

    private static Task SwitchWhileReadingAsync(bool changeOrchid) =>
        CollectionAppDriver.RunWithSetupAsync(SeedDetails, async app =>
        {
            await OpenDetailsAsync(app);
            var before = LiveFiles(app.DatabasePath);
            var displayed = await app.HoldEventOriginalAsync(async id =>
            {
                Assert.Equal(1L, id);
                if (changeOrchid)
                    await app.OpenPhotoProfileByKeyboardAsync(17);
                else
                    app.SelectDiaryEvent(1, keyboard: true);
            }, async () =>
            {
                var other = Entry(app, changeOrchid ? 42 : 41);
                if (changeOrchid)
                    await app.EnterHistoryDiaryAsync(other, 1, preview: 0, keyboard: true);
                await app.AssertEventDiaryAsync(other);
            });
            Assert.DoesNotContain(new PixelSize(3072, 1536), displayed);
            app.AssertEventPictureLabel(1, 1, changeOrchid ? "Other Vanda" : "Bud detail");
            app.AssertDiaryEventPixels(96, 64, "YBGR");
            app.AssertFittedPicture();
            Assert.Equal(before, LiveFiles(app.DatabasePath));
        }, entryPoint: typeof(SkiaPhotoReview));

    [Fact]
    public Task RecoveryDrainsTheOriginalBeforeReusingTheSameOrchidEventAndPhotoNumbers() =>
        MainPhotoSkia.RunAsync(RecoverAsync);

    private static Task RecoverAsync() =>
        CollectionAppDriver.RunWithSetupAsync(SeedDetails, async app =>
        {
            var db = app.DatabasePath;
            var backup = Destination(db);
            using var incoming = new PhotoFileData();
            var fresh = incoming.Download("new.jpg", Camera(3));
            incoming.Store.Import(5, 40, [(fresh, null, "New collection")]);
            var expected = Assert.Single(incoming.Rows());
            incoming.Store.SavePortable(backup);
            await OpenDetailsAsync(app);
            var previous = Assert.Single(Rows(db), row => row.Id == 1);
            Assert.Equal((previous.Orchid, previous.Event, previous.Id), (expected.Orchid, expected.Event, expected.Id));
            await app.RecoverDuringEventOriginalAsync(backup, previous.Id);

            await app.OpenPhotoProfileByKeyboardAsync(5);
            var recovered = Entry(app);
            Assert.Equal("Bud", recovered.Note);
            await app.EnterHistoryDiaryAsync(recovered, 1, preview: 0, keyboard: true);
            await app.AssertEventDiaryAsync(recovered);
            app.AssertFittedPicture();
            app.AssertEventPictureLabel(1, 1, "New collection");
            await app.InspectOriginalAsync(keyboard: true);
            app.AssertDiaryEventPixels(96, 64, "YBGR");
            var restored = Assert.Single(Rows(db));
            Assert.NotEqual(previous.Key, restored.Key);
            Assert.NotEqual(expected.Key, restored.Key);
            Assert.Equal(expected with { Key = restored.Key }, restored);
            Assert.False(File.Exists(Path.Combine(OriginalsFor(db), previous.Key)));
            Assert.False(File.Exists(Path.Combine(PreviewsFor(db), previous.Key + ".jpg")));
        }, entryPoint: typeof(SkiaPhotoReview));

    [Fact]
    public Task ClosingDuringAnEventOriginalReadRetainsTheCollectionLeaseUntilTheReadFinishes() =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            await OpenBloomAsync(app);
            var before = LiveFiles(app.DatabasePath);
            await app.CloseDuringEventOriginalAsync();
            Assert.Equal(before, LiveFiles(app.DatabasePath));
        });
}
