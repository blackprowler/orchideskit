using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class ProfileDiaryRegressionSpecs
{
    private static void SeedCaptionedPhotos(string database)
    {
        SeedPair(database);
        var first = Download(database, "flowers.png", Picture());
        var side = Download(database, "side.jpg", Camera(6));
        var detail = Download(database, "detail.jpg", Camera(3));
        new OrchidStore(database).Import(5, null,
        [
            (first, "2024-05-17", "First flowers"),
            (side, "2024-05-15", "Side view"),
            (detail, "2024-05-12", "Flower detail")
        ]);
    }

    [Theory]
    [InlineData(720, 600, "Previous photo")]
    [InlineData(720, 600, "Next photo")]
    [InlineData(720, 600, "Gallery for profile photos")]
    [InlineData(720, 600, "Show selected photo")]
    [InlineData(1280, 800, "Previous photo")]
    [InlineData(1280, 800, "Next photo")]
    [InlineData(1280, 800, "Gallery for profile photos")]
    [InlineData(1280, 800, "Show selected photo")]
    public Task ViewerAndGalleryIconsAreCenteredInTheirButtons(int width, int height, string command) =>
        CollectionAppDriver.RunWithSetupAsync(SeedCaptionedPhotos, async app =>
        {
            await app.SelectOrchidAsync(5);
            await app.EnterProfileAlbumAsync(keyboard: true);
            app.StepInViewer(next: true, keyboard: true);
            await app.AssertDiaryPhotoAsync(2, 2, 3, "15 May 2024", "Side view", main: false);
            if (command == "Show selected photo")
                await app.OpenDiaryGridAsync(keyboard: true);
            app.AssertDiaryIconCentered(command);
        }, new(width, height));

    [Fact]
    public Task OpeningTheNarrowDiaryKeepsBackFocusedAndTheFirstDatedRowFullyVisible() =>
        CollectionAppDriver.RunWithSetupAsync(SeedCaptionedPhotos, async app =>
        {
            await app.SelectOrchidAsync(5);
            await app.EnterProfileAlbumAsync(keyboard: true);
            await app.AssertDiaryPhotoAsync(1, 1, 3, "17 May 2024", "First flowers", main: true);
            app.AssertDatedRowBelowCommands(backFocused: true);
        }, new(720, 600));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task SteppingThroughTheNarrowDiaryRevealsTheSelectedDateWithoutMovingTheArrows(bool keyboard) =>
        CollectionAppDriver.RunWithSetupAsync(SeedCaptionedPhotos, async app =>
        {
            await app.SelectOrchidAsync(5);
            await app.EnterProfileAlbumAsync(keyboard);
            await app.AssertDiaryPhotoAsync(1, 1, 3, "17 May 2024", "First flowers", main: true);
            var arrows = app.DiaryArrowPositions();
            app.StepWithoutScrolling(next: true, keyboard);
            await app.AssertDiaryPhotoAsync(2, 2, 3, "15 May 2024", "Side view", main: false);
            app.AssertDatedRowBelowCommands();
            Assert.Equal(arrows, app.DiaryArrowPositions());
            app.StepWithoutScrolling(next: true, keyboard);
            await app.AssertDiaryPhotoAsync(3, 3, 3, "12 May 2024", "Flower detail", main: false);
            app.AssertDatedRowBelowCommands();
            Assert.Equal(arrows, app.DiaryArrowPositions());
            app.StepWithoutScrolling(next: false, keyboard);
            await app.AssertDiaryPhotoAsync(2, 2, 3, "15 May 2024", "Side view", main: false);
            app.AssertDatedRowBelowCommands();
            Assert.Equal(arrows, app.DiaryArrowPositions());
        }, new(720, 600));

    [Fact]
    public Task RemovingTheMiddleMainPhotoShowsItsSuccessorAndTheFocusedBackButtonAtMinimumSize() =>
        CollectionAppDriver.RunWithSetupAsync(SeedCaptionedPhotos, async app =>
        {
            await app.SelectOrchidAsync(5);
            await app.EnterProfileAlbumAsync(keyboard: true);
            app.StepWithoutScrolling(next: true, keyboard: true);
            await app.AssertDiaryPhotoAsync(2, 2, 3, "15 May 2024", "Side view", main: false);
            await app.ChooseMainAsync(2, keyboard: true);
            await app.ReviewPhotoRemovalAsync(2, keyboard: true);
            await app.SavePictureChangeAsync(replace: false, keyboard: true);
            await app.AssertDiaryPhotoAsync(3, 2, 2, "12 May 2024", "Flower detail", main: true);
            app.AssertDatedRowBelowCommands(backFocused: true);
        }, new(720, 600));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task AfterBackTheKeyboardOpensMoreOnBackupUntilThePointerActuallyMovesOverRecover(bool enter) =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            await app.SelectOrchidAsync(5);
            await app.EnterProfileAlbumAsync(keyboard: false);
            await app.AssertDiaryPhotoAsync(2, 1, 2, "April 2023", "", main: false);
            await app.ReturnToProfileAsync();
            app.CheckMoreAfterDiaryReturn(enter);
            Assert.Equal(5L, app.SelectedOrchid?.Id);
        }, new(1280, 800));
}
