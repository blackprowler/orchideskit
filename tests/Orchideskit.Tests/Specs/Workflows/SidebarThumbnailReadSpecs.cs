using Orchideskit.Tests.Harness;
using Orchideskit.Tests.Specs.Persistence;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableBackupData;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(SidebarPhotoCollectionDefinition.Name)]
public sealed class SidebarThumbnailReadSpecs(SidebarPhotoFixture photos)
{
    [Fact]
    public Task BrowsingUsesSmallPicturesAndSavedFramingWithoutRewritingMissingOrForeignPreviews() =>
        photos.Renderer.InvokeAsync(BrowseWithoutWritesAsync);

    private static Task BrowseWithoutWritesAsync()
    {
        (string Path, string Hash)[] before = [];
        return CollectionAppDriver.RunWithSetupAsync(db =>
        {
            SeedAlbum(db);
            var store = new OrchidStore(db);
            var plant = store.Add("Cattleya");
            var large = Download(db, "large.png", Picture(width: 3072, height: 1536));
            store.Import(plant.Id, null, [(large, null, "")]);
            var rows = Rows(db);
            // A valid but unrelated optimized file is more dangerous than a broken JPEG.
            // Leave the edited picture without any preview and the other with the wrong one.
            File.Move(Path.Combine(PreviewsFor(db), rows[0].Key + ".jpg"),
                Path.Combine(PreviewsFor(db), rows[3].Key + ".jpg"), overwrite: true);
            // The top left quarter is solid red. Ignoring the crop still gives a
            // plausible rotated portrait, but its four corners would differ.
            Sql(db, "UPDATE photos SET crop_x = 0, crop_y = 0 WHERE main_for = 5;");
            before = LiveFiles(db);
        }, async app =>
        {
            await app.AssertSidebarPixelsAsync(18, "RGBY");
            await app.AssertSidebarPixelsAsync(17, "RGBY");
            await app.AssertSidebarPixelsAsync(5, "RRRR");
            Assert.Null(app.SelectedOrchid);
            // Hash the database only once the window has drained all readers.
            await app.ReopenAsync(db => Assert.Equal(before, LiveFiles(db)));
            await app.AssertSidebarPixelsAsync(5, "RRRR");
        }, entryPoint: typeof(SkiaPhotoReview));
    }

    [Fact]
    public Task AnUnreadableMainDoesNotBorrowOtherPixelsOrBlockBrowsingAndCanRetryOnRefresh() =>
        photos.Renderer.InvokeAsync(RetryDamagedPhotoAsync);

    private static Task RetryDamagedPhotoAsync() =>
        CollectionAppDriver.RunWithSetupAsync(db =>
        {
            SeedAlbum(db);
            var main = Assert.Single(Rows(db), row => row.Main == 17);
            File.WriteAllBytes(Path.Combine(PreviewsFor(db), main.Key + ".jpg"), ExcessiveDimensions());
            File.WriteAllBytes(Path.Combine(OriginalsFor(db), main.Key), [1, 2]);
        }, async app =>
        {
            var db = app.DatabasePath;
            var saved = Rows(db);
            var main = Assert.Single(saved, row => row.Main == 17);
            var badPreview = Path.Combine(PreviewsFor(db), main.Key + ".jpg");
            await app.AssertSidebarPixelsAsync(5, "BRYG");
            app.AssertNoSidebarPicture(17);
            await app.OpenPhotoProfileByKeyboardAsync(5);
            await app.AssertMainPixelsAsync(32, 48, "BRYG");
            app.AssertNoSidebarPicture(17);
            app.Search("no matches");
            Assert.Empty(app.VisibleOrchids);
            await File.WriteAllBytesAsync(Path.Combine(OriginalsFor(db), main.Key), Camera());
            app.Search("Vanda");
            await app.AssertSidebarPixelsAsync(17, "RGBY");
            await app.AssertSidebarPixelsAsync(5, "BRYG");
            Assert.Equal(ExcessiveDimensions(), await File.ReadAllBytesAsync(badPreview));
            Assert.Equal(saved, Rows(db));
        }, entryPoint: typeof(SkiaPhotoReview));

    [Fact]
    public Task ScrollingFilteringAndSwitching124To123AndBackDuringAReadPreservesPositionPixelsAndEnter() =>
        photos.Renderer.InvokeAsync(ScrollAndSwitchAsync);

    private static Task ScrollAndSwitchAsync() =>
        CollectionAppDriver.RunWithSetupAsync(db =>
        {
            var store = new OrchidStore(db);
            Sql(db, """
                WITH RECURSIVE plants(id) AS (SELECT 123 UNION ALL SELECT id + 1 FROM plants WHERE id < 170)
                INSERT INTO orchids (id, name)
                    SELECT id, CASE WHEN id <= 150 THEN 'Vanda Blue' ELSE 'Cattleya' END FROM plants;
                """);
            var blue = Download(db, "blue.jpg", Camera(6));
            var basket = Download(db, "basket.jpg", Camera(3));
            var other = Download(db, "other.png", Picture());
            foreach (var plant in store.List())
            {
                var file = plant.Id switch { 124 => blue, 123 => basket, _ => other };
                store.Import(plant.Id, null, [(file, null, "")]);
            }
        }, app => app.BrowseWhileSidebarPendingAsync(), new(720, 600), typeof(SkiaPhotoReview));

    // Keep both Vandas below the fold on startup, with distinct searches to
    // expose just one. Opening the window must not have loaded either picture yet.
    private static void SeedOutsideViewport(string db)
    {
        SeedAlbum(db);
        Sql(db, """
            UPDATE orchids SET name = 'Vanda Chipped' WHERE id = 5;
            UPDATE orchids SET name = 'Vanda Basket' WHERE id = 17;
            WITH RECURSIVE plants(id) AS (SELECT 18 UNION ALL SELECT id + 1 FROM plants WHERE id < 50)
            INSERT INTO orchids (id, name) SELECT id, 'Cattleya' FROM plants;
            """);
    }

    [Fact]
    public Task ReplacingTheMainPictureBeforeItsOldThumbnailArrivesNeverRestoresTheOldPortrait() =>
        photos.Renderer.InvokeAsync(ReplaceDuringReadAsync);

    private static Task ReplaceDuringReadAsync() =>
        CollectionAppDriver.RunWithSetupAsync(db =>
        {
            SeedOutsideViewport(db);
            var other = Download(db, "top.png", Picture());
            new OrchidStore(db).Import(50, null, [(other, null, "")]);
        }, async app =>
        {
            var replacement = Download(app.DatabasePath, "replacement.jpg", Camera(3));
            await app.ReplaceWhileSidebarPendingAsync(replacement);
        }, entryPoint: typeof(SkiaPhotoReview));

    [Fact]
    public Task TwoCloseRequestsKeepTheLeaseUntilTheActiveSidebarReadEndsAndSkipTheQueuedRow() =>
        CollectionAppDriver.RunWithSetupAsync(SeedOutsideViewport, async app =>
        {
            var files = ManagedFiles(app.DatabasePath);
            await app.CloseWhileSidebarPendingAsync();
            Assert.Equal(files, ManagedFiles(app.DatabasePath));
        });

    [Fact]
    public Task RecoveryWithReusedPlantAndPhotoIdsDiscardsTheOldPictureAndLeavesAnEmptyAlbumAtTheSprout() =>
        photos.Renderer.InvokeAsync(RecoverDuringReadAsync);

    private static Task RecoverDuringReadAsync() =>
        CollectionAppDriver.RunWithSetupAsync(SeedOutsideViewport, async app =>
        {
            var path = Destination(app.DatabasePath);
            using (var incoming = new PhotoFileData())
            {
                var source = incoming.Download("new.jpg", Camera(3));
                incoming.Store.Import(5, null, [(source, null, "")]);
                Assert.Equal(1L, Assert.Single(incoming.Rows()).Id);
                incoming.Store.SavePortable(path);
            }
            app.Search("Chipped");
            await app.AssertSidebarPixelsAsync(5, "BRYG");
            await app.RecoverReviewedAsync(path, RecoveryReview.WithPhotos, keyboard: true, cancel: true);
            await app.AssertSidebarPixelsAsync(5, "BRYG");
            app.Search("Cattleya");
            await app.RecoverWhileSidebarPendingAsync(path);
            await app.AssertSidebarPixelsAsync(5, "YBGR");
            await app.AssertSidebarSproutAsync(17);
            await app.OpenPhotoProfileByKeyboardAsync(5);
            await app.AssertMainPixelsAsync(96, 64, "YBGR");
            Assert.Equal(1L, Assert.Single(Rows(app.DatabasePath)).Id);
        }, entryPoint: typeof(SkiaPhotoReview));
}
