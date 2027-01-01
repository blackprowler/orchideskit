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
public sealed class PhotoDiaryReadSpecs
{
    private static void SeedPictures(string db)
    {
        SeedPair(db);
        Sql(db, """
            INSERT INTO events (id, orchid_id, kind, event_date, note, fertilizer) VALUES
                (40, 5, 'Repotting', '2022-05', 'Roots', ''),
                (41, 5, 'Pest control', NULL, 'Check leaf', ''),
                (42, 17, 'Repotting', '2022-05', 'Roots', '');
            """);
        var store = new OrchidStore(db);
        var wide = Download(db, "wide.png", Picture(width: 960, height: 480));
        var tall = Download(db, "tall.png", Picture(width: 480, height: 960));
        var other = Download(db, "other.jpg", Camera(3));
        store.Import(5, 40, [(wide, null, "Old roots")]);
        store.Import(5, 41, [(tall, null, "Leaves")]);
        store.Import(17, 42, [(other, null, "Other roots")]);
        store.Import(5, null, [(Download(db, "profile.jpg", Camera(6)), "2023", "Plant")]);
    }

    // Leave History fully rendered. Only the large viewer needs to reconstruct
    // this optimized copy, so the reserved writer blocks the intended read.
    private static async Task<string> PreparePreviewAsync(CollectionAppDriver app)
    {
        await app.OpenPhotoProfileByKeyboardAsync(5);
        await app.WaitForMainPreviewAsync();
        await app.AssertEventPicturesAsync(Entry(app), 1);
        await app.AssertEventPicturesAsync(Entry(app, 41), 1);
        var row = Assert.Single(Rows(app.DatabasePath), photo => photo.Event == 40);
        var path = Path.Combine(PreviewsFor(app.DatabasePath), row.Key + ".jpg");
        File.Delete(path);
        return path;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task ALateEventPictureCannotFlashOverAnotherEventOrTheProfileAlbum(bool profile) =>
        MainPhotoSkia.RunAsync(SwitchPicturesAsync, profile);

    private static Task SwitchPicturesAsync(bool profile) =>
        CollectionAppDriver.RunWithSetupAsync(SeedPictures, async app =>
        {
            await PreparePreviewAsync(app);
            var first = Entry(app);
            var other = Entry(app, 41);
            await app.WatchForStaleEventAsync(first, new(960, 480), () =>
            {
                if (profile)
                    app.SwitchDiaryAlbum(toEvents: false, keyboard: true);
                else
                    app.SelectDiaryEvent(1, keyboard: true);
                return Task.CompletedTask;
            }, async () =>
            {
                if (profile)
                    await app.AssertAlbumPixelsAsync(4, 64, 96, "BRYG");
                else
                {
                    await app.AssertEventDiaryAsync(other);
                    app.AssertDiaryEventPixels(480, 960, "RGBY");
                }
            });
            await app.ReturnToHistoryAsync(first, 1, preview: 0);
        }, entryPoint: typeof(SkiaPhotoReview));

    [Fact]
    public Task ChangingOrchidDuringAnEventReadNeverShowsTheOtherVandasRoots() =>
        MainPhotoSkia.RunAsync(SwitchOrchidAsync);

    private static Task SwitchOrchidAsync() =>
        CollectionAppDriver.RunWithSetupAsync(SeedPictures, async app =>
        {
            await PreparePreviewAsync(app);
            var saved = Rows(app.DatabasePath);
            Task ChangePlant() => app.OpenPhotoProfileByKeyboardAsync(17);
            await app.WatchForStaleEventAsync(Entry(app), new(960, 480), ChangePlant, async () =>
            {
                var other = Entry(app, 42);
                await app.EnterHistoryDiaryAsync(other, 1, preview: 0, keyboard: true);
                await app.AssertEventDiaryAsync(other);
                app.AssertDiaryEventPixels(96, 64, "YBGR");
                await app.ReturnToHistoryAsync(other, 1, preview: 0);
            });
            Assert.Equal(17L, app.SelectedOrchid?.Id);
            Assert.Equal(saved, Rows(app.DatabasePath));
        }, entryPoint: typeof(SkiaPhotoReview));

    [Fact]
    public Task RecoveryDrainsTheViewerBeforeReusingTheSameOrchidEventAndPhotoNumbers() =>
        MainPhotoSkia.RunAsync(RecoverAsync);

    private static Task RecoverAsync() =>
        CollectionAppDriver.RunWithSetupAsync(SeedPictures, async app =>
        {
            var db = app.DatabasePath;
            var backup = Destination(db);
            using var incoming = new PhotoFileData();
            var fresh = incoming.Download("new.jpg", Camera(3));
            incoming.Store.Import(5, 40, [(fresh, null, "New collection")]);
            var expected = incoming.Rows();
            Assert.Equal(1L, Assert.Single(expected).Id);
            incoming.Store.SavePortable(backup);

            var obsolete = await PreparePreviewAsync(app);
            var previous = Rows(db);
            await app.RecoverWhileEventPendingAsync(Entry(app), backup);
            await app.OpenPhotoProfileByKeyboardAsync(5);
            var recovered = Entry(app);
            Assert.Equal("Bud", recovered.Note);
            await app.EnterHistoryDiaryAsync(recovered, 1, preview: null, keyboard: true);
            await app.AssertEventDiaryAsync(recovered);
            app.AssertDiaryEventPixels(96, 64, "YBGR");
            var original = Assert.Single(expected);
            var restored = Assert.Single(Rows(db));
            Assert.NotEqual(original.Key, restored.Key);
            Assert.DoesNotContain(previous, prior => prior.Key == restored.Key);
            Assert.Equal(original with { Key = restored.Key }, restored);
            Assert.False(File.Exists(obsolete));
            await app.ReturnToHistoryAsync(recovered, 1, preview: null);
        }, entryPoint: typeof(SkiaPhotoReview));

    [Fact]
    public Task ClosingDuringTheEventReadRetainsTheCollectionLeaseUntilPublicationFinishes() =>
        CollectionAppDriver.RunWithSetupAsync(SeedPictures, async app =>
        {
            await PreparePreviewAsync(app);
            var saved = Rows(app.DatabasePath);
            var entry = Entry(app);
            await app.CloseDuringPreviewPublicationAsync(() => app.EnterPendingEventDiaryAsync(entry));
            Assert.Equal(saved, Rows(app.DatabasePath));
        });
}
