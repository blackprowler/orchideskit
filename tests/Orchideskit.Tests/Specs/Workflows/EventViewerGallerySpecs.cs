using Avalonia;
using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.PortableBackupData;
using static Orchideskit.Tests.Specs.Workflows.EventPhotoCorrectionScenario;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class EventViewerGallerySpecs
{
    [Theory]
    [InlineData(1280, 800, true)]
    [InlineData(720, 600, true)]
    [InlineData(720, 600, false)]
    public Task GalleryFocusIsSeparateFromActivationAndTilesBelongOnlyToTheCurrentBloom(
        int width, int height, bool keyboard) =>
        CollectionAppDriver.RunWithSetupAsync(SeedLongHistory, async app =>
        {
            app.SetDiaryDisplay(dark: keyboard, larger: false);
            app.Search("Vanda");
            await app.SelectOrchidAsync(5);
            var bloom = Entry(app);
            var other = Entry(app, 401);
            var position = await app.EnterHistoryDiaryAsync(bloom, 12, preview: 0, keyboard);
            await app.AssertEventDiaryAsync(bloom, numbered: true);
            await app.OpenEventGalleryAsync(12, 0, "Bloom caption", keyboard);
            if (keyboard)
                app.FocusNextEventTile(tryNextRow: true);
            app.ActivateEventTile(1, keyboard, enter: true);
            await app.AssertEventDiaryAsync(bloom, numbered: true);
            app.AssertEventPictureLabel(2, 12, "Opened today");
            app.AssertFittedPicture();

            await app.OpenEventGalleryAsync(12, 1, "Opened today", keyboard);
            if (keyboard)
                app.FocusNextEventTile(tryNextRow: false);
            app.ShowCurrentEventPhoto(keyboard);
            await app.AssertEventDiaryAsync(bloom, numbered: true);
            app.AssertEventPictureLabel(2, 12, "Opened today");

            // The other Bloom has the same date and note, but only one photo.
            await app.OpenEventGalleryAsync(12, 1, "Opened today", keyboard);
            app.SelectDiaryEvent(0, keyboard);
            await app.AssertEventDiaryAsync(other, numbered: true);
            app.AssertSingleEventPicture();
            app.AssertEventPictureLabel(1, 1, "Another flower");
            await app.ReturnToHistoryAsync(bloom, 12, preview: 0, keyboard);
            app.AssertHistoryPosition(position);
        }, new(width, height));

    [Fact]
    public Task PickingATileDuringAnOriginalReadCannotFlashThePreviousPicture() =>
        MainPhotoSkia.RunAsync(PickDuringReadAsync);

    private static Task PickDuringReadAsync() =>
        CollectionAppDriver.RunWithSetupAsync(SeedHistory, async app =>
        {
            await app.OpenPhotoProfileByKeyboardAsync(5);
            var bloom = Entry(app);
            await app.EnterHistoryDiaryAsync(bloom, 3, preview: 0, keyboard: true);
            await app.AssertEventDiaryAsync(bloom, numbered: true);
            var shown = await app.HoldEventOriginalAsync(async id =>
            {
                Assert.Equal(3L, id);
                await app.OpenEventGalleryAsync(3, 0, "Bloom caption", keyboard: true);
                app.FocusNextEventTile(tryNextRow: false);
                app.ActivateEventTile(1, keyboard: true);
            }, () => app.AssertEventDiaryAsync(bloom, numbered: true));
            Assert.DoesNotContain(new PixelSize(96, 64), shown);
            app.AssertEventPictureLabel(2, 3, "Opened today");
            app.AssertDiaryEventPixels(32, 48, "BRYG");
            app.AssertFittedPicture();
        }, entryPoint: typeof(SkiaPhotoReview));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task ReflowKeepsTheSecondPhotoAndReachableControlsAndReturnsToTheOpeningHistoryPreview(bool dark) =>
        CollectionAppDriver.RunWithSetupAsync(SeedLongHistory, async app =>
        {
            app.SetDiaryDisplay(dark, larger: true);
            app.Search("Vanda");
            await app.SelectOrchidAsync(5);
            var bloom = Entry(app);
            var position = await app.EnterHistoryDiaryAsync(bloom, 12, preview: 1, keyboard: true);
            await app.AssertEventDiaryAsync(bloom, numbered: true);
            app.AssertEventViewerCommands(5);
            app.AssertEventDiaryLayout(narrow: false);
            app.ResizeEventDiary(narrow: true);
            app.AssertEventViewerCommands(5);
            app.AssertEventPictureLabel(2, 12, "Opened today");
            await app.InspectOriginalAsync(keyboard: true);
            await app.BackToPreviewAsync(keyboard: true);
            app.AssertEventDiaryLayout(narrow: true);
            app.ResizeEventDiary(narrow: false);
            await app.AssertEventDiaryAsync(bloom, numbered: true);
            app.AssertEventPictureLabel(2, 12, "Opened today");
            app.AssertEventViewerCommands(5);
            await app.ReturnToHistoryAsync(bloom, 12, preview: 1);
            app.AssertHistoryPosition(position);
        }, new(1280, 800));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task PanToBothEdgesFitAndStepFromLandscapeToPortraitWithoutSavingTheInspection(bool keyboard) =>
        MainPhotoSkia.RunAsync(InspectCornersAsync, keyboard);

    private static Task InspectCornersAsync(bool keyboard) =>
        CollectionAppDriver.RunWithSetupAsync(SeedHistory, async app =>
        {
            await app.OpenPhotoProfileByKeyboardAsync(5);
            var bloom = Entry(app);
            await app.EnterHistoryDiaryAsync(bloom, 3, preview: 0, keyboard);
            await app.AssertEventDiaryAsync(bloom, numbered: true);
            var before = LiveFiles(app.DatabasePath);
            app.InspectEventCorners(keyboard);
            app.AssertEventPictureLabel(1, 3, "Bloom caption");
            app.AssertDiaryEventPixels(96, 64, "RGBY");
            app.MagnifyPicture(keyboard);
            app.StepInViewer(next: true, keyboard);
            await app.AssertEventDiaryAsync(bloom, numbered: true);
            app.AssertFittedPicture();
            app.AssertEventPictureLabel(2, 3, "Opened today");
            app.AssertDiaryEventPixels(32, 48, "BRYG");
            Assert.Equal(before, LiveFiles(app.DatabasePath));
        }, new(1280, 800), typeof(SkiaPhotoReview));
}
