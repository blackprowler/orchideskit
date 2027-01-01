using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Workflows.EventPhotoCorrectionScenario;
using static Orchideskit.Tests.Specs.Workflows.PhotoFramingScenario;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class PhotoFramingInputSpecs
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public Task KeyboardCanReachEveryTrimAndKeepTheSharedActionsInViewAtLargerText(bool narrow, bool dark) =>
        Run(SeedAlbum, async app =>
        {
            app.SetDiaryDisplay(dark, larger: true);
            await EditMainAsync(app);
            await app.ShowCropAsync();
            app.AssertTrimLayout(narrow);
            app.StepTrim("Top", increase: true);
            app.StepTrim("Bottom", increase: false);
            app.AssertTrim(16, 25, 16, 23);
            app.ShowPhotoDetails();
            app.AssertPhotoDraft(0, "2021", "Blue pot");
            await app.ShowCropAsync();
            app.AssertTrim(16, 25, 16, 23);
            await app.CancelProfileEditAsync(1, keyboard: true);
            AssertFrame(app.DatabasePath, 1, (24, 16, 48, 32), 1);
        }, narrow ? new(720, 600) : new(1280, 800));

    [Fact]
    public Task DragOppositeCornersBeyondTheSavedAreaAndMoveTheFreeRectangleToAnEdge() =>
        MainPhotoSkia.RunAsync(DragAsync);

    private static Task DragAsync() =>
        Run(SeedAlbum, async app =>
        {
            await EditMainAsync(app, keyboard: false);
            await app.ShowCropAsync(keyboard: false);
            app.AssertTrim(16, 24, 16, 24);
            // The rotated full image is 64 × 96. Widen it without changing
            // the height, then extend the bottom edge without changing the width.
            app.DragCrop(.25, .25, .125, .25);
            app.AssertTrim(8, 24, 16, 24);
            app.DragCrop(.75, .75, .75, .875);
            app.AssertTrim(8, 24, 16, 12);
            app.DragCrop(.5, .5, 1.25, -.25);
            app.AssertTrim(24, 0, 0, 36);
            await app.SavePhotoChangesAsync(keyboard: false);
            app.AssertPhotoEditFocused(1);
            AssertFrame(app.DatabasePath, 1, (0, 0, 60, 40), 1);
            await app.EditPhotoAsync(1);
            await app.ShowCropAsync(keyboard: false);
            app.AssertTrim(24, 0, 0, 36);
            await app.CancelProfileEditAsync(1, keyboard: false);
        }, new(1280, 800), typeof(SkiaPhotoReview));

    [Fact]
    public Task FourTurnsPreserveAnAsymmetricSelectionAndLeftRotationUsesTheMirroredCameraCoordinates() =>
        Run(db =>
        {
            SeedPair(db);
            var file = Download(db, "mirrored.jpg", Camera(7));
            new OrchidStore(db).Import(5, null, [(file, null, "Reflected")]);
        }, async app =>
        {
            await app.OpenPhotoProfileByKeyboardAsync(5);
            await app.EnterProfileAlbumAsync(keyboard: true);
            await app.EditPhotoAsync(0, keyboard: true);
            await app.ShowCropAsync();
            app.SetTrim("Left", 3);
            app.SetTrim("Top", 11);
            app.SetTrim("Right", 5);
            app.SetTrim("Bottom", 17);
            app.TurnPhoto(right: true);
            app.AssertTrim(17, 3, 11, 5);
            app.TurnPhoto(right: true);
            app.AssertTrim(5, 17, 3, 11);
            app.TurnPhoto(right: true);
            app.AssertTrim(11, 5, 17, 3);
            app.TurnPhoto(right: true);
            app.AssertTrim(3, 11, 5, 17);
            app.TurnPhoto(right: false);
            app.AssertTrim(11, 5, 17, 3);
            app.StepTrim("Left", increase: true);
            app.StepTrim("Right", increase: false);
            app.SetTrim("Bottom", 7);
            app.AssertTrim(12, 5, 16, 7);
            await app.SavePhotoChangesAsync(keyboard: true);
            await app.ReopenAsync();
            AssertFrame(app.DatabasePath, 1, (7, 12, 52, 68), 3);
            AssertPicture(app.OpenStore().Preview(1), 68, 52, "GRYB");
            AssertOriginals(app.DatabasePath, Camera(7));
        });

    [Fact]
    public Task AOnePixelSelectionAtTheLastCameraPixelCannotShrinkToZeroOrLeaveThePhoto() =>
        Run(SeedPhone, async app =>
        {
            await EditMainAsync(app);
            await app.ShowCropAsync();
            app.SetTrim("Left", 63);
            app.SetTrim("Top", 95);
            app.StepTrim("Left", increase: true);
            app.StepTrim("Right", increase: true);
            app.StepTrim("Bottom", increase: false);
            app.AssertTrim(63, 95, 0, 0);
            await app.SavePhotoChangesAsync(keyboard: true);
            await app.AssertDiaryPhotoAsync(1, 2, 2, "2021", "Blue pot", main: true);
            AssertFrame(app.DatabasePath, 1, (63, 95, 1, 1), 0);
            AssertPicture(app.OpenStore().Preview(1), 1, 1, "GGGG");
        });

    [Fact]
    public Task TrimBeyondTheOptimizedEdgeUsesOriginalPixelsAndDoesNotEnlargeTheResult() =>
        Run(db =>
        {
            SeedPair(db);
            var file = Download(db, "large.png", Picture(width: 3072, height: 1536));
            new OrchidStore(db).Import(5, null, [(file, null, "Leaves")]);
            File.Delete(file);
        }, async app =>
        {
            await app.OpenPhotoProfileByKeyboardAsync(5);
            await app.EnterProfileAlbumAsync(keyboard: true);
            await app.AssertDiaryPhotoAsync(1, 1, 1, "Date unknown", "Leaves", main: true);
            app.EnterFullScreen(keyboard: true);
            await app.EditFullScreenFramingAsync(1);
            app.SetTrim("Left", 2304);
            app.SetTrim("Right", 128);
            app.SetTrim("Top", 256);
            app.SetTrim("Bottom", 640);
            await app.SaveFullScreenFramingAsync(1);
            app.AssertFullScreenPhoto(1, "Date unknown", "Leaves", "1 of 1", main: true);
            app.ExitFullScreen(escape: true);
            AssertFrame(app.DatabasePath, 1, (2304, 256, 640, 640), 0);
            AssertPicture(app.OpenStore().Preview(1), 640, 640, "GGGG");
            Assert.Single(Rows(app.DatabasePath));
        });
}
