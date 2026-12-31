using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableBackupData;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class ProfileViewerSpecs
{
    [Theory]
    [InlineData(720, 600, true)]
    [InlineData(980, 800, false)]
    [InlineData(1040, 800, true)]
    [InlineData(1280, 800, false)]
    public Task TheScaleAndFitStayTogetherBetweenGalleryAndOriginalAboveTheSelectedActions(
        int width, int height, bool larger) =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            app.SetDiaryDisplay(dark: !larger, larger);
            await app.SelectOrchidAsync(5);
            await app.EnterProfileAlbumAsync(keyboard: true);
            app.StepInViewer(next: true, keyboard: true);
            await app.AssertDiaryPhotoAsync(1, 2, 2, "2021", "Blue pot", main: true);
            app.AssertViewerTools("Blue pot", original: false);
            app.TabAcrossViewerTools();
            await app.InspectOriginalAsync(keyboard: true);
            app.AssertViewerTools("Blue pot", original: true);
            await app.BackToPreviewAsync(keyboard: true);
            app.AssertViewerTools("Blue pot", original: false);
        }, new(width, height));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task MagnifyingAndPanningStopsAtTheEdgesAndFitRecentersWithoutChangingThePicture(bool keyboard) =>
        MainPhotoSkia.RunAsync(InspectDetailsAsync, keyboard);

    private static Task InspectDetailsAsync(bool keyboard) =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            await app.OpenPhotoProfileByKeyboardAsync(5);
            await app.WaitForMainPreviewAsync();
            await app.EnterProfileAlbumAsync(keyboard: true);
            await app.AssertAlbumPixelsAsync(2, 96, 64, "RGBY");
            var before = LiveFiles(app.DatabasePath);
            app.InspectBothCorners(keyboard);
            app.FitPicture(keyboard);
            app.AssertFittedPicture();
            await app.AssertAlbumPixelsAsync(2, 96, 64, "RGBY");
            app.MagnifyPicture(keyboard);
            app.StepInViewer(next: true, keyboard);
            await app.AssertAlbumPixelsAsync(1, 32, 48, "BRYG");
            app.AssertFittedPicture();
            Assert.Equal(before, LiveFiles(app.DatabasePath));
        }, new(1280, 800), typeof(SkiaPhotoReview));

    [Fact]
    public Task FullScreenKeepsTheOriginalAndZoomAndEscapeReturnsOneLayerAtATime() =>
        MainPhotoSkia.RunAsync(LeaveInspectionAsync);

    private static Task LeaveInspectionAsync() =>
        CollectionAppDriver.RunWithSetupAsync(db =>
        {
            SeedAlbum(db);
            var notes = string.Concat(Enumerable.Repeat("Look for fresh roots near the stake.\n", 45));
            Assert.True(new OrchidStore(db).SaveNotes(5, notes));
        }, async app =>
        {
            app.Search("Vanda");
            await app.OpenPhotoProfileByKeyboardAsync(5);
            await app.WaitForMainPreviewAsync();
            var position = await app.OpenViewerFromProfileAsync();
            app.StepInViewer(next: true, keyboard: true);
            await app.AssertAlbumPixelsAsync(1, 32, 48, "BRYG");
            await app.InspectOriginalAsync(keyboard: true);
            await app.AssertAlbumPixelsAsync(1, 96, 64, "RGBY");
            app.MagnifyPicture(keyboard: true);
            app.EnterFullScreen(keyboard: true);
            app.AssertFullScreenPhoto(1, "2021", "Blue pot", "2 of 2", main: true);
            app.AssertMagnifiedOriginal(96, 64, "RGBY");
            await app.CancelFullScreenRemovalAsync(1);
            app.ExitFullScreen(escape: true);
            app.AssertMagnifiedOriginal(96, 64, "RGBY");
            app.EscapeOriginal();
            await app.AssertAlbumPixelsAsync(1, 32, 48, "BRYG");
            app.AssertFittedPicture();
            await app.EscapeDiaryAsync();
            app.AssertViewerReturn(position);
        }, new(720, 600), typeof(SkiaPhotoReview));

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public Task FullScreenContainsFocusAndReturnsToThePhotoReachedWithinIt(bool archived, bool keyboard) =>
        CollectionAppDriver.RunWithSetupAsync(db =>
        {
            SeedAlbum(db);
            if (archived)
                Assert.True(new OrchidStore(db).Archive(5, "Sold", "2024", ""));
        }, async app =>
        {
            app.SetDiaryDisplay(dark: false, larger: false);
            if (archived)
                app.SwitchToArchive();
            await app.SelectOrchidAsync(5);
            await app.WaitForMainPreviewAsync();
            await app.EnterProfileAlbumAsync(keyboard);
            await app.AssertDiaryPhotoAsync(2, 1, 2, "April 2023", "", main: false);
            app.EnterFullScreen(keyboard, maximized: archived);
            app.AssertFullScreenPhoto(2, "April 2023", "", "1 of 2", main: false);
            app.TabAroundFullScreen();
            app.StepInFullScreen(keyboard);
            app.AssertFullScreenPhoto(1, "2021", "Blue pot", "2 of 2", main: true);
            await app.InspectOriginalAsync(keyboard);
            app.MagnifyPicture(keyboard);
            app.FitPicture(keyboard);
            await app.BackToPreviewAsync(keyboard);
            app.ExitFullScreen(escape: false, keyboard, maximized: archived);
            await app.AssertDiaryPhotoAsync(1, 2, 2, "2021", "Blue pot", main: true);
            await app.ReturnToProfileAsync(keyboard);
        }, new(1280, 800));

    [Fact]
    public Task GalleryKeepsTileNavigationInFullScreenAndChoosingAPictureReturnsToFit() =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            await app.SelectOrchidAsync(5);
            await app.EnterProfileAlbumAsync(keyboard: true);
            await app.OpenDiaryGridAsync(keyboard: true);
            app.EnterFullScreen(keyboard: true);
            app.PickNextFullScreenTile();
            app.AssertFullScreenPhoto(1, "2021", "Blue pot", "2 of 2", main: true);
            app.ExitFullScreen(escape: true);
            await app.AssertDiaryPhotoAsync(1, 2, 2, "2021", "Blue pot", main: true);
        }, new(720, 600));

    [Fact]
    public Task DoubleClickEntersFullScreenAndActionsEditReplaceAndRemoveOnlyTheDisplayedPhoto() =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            await app.SelectOrchidAsync(5);
            await app.WaitForMainPreviewAsync();
            await app.EnterProfileAlbumAsync(keyboard: false);
            await app.AssertDiaryPhotoAsync(2, 1, 2, "April 2023", "", main: false);
            app.DoubleClickPicture();
            app.AssertFullScreenPhoto(2, "April 2023", "", "1 of 2", main: false);
            await app.EditFullScreenCaptionAsync(2, "Fresh roots");
            await app.SetFullScreenMainAsync(2);
            app.AssertFullScreenPhoto(2, "April 2023", "Fresh roots", "1 of 2", main: true);
            var replacement = Download(app.DatabasePath, "bud.jpg", Camera(6));
            await app.ReplaceFullScreenPhotoAsync(2, replacement);
            app.AssertFullScreenPhoto(2, "April 2023", "Fresh roots", "1 of 2", main: true);
            await app.RemoveFullScreenPhotoAsync(2, last: false);
            app.AssertFullScreenPhoto(1, "2021", "Blue pot", "1 of 1", main: true);
            await app.InspectOriginalAsync(keyboard: true);
            app.MagnifyPicture(keyboard: true);
            await app.BackToPreviewAsync(keyboard: true);
            await app.RemoveFullScreenPhotoAsync(1, last: true);
            await app.AssertCompactEmptyProfileAsync();
            Assert.Equal(5L, app.SelectedOrchid?.Id);
            Assert.Equal(Camera(6), File.ReadAllBytes(replacement));
        }, new(720, 600));
}
