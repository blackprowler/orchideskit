using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(SidebarPhotoCollectionDefinition.Name)]
public sealed class SidebarThumbnailSpecs(SidebarPhotoFixture photos)
{
    [Fact]
    public Task AnEventPhotoLeavesBothSproutsUntilTheFirstProfilePhotoAndLaterImportsKeepThatChoice() =>
        photos.Renderer.InvokeAsync(AddAfterEventAsync);

    private static Task AddAfterEventAsync() =>
        CollectionAppDriver.RunWithSetupAsync(db =>
        {
            SeedPair(db);
            Sql(db, """
                INSERT INTO events (id, orchid_id, kind, event_date, note, fertilizer)
                VALUES (40, 5, 'Bloom', NULL, 'First bloom', '');
                """);
            new OrchidStore(db).Import(5, 40, [(Download(db, "event.png", Picture()), null, "")]);
        }, async app =>
        {
            var db = app.DatabasePath;
            var bloom = Assert.Single(Rows(db));
            await app.OpenPhotoProfileByKeyboardAsync(5);
            await app.AssertCompactEmptyProfileAsync();
            await app.AssertSidebarSproutAsync(5);
            await app.ReviewPhotosByKeyboardAsync([Download(db, "plant.jpg", Camera(6))]);
            await app.AddReviewedPhotosAsync(1, keyboard: true);
            await app.AssertSidebarPixelsAsync(5, "BRYG");
            await app.AssertMainPixelsAsync(64, 96, "BRYG");
            await app.ReviewPhotosByKeyboardAsync([Download(db, "roots.jpg", Camera(3))]);
            await app.AddReviewedPhotosAsync(1, keyboard: true);
            await app.AssertSidebarPixelsAsync(5, "BRYG");
            await app.AssertMainPixelsAsync(64, 96, "BRYG");
            Assert.Equal(bloom, Assert.Single(Rows(db), row => row.Event.HasValue));
            Assert.Equal(2L, Assert.Single(Rows(db), row => row.Main == 5).Id);
        }, entryPoint: typeof(SkiaPhotoReview));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ANewChoiceAndNonMainRemovalStayWithOneOfTwoSameNameOrchidsAfterRestart(bool archived) =>
        photos.Renderer.InvokeAsync(ChooseBetweenDuplicatesAsync, archived);

    private static Task ChooseBetweenDuplicatesAsync(bool archived) =>
        CollectionAppDriver.RunWithSetupAsync(db =>
        {
            SeedAlbum(db);
            Sql(db, "UPDATE photos SET quarter_turns = 2 WHERE main_for = 17;");
            if (archived)
            {
                var store = new OrchidStore(db);
                Assert.True(store.Archive(5, "Sold", "2024", ""));
                Assert.True(store.Archive(17, "Sold", "2024", ""));
            }
        }, async app =>
        {
            if (archived)
                app.SwitchToArchive();
            await app.AssertSidebarPixelsAsync(17, "YBGR");
            await app.AssertSidebarPixelsAsync(5, "BRYG");
            await app.OpenPhotoProfileByKeyboardAsync(5);
            await app.AssertMainPixelsAsync(32, 48, "BRYG");
            await app.OpenProfileAlbumAsync(1, [2, 1], keyboard: true);
            await app.ChooseMainAsync(2, keyboard: true);
            await app.AssertSidebarPixelsAsync(5, "RGBY");
            await app.AssertSidebarPixelsAsync(17, "YBGR");
            await app.ReviewPhotoRemovalAsync(1, keyboard: true);
            await app.SavePictureChangeAsync(replace: false, keyboard: true);
            await app.AssertSidebarPixelsAsync(5, "RGBY");
            await app.ReturnToProfileAsync(keyboard: true);
            await app.AssertMainPixelsAsync(96, 64, "RGBY");

            await app.ReopenAsync();
            if (archived)
                app.SwitchToArchive();
            await app.AssertSidebarPixelsAsync(5, "RGBY");
            await app.AssertSidebarPixelsAsync(17, "YBGR");
            await app.OpenPhotoProfileByKeyboardAsync(17);
            await app.AssertMainPixelsAsync(96, 64, "YBGR");
            await app.OpenPhotoProfileByKeyboardAsync(5);
            await app.AssertMainPixelsAsync(96, 64, "RGBY");
        }, entryPoint: typeof(SkiaPhotoReview));

    [Fact]
    public Task CancelKeepsAprilThenBothSquaresFollowMarchAcrossRestartWrapToMayAndEndAtTheSprout() =>
        photos.Renderer.InvokeAsync(RemoveMainAsync);

    private static Task RemoveMainAsync() =>
        CollectionAppDriver.RunWithSetupAsync(db =>
        {
            SeedAlbum(db);
            Sql(db, """
                UPDATE photos SET profile_date = '2023-04' WHERE id = 1;
                UPDATE photos SET profile_date = '2023-05' WHERE id = 2;
                """);
            var march = Download(db, "march.jpg", Camera(3));
            new OrchidStore(db).Import(5, null, [(march, "2023-03", "March")]);
        }, async app =>
        {
            await app.AssertSidebarPixelsAsync(5, "BRYG");
            await app.OpenPhotoProfileByKeyboardAsync(5);
            await app.OpenProfileAlbumAsync(1, [2, 1, 5], keyboard: true);
            await app.ReviewPhotoRemovalAsync(1, keyboard: true);
            await app.CancelPictureChangeAsync(1, replace: false, keyboard: true);
            await app.AssertSidebarPixelsAsync(5, "BRYG");
            await app.ReviewPhotoRemovalAsync(1, keyboard: true);
            await app.SavePictureChangeAsync(replace: false, keyboard: true);
            await app.AssertSidebarPixelsAsync(5, "YBGR");
            await app.ReopenAsync();
            await app.AssertSidebarPixelsAsync(5, "YBGR");
            await app.OpenPhotoProfileByKeyboardAsync(5);
            await app.AssertMainPixelsAsync(96, 64, "YBGR");
            await app.OpenProfileAlbumAsync(5, [2, 5], keyboard: true);
            await app.ReviewPhotoRemovalAsync(5, keyboard: true);
            await app.SavePictureChangeAsync(replace: false, keyboard: true);
            await app.AssertSidebarPixelsAsync(5, "RGBY");
            await app.ReturnToProfileAsync(keyboard: true);
            await app.AssertMainPixelsAsync(96, 64, "RGBY");
            await app.OpenProfileAlbumAsync(2, [2], keyboard: true);
            await app.ReviewPhotoRemovalAsync(2, keyboard: true);
            await app.SavePictureChangeAsync(replace: false, keyboard: true);
            await app.AssertProfileSproutAsync();
            await app.AssertSidebarSproutAsync(5);
            await app.AssertSidebarPixelsAsync(17, "RGBY");
            Assert.Contains(Rows(app.DatabasePath), row => row.Orchid == 5 && row.Event == 40);
        }, entryPoint: typeof(SkiaPhotoReview));

    [Fact]
    public Task FailedReplacementKeepsTheSavedEditsAndRetryRefreshesBothPicturesWithoutChangingIds() =>
        photos.Renderer.InvokeAsync(ReplaceAfterFailureAsync);

    private static Task ReplaceAfterFailureAsync() =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var before = Rows(db);
            await app.AssertSidebarPixelsAsync(5, "BRYG");
            await app.OpenPhotoProfileByKeyboardAsync(5);
            await app.OpenProfileAlbumAsync(1, [2, 1], keyboard: true);
            await app.ReviewReplacementAsync(1, Download(db, "new.jpg", Camera(3)), keyboard: true);
            Sql(db, """
                CREATE TRIGGER reject_photo AFTER UPDATE OF file_key ON photos
                    BEGIN SELECT RAISE(ABORT, 'Interrupted replacement'); END;
                """);
            await app.RejectPictureChangeAsync(replace: true, keyboard: true);
            Sql(db, "DROP TRIGGER reject_photo;");
            Assert.Equal(before, Rows(db));
            await app.AssertSidebarPixelsAsync(5, "BRYG");
            await app.SavePictureChangeAsync(replace: true, keyboard: true);
            await app.AssertSidebarPixelsAsync(5, "YBGR");
            await app.AssertSidebarPixelsAsync(17, "RGBY");
            await app.ReturnToProfileAsync(keyboard: true);
            await app.AssertMainPixelsAsync(96, 64, "YBGR");
            var main = Assert.Single(Rows(db), row => row.Main == 5);
            Assert.Equal(before[0].Id, main.Id);
            Assert.NotEqual(before[0].Key, main.Key);
        }, entryPoint: typeof(SkiaPhotoReview));
}
