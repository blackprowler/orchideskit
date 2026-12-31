using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableBackupData;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class ProfilePhotoLayoutSpecs
{
    [Theory]
    [InlineData(720, 600, 252)]
    [InlineData(1280, 800, 282)]
    public Task OnePhotoFitsBesideItsFilenameDateCalendarAndCaption(int width, int height, int side) =>
        ReviewAsync(width, height, [Picture(width: 640, height: 640)], (app, files) =>
        {
            app.AssertPhotoReviewRow(0, files[0], side, narrow: width == 720);
            app.AssertPhotoReviewActions(1);
        });

    [Theory]
    [InlineData(720, 600, 252)]
    [InlineData(1280, 800, 282)]
    public Task TenPhotosKeepTheirFieldsAndFixedActionsWhileScrollingToTheEndAndBack(
        int width, int height, int side)
    {
        // Distinct square originals keep every row editable without a duplicate warning.
        var pictures = Enumerable.Range(0, 10).Select(i => Picture(width: 640 + 2 * i, height: 640 + 2 * i)).ToArray();
        return ReviewAsync(width, height, pictures, (app, files) =>
        {
            var narrow = width == 720;
            app.AssertPhotoReviewOrder();
            app.AssertPhotoReviewRow(0, files[0], side, narrow);
            if (!narrow)
                app.AssertPhotoReviewRow(1, files[1], side, narrow);
            var actions = app.AssertPhotoReviewActions(10);
            app.SetPhotoDraft(0, "2024-05", "First flowers");

            app.ScrollPhotoReview(toEnd: true);
            app.AssertPhotoReviewRow(9, files[9], side, narrow);
            Assert.Equal(actions, app.AssertPhotoReviewActions(10));
            app.SetPhotoDraft(9, "2025", "New roots");

            app.ScrollPhotoReview(toEnd: false);
            app.AssertPhotoReviewRow(0, files[0], side, narrow);
            Assert.Equal(actions, app.AssertPhotoReviewActions(10));
            app.AssertPhotoDraft(0, "2024-05", "First flowers");
            app.AssertPhotoDraft(9, "2025", "New roots");
        });
    }

    [Theory]
    [InlineData(720, 600, 252)]
    [InlineData(1280, 800, 282)]
    public Task LandscapeAndPortraitPreviewsHaveEnoughPixelsForTheReviewSquare(int width, int height, int side) =>
        ReviewAsync(width, height, [Picture(width: 960, height: 480), Picture(width: 480, height: 960)], (app, _) =>
        {
            var landscape = app.PhotoReviewPixels(0);
            var portrait = app.PhotoReviewPixels(1);
            Assert.InRange(landscape.Width, side, 960);
            Assert.InRange(portrait.Height, side, 960);
            Assert.InRange(Math.Abs(landscape.Width - 2 * landscape.Height), 0, 1);
            Assert.InRange(Math.Abs(portrait.Height - 2 * portrait.Width), 0, 1);
        });

    private static Task ReviewAsync(int width, int height, byte[][] pictures, Action<CollectionAppDriver, string[]> check) =>
        CollectionAppDriver.RunWithSetupAsync(SeedPair, async app =>
        {
            var files = pictures.Select((bytes, i) => Download(app.DatabasePath, $"Bloom {i + 1}.png", bytes)).ToArray();
            await app.OpenPhotoProfileByKeyboardAsync(5);
            var before = LiveFiles(app.DatabasePath);
            try
            {
                await app.ReviewPhotosByKeyboardAsync(files);
                check(app, files);
                await app.CancelPhotosAsync(escape: true);
            }
            finally
            {
                await app.DismissOpenPhotoDialogAsync();
            }
            Assert.Equal(before, LiveFiles(app.DatabasePath));
        }, new(width, height), typeof(SkiaPhotoReview));
}
