using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableBackupData;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class ProfileDiarySpecs
{
    // The main picture is third. IDs 3 and 4 belong to a Bloom and the other Vanda.
    private static void SeedDiary(string database)
    {
        SeedAlbum(database);
        var spike = Download(database, "spike.png", Picture(width: 960, height: 480));
        var roots = Download(database, "roots.png", Picture(width: 480, height: 960));
        new OrchidStore(database).Import(5, null, [(spike, "2023-04", "Second spike"), (roots, null, "Root tips")]);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public Task BrowseFromTheNewestPhotoThroughTiesAndUnknownDatesWithoutWrappingOrChangingMain(
        bool archived, bool keyboard) =>
        CollectionAppDriver.RunWithSetupAsync(db =>
        {
            SeedDiary(db);
            if (archived)
                Assert.True(new OrchidStore(db).Archive(5, "Sold", "2024", ""));
        }, async app =>
        {
            if (archived)
                app.SwitchToArchive();
            await app.SelectOrchidAsync(5);
            // History and pictures load independently. Let the picture reader release
            // collection.db before the snapshot opens it for hashing on Windows.
            await app.WaitForMainPreviewAsync();
            var before = LiveFiles(app.DatabasePath);
            await app.EnterProfileAlbumAsync(keyboard);
            await app.AssertDiaryPhotoAsync(2, 1, 4, "April 2023", "", main: false);
            app.StepInViewer(next: false, keyboard);
            await app.AssertDiaryPhotoAsync(2, 1, 4, "April 2023", "", main: false);
            app.StepInViewer(next: true, keyboard);
            await app.AssertDiaryPhotoAsync(5, 2, 4, "April 2023", "Second spike", main: false);
            app.StepInViewer(next: true, keyboard);
            await app.AssertDiaryPhotoAsync(1, 3, 4, "2021", "Blue pot", main: true);
            app.StepInViewer(next: true, keyboard);
            await app.AssertDiaryPhotoAsync(6, 4, 4, "Date unknown", "Root tips", main: false);
            app.StepInViewer(next: true, keyboard);
            await app.AssertDiaryPhotoAsync(6, 4, 4, "Date unknown", "Root tips", main: false);
            app.StepInViewer(next: false, keyboard);
            await app.AssertDiaryPhotoAsync(1, 3, 4, "2021", "Blue pot", main: true);
            if (keyboard)
                app.AssertDateSelectorTabStop();
            app.SelectDiaryPhoto(2, keyboard);
            await app.AssertDiaryPhotoAsync(2, 1, 4, "April 2023", "", main: false);
            Assert.DoesNotContain("Blue pot", app.VisibleAlbumText);
            Assert.DoesNotContain("Other plant", app.VisibleAlbumText);
            Assert.DoesNotContain("Bloom caption", app.VisibleAlbumText);
            if (keyboard)
                await app.EscapeDiaryAsync();
            else
                await app.ReturnToProfileAsync();
            Assert.Equal(before, LiveFiles(app.DatabasePath));
        });

    [Fact]
    public Task OnePhotoHasItsOwnCaptionAndActionsWithoutArrowsOrGalleryAndRemovingItReturnsToAddPhotos() =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            await app.SelectOrchidAsync(17);
            await app.EnterProfileAlbumAsync(keyboard: true);
            await app.AssertDiaryPhotoAsync(4, 1, 1, "2020", "Other plant", main: true);
            app.TabThroughDiaryActions(4, main: true);
            await app.ReviewPhotoRemovalAsync(4, keyboard: true);
            await app.SavePictureChangeAsync(replace: false, keyboard: true);
            await app.AssertProfileSproutAsync();
            Assert.Equal(17L, app.SelectedOrchid?.Id);
            Assert.DoesNotContain(Rows(app.DatabasePath), row => row.Orchid == 17);
        }, new(720, 600));

    [Theory]
    [InlineData(720, 600, false)]
    [InlineData(720, 600, true)]
    [InlineData(1280, 800, false)]
    [InlineData(1280, 800, true)]
    public Task GalleryFocusDoesNotChangeTheSelectedPhotoUntilATileIsActivated(int width, int height, bool keyboard) =>
        CollectionAppDriver.RunWithSetupAsync(SeedDiary, async app =>
        {
            await app.SelectOrchidAsync(5);
            await app.WaitForMainPreviewAsync();
            var before = LiveFiles(app.DatabasePath);
            await app.EnterProfileAlbumAsync(keyboard);
            await app.OpenDiaryGridAsync(keyboard);
            if (keyboard)
            {
                app.FocusAdjacentTile(next: true, vertical: true);
                app.FocusAdjacentTile(next: false, vertical: true);
                app.FocusAdjacentTile(next: true);
            }
            app.PickDiaryTile(1, keyboard, enter: true);
            await app.AssertDiaryPhotoAsync(5, 2, 4, "April 2023", "Second spike", main: false);
            await app.OpenDiaryGridAsync(keyboard);
            if (keyboard)
                app.FocusAdjacentTile(next: true);
            app.PickDiaryTile(2, keyboard);
            await app.AssertDiaryPhotoAsync(1, 3, 4, "2021", "Blue pot", main: true);
            await app.OpenDiaryGridAsync(keyboard);
            if (keyboard)
                app.FocusAdjacentTile(next: false);
            app.ShowSelectedPhoto(keyboard);
            await app.AssertDiaryPhotoAsync(1, 3, 4, "2021", "Blue pot", main: true);
            Assert.Equal(before, LiveFiles(app.DatabasePath));
        }, new(width, height));

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public Task DatesMoveBelowTheActionsAndBackWithoutLosingTheSecondPictureOrFocus(bool dark, bool larger) =>
        CollectionAppDriver.RunWithSetupAsync(SeedDiary, async app =>
        {
            app.SetDiaryDisplay(dark, larger);
            await app.SelectOrchidAsync(5);
            await app.EnterProfileAlbumAsync(keyboard: true);
            app.StepInViewer(next: true, keyboard: true);
            await app.AssertDiaryPhotoAsync(5, 2, 4, "April 2023", "Second spike", main: false);
            app.AssertDiaryLayout(narrow: false);
            app.ResizeDiary(narrow: true);
            await app.AssertDiaryPhotoAsync(5, 2, 4, "April 2023", "Second spike", main: false);
            app.TabThroughDiaryActions(5, main: false);
            app.ResizeDiary(narrow: false);
            await app.AssertDiaryPhotoAsync(5, 2, 4, "April 2023", "Second spike", main: false);
            await app.EscapeDiaryAsync();
        }, new(1280, 800));

    [Fact]
    public Task SharedActionsFollowTheSelectedIdAfterAReorderMainChoiceAndCancelledRemoval() =>
        CollectionAppDriver.RunWithSetupAsync(SeedDiary, async app =>
        {
            var before = Rows(app.DatabasePath);
            await app.SelectOrchidAsync(5);
            await app.EnterProfileAlbumAsync(keyboard: true);
            app.SelectDiaryPhoto(5, keyboard: true);
            await app.EditPhotoAsync(1, keyboard: true);
            app.AssertPhotoDraft(0, "2023-04", "Second spike");
            app.SetPhotoDraft(0, "2024-06-02", "First bud");
            await app.SavePhotoChangesAsync(keyboard: true);
            app.AssertPhotoEditFocused(0);
            await app.AssertDiaryPhotoAsync(5, 1, 4, "2 June 2024", "First bud", main: false);
            await app.ChooseMainAsync(5, keyboard: true);
            await app.AssertDiaryPhotoAsync(5, 1, 4, "2 June 2024", "First bud", main: true);
            app.TabThroughDiaryActions(5, main: true);
            await app.ReviewPhotoRemovalAsync(5, keyboard: true);
            await app.CancelPictureChangeAsync(5, replace: false, keyboard: true);
            await app.AssertDiaryPhotoAsync(5, 1, 4, "2 June 2024", "First bud", main: true);
            await app.AssertProfileAlbumAsync(5, 5, 2, 1, 6);
            before[0] = before[0] with { Main = null };
            before[4] = before[4] with { Main = 5, Date = "2024-06-02", Caption = "First bud" };
            Assert.Equal(before, Rows(app.DatabasePath));
        }, new(720, 600));

    [Fact]
    public Task TheViewerFitsTheOptimizedLandscapePortraitAndEditedPictureWithoutChangingTheFiles() =>
        MainPhotoSkia.RunAsync(CheckFittedPreviewsAsync);

    private static Task CheckFittedPreviewsAsync() =>
        CollectionAppDriver.RunWithSetupAsync(SeedDiary, async app =>
        {
            await app.OpenPhotoProfileByKeyboardAsync(5);
            await app.WaitForMainPreviewAsync();
            var before = LiveFiles(app.DatabasePath);
            await app.EnterProfileAlbumAsync(keyboard: true);
            app.StepInViewer(next: true, keyboard: true);
            await app.AssertAlbumPixelsAsync(5, 960, 480, "RGBY");
            app.AssertDiaryLayout(narrow: false);
            app.StepInViewer(next: true, keyboard: true);
            await app.AssertAlbumPixelsAsync(1, 32, 48, "BRYG");
            app.StepInViewer(next: true, keyboard: true);
            await app.AssertAlbumPixelsAsync(6, 480, 960, "RGBY");
            app.AssertDiaryLayout(narrow: false);
            await app.OpenDiaryGridAsync(keyboard: true);
            app.ShowSelectedPhoto(keyboard: true);
            await app.AssertAlbumPixelsAsync(6, 480, 960, "RGBY");
            await app.ReturnToProfileAsync(keyboard: true);
            await app.AssertMainPixelsAsync(32, 48, "BRYG");
            Assert.Equal(before, LiveFiles(app.DatabasePath));
        }, new(1280, 800), typeof(SkiaPhotoReview));

    [Fact]
    public Task NavigatingWhileTheFirstPreviewIsBlockedSkipsTheSupersededSelectionAndShowsOnlyTheLastPicture() =>
        MainPhotoSkia.RunAsync(CheckPendingPreviewsAsync);

    private static Task CheckPendingPreviewsAsync() =>
        CollectionAppDriver.RunWithSetupAsync(SeedDiary, async app =>
        {
            var db = app.DatabasePath;
            var before = Rows(db);
            await app.OpenPhotoProfileByKeyboardAsync(5);
            await app.WaitForMainPreviewAsync();
            var first = Path.Combine(PreviewsFor(db), before[1].Key + ".jpg");
            var skipped = Path.Combine(PreviewsFor(db), before[4].Key + ".jpg");
            File.Delete(first);
            File.Delete(skipped);
            await app.HoldPreviewPublicationAsync(async () =>
            {
                await app.EnterProfileAlbumAsync(keyboard: true);
                app.AssertWaitingForDiaryPhoto(2);
                app.StepInViewer(next: true, keyboard: true);
                app.AssertWaitingForDiaryPhoto(5);
                app.StepInViewer(next: true, keyboard: true);
                app.StepInViewer(next: true, keyboard: true);
                app.AssertWaitingForDiaryPhoto(6);
            });
            await app.AssertAlbumPixelsAsync(6, 480, 960, "RGBY");
            await app.AssertDiaryPhotoAsync(6, 4, 4, "Date unknown", "Root tips", main: false);
            await app.ReopenAsync();
            Assert.True(File.Exists(first));
            Assert.False(File.Exists(skipped), "A superseded selection published a preview.");
            Assert.Equal(before, Rows(db));
        }, entryPoint: typeof(SkiaPhotoReview));

    [Fact]
    public Task AReplacedPhotoKeepsItsIdButDropsItsOldViewerAndGalleryPixelsEvenWhenReloadIsNeeded() =>
        MainPhotoSkia.RunAsync(CheckReplacementReloadAsync);

    private static Task CheckReplacementReloadAsync() =>
        CollectionAppDriver.RunWithSetupAsync(SeedDiary, async app =>
        {
            var db = app.DatabasePath;
            var original = Rows(db)[4];
            var replacement = Download(db, "replacement.jpg", Camera(3));
            await app.OpenPhotoProfileByKeyboardAsync(5);
            await app.EnterProfileAlbumAsync(keyboard: true);
            await app.OpenDiaryGridAsync(keyboard: true);
            app.FocusAdjacentTile(next: true);
            app.PickDiaryTile(1, keyboard: true);
            await app.AssertAlbumPixelsAsync(5, 960, 480, "RGBY");
            await app.ReviewReplacementAsync(5, replacement, keyboard: true);
            await app.CapturePictureChangeAsync(replace: true, afterStaging: file =>
                Directory.CreateDirectory(Path.Combine(PreviewsFor(db), Path.GetFileName(file) + ".jpg")));
            await app.WaitForAlbumReloadAsync();
            app.AssertWaitingForDiaryPhoto(5);
            var saved = Rows(db);
            Assert.NotEqual(original.Key, saved[4].Key);
            await app.ReloadAfterPictureChangeAsync(() =>
                Directory.Delete(Path.Combine(PreviewsFor(db), saved[4].Key + ".jpg")));
            await app.AssertDiaryPhotoAsync(5, 2, 4, "April 2023", "Second spike", main: false);
            await app.AssertAlbumPixelsAsync(5, 96, 64, "YBGR");
            await app.OpenDiaryGridAsync(keyboard: true);
            app.AssertSelectedTilePixels(96, 64, "YBGR");
            Assert.Equal(saved, Rows(db));
        }, entryPoint: typeof(SkiaPhotoReview));
}
