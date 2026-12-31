using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class ProfileViewerMixedInputSpecs
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task AfterDraggingTheOriginalKeyboardPanFitAndFullScreenKeepTheSamePhoto(bool panWithArrow) =>
        MainPhotoSkia.RunAsync(ContinueByKeyboardAsync, panWithArrow);

    private static Task ContinueByKeyboardAsync(bool panWithArrow) =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            await app.OpenPhotoProfileByKeyboardAsync(5);
            await app.WaitForMainPreviewAsync();
            await app.EnterProfileAlbumAsync(keyboard: true);
            app.StepInViewer(next: true, keyboard: true);
            await app.AssertAlbumPixelsAsync(1, 32, 48, "BRYG");
            await app.InspectOriginalAsync(keyboard: false);
            await app.AssertAlbumPixelsAsync(1, 96, 64, "RGBY");
            app.DragInsideMagnifiedPicture();

            if (panWithArrow)
                app.PanOriginalWithShiftRight();
            app.FitPicture(keyboard: true);
            app.AssertOriginalCentered();
            app.EnterFullScreen(keyboard: true);
            app.AssertFullScreenPhoto(1, "2021", "Blue pot", "2 of 2", main: true);
            app.AssertOriginalCentered();
            app.ExitFullScreen(escape: true);
            app.AssertOriginalCentered();
            await app.AssertAlbumPixelsAsync(1, 96, 64, "RGBY");
        }, new(1280, 800), typeof(SkiaPhotoReview));
}
