using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class ProfileAlbumPreviewSpecs
{
    private const int Side = 192;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task MainAndOtherAlbumPreviewsEachFillA192DipSquare(bool narrow) =>
        MainPhotoSkia.RunAsync(CheckSquaresAsync, narrow);

    private static Task CheckSquaresAsync(bool narrow) =>
        WithAlbumAsync(narrow, Picture(width: 640, height: 640), app =>
        {
            app.AssertAlbumSquare(0, Side);
            app.AssertAlbumSquare(1, Side);
        });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task LandscapeThumbnailKeepsItsProportionsAndEnoughPixelsToFillTheSquare(bool narrow) =>
        MainPhotoSkia.RunAsync(CheckLandscapeAsync, narrow);

    private static Task CheckLandscapeAsync(bool narrow) =>
        WithAlbumAsync(narrow, Picture(width: 960, height: 480), app =>
        {
            var pixels = app.AlbumPreviewPixels(1);
            Assert.InRange(pixels.Height, Side, 480);
            Assert.InRange(Math.Abs(pixels.Width - 2 * pixels.Height), 0, 1);
        });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task PortraitThumbnailKeepsItsProportionsAndEnoughPixelsToFillTheSquare(bool narrow) =>
        MainPhotoSkia.RunAsync(CheckPortraitAsync, narrow);

    private static Task CheckPortraitAsync(bool narrow) =>
        WithAlbumAsync(narrow, Picture(width: 480, height: 960), app =>
        {
            var pixels = app.AlbumPreviewPixels(1);
            Assert.InRange(pixels.Width, Side, 480);
            Assert.InRange(Math.Abs(pixels.Height - 2 * pixels.Width), 0, 1);
        });

    // Keep the picture under test off the main slot, which already gets the full optimized image.
    private static Task WithAlbumAsync(bool narrow, byte[] other, Action<CollectionAppDriver> check) =>
        CollectionAppDriver.RunWithSetupAsync(db =>
        {
            SeedPair(db);
            var main = Download(db, "plant.png", Picture(width: 512, height: 512));
            var detail = Download(db, "detail.png", other);
            new OrchidStore(db).Import(5, null, [(main, "2024", "Whole plant"), (detail, "2023", "Roots")]);
        }, async app =>
        {
            await app.OpenPhotoProfileByKeyboardAsync(5);
            await app.OpenProfileAlbumAsync(1, [1, 2], keyboard: true);
            await app.OpenDiaryGridAsync(keyboard: true);
            check(app);
        }, narrow ? new(720, 600) : new(1280, 800), typeof(SkiaPhotoReview));
}
