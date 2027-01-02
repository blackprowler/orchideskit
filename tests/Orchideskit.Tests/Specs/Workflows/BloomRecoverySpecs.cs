using Orchideskit.Tests.Harness;
using Orchideskit.Tests.Specs.Persistence;
using SkiaSharp;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PhotoStorageData;
using static Orchideskit.Tests.Specs.Persistence.PortableBackupData;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;
using static Orchideskit.Tests.Specs.Workflows.EventPhotoCorrectionScenario;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class BloomRecoverySpecs
{
    // The main picture and first Bloom have opposite turns on the same centre crop.
    private static void SeedFramedBloom(string db)
    {
        SeedAlbum(db);
        Sql(db, """
            UPDATE photos SET crop_x = 24, crop_y = 16, crop_width = 48, crop_height = 32, quarter_turns = 3
            WHERE event_id = 40;
            """);
        AssertPicture(new OrchidStore(db).Preview(3), 32, 48, "GYRB");
    }

    [Fact]
    public Task AttachLaterThenCorrectOnlyOneOfTwoSameDateBloomsOfflineOnTheChosenVanda() =>
        MainPhotoSkia.RunAsync(CorrectBloomAsync);

    private static Task CorrectBloomAsync() =>
        Run(SeedFramedBloom, async app =>
        {
            var db = app.DatabasePath;
            await app.OpenPhotoProfileByKeyboardAsync(5);
            var first = Entry(app);
            var undated = Entry(app, 41);
            var saved = Rows(db);
            await app.AddTimelineEventAsync("Bloom", first.Date, "Second spike");
            var second = Assert.Single(app.TimelineEntries, e => e.Note == "Second spike");
            await app.AssertEventPicturesAsync(second, 0);
            var original = Camera(capture: "2022:05:14 10:00:00");
            var closeup = Download(db, "closeup.jpg", original);
            var mistake = Download(db, "mistake.jpg", Camera(3));
            await app.ReviewHistoryPhotosAsync(second, [closeup, mistake], keyboard: true);
            app.CaptionEventFile(closeup, "Lip detail");
            app.CaptionEventFile(mistake, "Wrong plant");
            await app.FinishEventReviewAsync(2, keyboard: true);
            await app.AssertEventPicturesAsync(second, 2, returnToAction: true);
            Directory.Delete(Path.Combine(app.DataDirectory, "Downloads"), recursive: true);
            await app.ReopenAsync();

            await app.OpenPhotoProfileByKeyboardAsync(5);
            await RemoveMistakeAsync(app, second);
            await FrameCloseupAsync(app, second);
            await app.ReopenAsync();
            await app.OpenPhotoProfileByKeyboardAsync(5);
            await CheckCloseupAsync(app, second);
            await CheckFirstBloomAsync(app, first);
            Assert.Equal([second, first, undated], app.TimelineEntries);
            await app.EditTimelineEventAsync(0, date: "2021-06");
            var corrected = second with { Date = "2021-06" };
            Assert.Equal([first, corrected, undated], app.TimelineEntries);
            await CheckCloseupAsync(app, corrected);
            await CheckFirstBloomAsync(app, first);
            await CheckProfileAsync(app);
            await app.OpenPhotoProfileByKeyboardAsync(17);
            Assert.Empty(app.TimelineEntries);
            await app.AssertMainPixelsAsync(96, 64, "RGBY");
            var rows = Rows(db);
            Assert.Equal(saved, rows[..saved.Length]);
            var added = Assert.Single(rows[saved.Length..]);
            Assert.Equal(5, added.Orchid);
            Assert.Equal(second.EventId, added.Event);
            Assert.Equal(original, File.ReadAllBytes(app.OpenStore().Original(added.Id)));
        }, new(1280, 800), typeof(SkiaPhotoReview));

    private static async Task RemoveMistakeAsync(CollectionAppDriver app, HistoryEntry second)
    {
        var saved = Rows(app.DatabasePath);
        var mistake = Assert.Single(saved, row => row.Caption == "Wrong plant");
        await app.EnterHistoryDiaryAsync(second, 2, preview: 1, keyboard: true);
        await app.AssertEventDiaryAsync(second);
        app.AssertDiaryEventPixels(96, 64, "YBGR");
        await app.ReviewDiaryEventRemovalAsync(mistake.Id, keyboard: true);
        await app.CancelDiaryEventRemovalAsync(keyboard: true);
        app.AssertEventPictureLabel(2, 2, "Wrong plant");
        Assert.Equal(saved, Rows(app.DatabasePath));
        await app.ReviewDiaryEventRemovalAsync(mistake.Id, keyboard: true);
        await app.SaveEventCorrectionAsync("Remove", keyboard: true);
        await app.ReturnToHistoryAsync(second, 1, preview: null);
        Assert.Equal(saved.Where(row => row.Id != mistake.Id), Rows(app.DatabasePath));
    }

    private static async Task FrameCloseupAsync(CollectionAppDriver app, HistoryEntry second)
    {
        var photo = Assert.Single(Rows(app.DatabasePath), row => row.Event == second.EventId);
        await app.EnterHistoryDiaryAsync(second, 1, preview: 0, keyboard: true);
        await app.AssertEventDiaryAsync(second);
        await app.EditEventViewerPhotoAsync(second, photo.Id, "Lip detail", keyboard: true);
        await app.ShowCropAsync();
        app.TurnPhoto(right: true);
        app.SetTrim("Left", 16);
        app.SetTrim("Right", 16);
        app.SetTrim("Top", 24);
        app.SetTrim("Bottom", 24);
        await app.SaveEventCorrectionAsync("Save changes", keyboard: true);
        await app.AssertEventDiaryAsync(second);
        app.AssertDiaryEventPixels(32, 48, "BRYG");
        await app.ReturnToHistoryAsync(second, 1, preview: 0);
    }

    private static async Task CheckCloseupAsync(CollectionAppDriver app, HistoryEntry bloom)
    {
        await app.EnterHistoryDiaryAsync(bloom, 1, preview: 0, keyboard: true);
        await app.AssertEventDiaryAsync(bloom);
        app.AssertEventPictureLabel(1, 1, "Lip detail");
        app.AssertDiaryEventPixels(32, 48, "BRYG");
        await app.ReturnToHistoryAsync(bloom, 1, preview: 0);
    }

    private static async Task CheckFirstBloomAsync(CollectionAppDriver app, HistoryEntry first)
    {
        await app.EnterHistoryDiaryAsync(first, 1, preview: 0, keyboard: true);
        await app.AssertEventDiaryAsync(first);
        app.AssertEventPictureLabel(1, 1, "Bloom caption");
        app.AssertDiaryEventPixels(32, 48, "GYRB");
        await app.InspectOriginalAsync(keyboard: true);
        app.AssertDiaryEventPixels(96, 64, "RGBY");
        await app.BackToPreviewAsync(keyboard: true);
        app.AssertDiaryEventPixels(32, 48, "GYRB");
        await app.ReturnToHistoryAsync(first, 1, preview: 0);
        app.AssertEventPixels(first, 0, "GYRB");
    }

    private static async Task CheckProfileAsync(CollectionAppDriver app)
    {
        await app.AssertSidebarPixelsAsync(5, "BRYG");
        await app.AssertMainPixelsAsync(32, 48, "BRYG");
        await app.OpenProfileAlbumAsync(1, [2, 1], keyboard: true);
        app.SelectDiaryPhoto(1, keyboard: true);
        await app.AssertDiaryPhotoAsync(1, 2, 2, "2021", "Blue pot", main: true);
        await app.AssertAlbumPixelsAsync(1, 32, 48, "BRYG");
        await app.ReturnToProfileAsync(keyboard: true);
    }

    private static void SeedRecoveryDiary(string db)
    {
        SeedFramedBloom(db);
        var store = new OrchidStore(db);
        var hidden = Download(db, "spike.webp", Picture(SKEncodedImageFormat.Webp, 128, 64));
        store.Import(5, 41, [(hidden, null, "Old spike")]);
        store.ChangeActivityRemoval(41, restore: false);
        Assert.True(store.Archive(17, "Sold", "2024", "Fair"));
        Assert.NotNull(store.SaveEvent(5, new(null, "Division", "2020", "Split"), "Child"));
    }

    [Fact]
    public Task FreshOfflineRecoveryShowsTheCorrectedBloomArchivedMainAndRestoredUndatedSpike() =>
        MainPhotoSkia.RunAsync(RecoverFreshAsync);

    private static Task RecoverFreshAsync() =>
        Run(SeedRecoveryDiary, async app =>
        {
            var db = app.DatabasePath;
            var path = Destination(db);
            await app.OpenPhotoProfileByKeyboardAsync(5);
            var mother = CollectionAppDriver.Require(app.SelectedOrchid);
            var first = Entry(app);
            await app.EditTimelineEventAsync(0, date: "2022-05-12");
            var corrected = first with { Date = "2022-05-12" };
            await app.AssertEventPicturesAsync(corrected, 1);
            var removed = Assert.Single(ReadEvents(db), row => row.RemovedAt is not null).Entry;
            var expected = new RecoveryDiary(db);
            await app.SaveFromMenuAsync(path);
            await app.ReopenAsync(closed =>
            {
                Directory.Delete(Path.Combine(app.DataDirectory, "Downloads"), recursive: true);
                Directory.Delete(closed + ".files", recursive: true);
                File.Delete(closed);
            });
            Assert.Empty(app.VisibleOrchids);
            Assert.Null(await app.RecoverFromAsync(path));
            Assert.Equal("Collection recovered.", app.StatusMessage);
            File.Delete(path);

            await app.OpenPhotoProfileByKeyboardAsync(5);
            Assert.DoesNotContain(removed, app.TimelineEntries);
            await CheckProfileAsync(app);
            await CheckFirstBloomAsync(app, corrected);
            var child = Assert.Single(app.VisibleOrchids, plant => plant.Origin is not null);
            await app.OpenPhotoProfileByKeyboardAsync(child.Id);
            await app.AssertCompactEmptyProfileAsync();
            await app.AssertSidebarSproutAsync(child.Id);
            Assert.Empty(app.TimelineEntries);
            await CheckArchivedMainAsync(app);
            expected.AssertRecovered(db);

            await app.OpenActivityAsync();
            await app.OpenRecentlyRemovedAsync();
            Assert.Equal(1, app.RemovedCount);
            app.SelectRemovedEntry(0, mother, removed);
            app.PreviewRestoration(mother, removed);
            await app.ConfirmEventChangeAsync();
            // AssertRecovered reads every preview, even the one hidden while the event was removed.
            // Require the restored event to rebuild its own from the recovered WebP.
            var spike = Assert.Single(Rows(db), row => row.Event == removed.EventId);
            await app.ReopenAsync(closed => File.Delete(Path.Combine(PreviewsFor(closed), spike.Key + ".jpg")));
            await app.OpenPhotoProfileByKeyboardAsync(5);
            await app.EnterHistoryDiaryAsync(removed, 1, preview: 0, keyboard: true);
            await app.AssertEventDiaryAsync(removed);
            app.AssertEventPictureLabel(1, 1, "Old spike");
            app.AssertDiaryEventPixels(128, 64, "RGBY");
            AssertPicture(Path.Combine(PreviewsFor(db), spike.Key + ".jpg"), 128, 64);
            await app.ReturnToHistoryAsync(removed, 1, preview: 0);
            await app.AssertEventPicturesAsync(corrected, 1);
            app.AssertEventPixels(corrected, 0, "GYRB");
        }, new(1280, 800), typeof(SkiaPhotoReview));

    private static async Task CheckArchivedMainAsync(CollectionAppDriver app)
    {
        app.SwitchToArchive();
        await app.OpenPhotoProfileByKeyboardAsync(17);
        await app.AssertSidebarPixelsAsync(17, "RGBY");
        await app.AssertMainPixelsAsync(96, 64, "RGBY");
        await app.OpenProfileAlbumAsync(4, [4], keyboard: true);
        await app.AssertDiaryPhotoAsync(4, 1, 1, "2020", "Other plant", main: true);
        await app.ReturnToProfileAsync(keyboard: true);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task PhotoFreeRecoveryClearsWarmPicturesAndTheDisplayedSafetyCopyRestoresBothAlbums(bool legacy) =>
        MainPhotoSkia.RunAsync(RecoverWithoutPhotosAsync, legacy);

    private static Task RecoverWithoutPhotosAsync(bool legacy) =>
        Run(SeedRecoveryDiary, async app =>
        {
            var db = app.DatabasePath;
            var before = new RecoveryDiary(db);
            app.SetDiaryDisplay(dark: legacy, larger: false);
            await app.OpenPhotoProfileByKeyboardAsync(5);
            var first = Entry(app);
            await CheckProfileAsync(app);
            await CheckFirstBloomAsync(app, first);
            var path = legacy ? Path.Combine(app.DataDirectory, "Earlier.db") : Destination(db);
            if (legacy)
                CreateVersionTwelve(path);
            else
                await SaveOmittedAndCancelAsync(app, path, first);
            var records = ReadEvents(legacy ? path : db);

            var safety = await app.RecoverReviewedAsync(path, RecoveryReview.WithoutPhotos, keyboard: true);
            Assert.NotNull(safety);
            Assert.Null(app.SelectedOrchid);
            Assert.Equal(records, ReadEvents(db));
            AssertEmptyAlbums(db);
            await CheckEmptyPlantAsync(app, 5);
            app.SwitchToArchive();
            await CheckEmptyPlantAsync(app, 17);
            app.SwitchToMyOrchids();

            Assert.NotNull(await app.RecoverReviewedAsync(safety, RecoveryReview.WithPhotos, keyboard: true));
            await app.OpenPhotoProfileByKeyboardAsync(5);
            await CheckProfileAsync(app);
            await CheckFirstBloomAsync(app, first);
            await CheckArchivedMainAsync(app);
            before.AssertRecovered(db);
        }, legacy ? new(720, 600) : new(1280, 800), typeof(SkiaPhotoReview));

    private static async Task SaveOmittedAndCancelAsync(CollectionAppDriver app, string path, HistoryEntry first)
    {
        var before = Rows(app.DatabasePath);
        await app.SavePortableAsync(path, includePhotos: false, keyboard: true);
        Assert.Contains("without photos", app.StatusMessage, StringComparison.OrdinalIgnoreCase);
        await app.RecoverReviewedAsync(path, RecoveryReview.WithoutPhotos, keyboard: true, cancel: true);
        Assert.Equal(5L, app.SelectedOrchid?.Id);
        Assert.Equal(before, Rows(app.DatabasePath));
        Assert.Empty(Files(RecoveryFolder(app.DatabasePath)));
        await CheckProfileAsync(app);
        await CheckFirstBloomAsync(app, first);
    }

    private static async Task CheckEmptyPlantAsync(CollectionAppDriver app, long id)
    {
        await app.OpenPhotoProfileByKeyboardAsync(id);
        await app.AssertCompactEmptyProfileAsync();
        await app.AssertSidebarSproutAsync(id);
        Assert.Equal(app.OpenStore().History(id), app.TimelineEntries);
        foreach (var entry in app.TimelineEntries.Where(entry => entry.EventId.HasValue))
        {
            await app.AssertEventPicturesAsync(entry, 0);
            app.AssertNoPhotoManager(entry);
        }
    }

    [Fact]
    public Task IncompleteDiaryKeepsSurvivorsForRepairAndReturnsToTheNewPicturesWithReusedIds() =>
        MainPhotoSkia.RunAsync(RecoverIncompleteAsync);

    private static Task RecoverIncompleteAsync() =>
        Run(SeedRecoveryDiary, async app =>
        {
            var db = app.DatabasePath;
            var before = new RecoveryDiary(db);
            var (path, expected) = Incoming(db);
            await app.OpenPhotoProfileByKeyboardAsync(5);
            await CheckProfileAsync(app);
            await CheckFirstBloomAsync(app, Entry(app));
            File.Delete(app.OpenStore().Original(2));
            var survivors = ManagedFiles(db);
            await app.RecoverReviewedAsync(path, RecoveryReview.MissingOriginal, keyboard: true, cancel: true);
            Assert.Equal(5L, app.SelectedOrchid?.Id);
            await app.AssertMainPixelsAsync(32, 48, "BRYG");
            app.AssertEventPixels(Entry(app), 0, "GYRB");
            Assert.Equal(survivors, ManagedFiles(db));
            Assert.Empty(Files(RecoveryFolder(db)));

            var repair = await app.RecoverReviewedAsync(path, RecoveryReview.MissingOriginal, keyboard: true);
            Assert.NotNull(repair);
            before.AssertPreservedForRepair(repair);
            Assert.Equal(survivors, ManagedFiles(repair));
            await app.OpenPhotoProfileByKeyboardAsync(5);
            Assert.Equal("Léa", app.SelectedOrchid?.Name);
            await app.AssertSidebarPixelsAsync(5, "BBRR");
            await app.AssertMainPixelsAsync(48, 64, "BBRR");
            await app.OpenProfileAlbumAsync(2, [2, 1], keyboard: true);
            await app.AssertAlbumPixelsAsync(2, 48, 64, "BBRR");
            await app.ReturnToProfileAsync(keyboard: true);
            var bloom = Entry(app);
            await app.EnterHistoryDiaryAsync(bloom, 2, preview: 1, keyboard: true);
            await app.AssertEventDiaryAsync(bloom);
            app.AssertEventPictureLabel(2, 2, "Later in the same bloom");
            app.AssertDiaryEventPixels(96, 64, "YBGR");
            await app.ReturnToHistoryAsync(bloom, 2, preview: 1);
            expected.AssertRecovered(db);
            Assert.Equal(survivors, ManagedFiles(repair));
        }, new(1280, 800), typeof(SkiaPhotoReview));
}
