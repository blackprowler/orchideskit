using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Workflows.EventPhotoCorrectionScenario;
using static Orchideskit.Tests.Specs.Workflows.PhotoFramingScenario;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class PhotoFramingFeedbackSpecs
{
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public Task NarrowProfileTabsStayPutAndAnnounceTheSelectedPageInBothDirections(bool dark, bool keyboard) =>
        Run(SeedAlbum, async app =>
        {
            app.SetDiaryDisplay(dark, larger: false);
            await EditMainAsync(app, keyboard);
            var initial = app.PhotoTabCenters(cropSelected: false);
            await app.ShowCropAsync(keyboard);
            var cropping = app.PhotoTabCenters(cropSelected: true);
            app.ShowPhotoDetails(keyboard);
            var returned = app.PhotoTabCenters(cropSelected: false);
            await app.CancelProfileEditAsync(1, keyboard);

            Assert.Equal(initial, cropping);
            Assert.Equal(initial, returned);
        }, new(720, 600));

    [Fact]
    public Task FullScreenConfirmsTheSavedProfilePhotoUntilTheCollectorStepsToAnotherPicture() =>
        Run(SeedAlbum, async app =>
        {
            await app.OpenPhotoProfileByKeyboardAsync(5);
            await app.WaitForMainPreviewAsync();
            await app.EnterProfileAlbumAsync(keyboard: true);
            await app.AssertDiaryPhotoAsync(2, 1, 2, "April 2023", "", main: false);
            app.EnterFullScreen(keyboard: true);
            app.AssertNoFullScreenSaveNotice();

            await app.EditFullScreenFramingAsync(2);
            app.SetTrim("Left", 12);
            app.TurnPhoto(right: true);
            await app.SaveFullScreenFramingAsync(2);
            app.AssertFullScreenPhoto(2, "April 2023", "", "1 of 2", main: false);
            AssertFrame(app.DatabasePath, 2, (12, 0, 84, 64), 1);
            app.AssertFullScreenPhotoSaved(2);

            app.StepInFullScreen(keyboard: true);
            app.AssertFullScreenPhoto(1, "2021", "Blue pot", "2 of 2", main: true);
            app.AssertNoFullScreenSaveNotice();
            app.ExitFullScreen(escape: true);
            await app.AssertDiaryPhotoAsync(1, 2, 2, "2021", "Blue pot", main: true);
        }, new(1280, 800));
}
