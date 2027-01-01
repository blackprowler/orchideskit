using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Workflows.EventPhotoCorrectionScenario;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class PhotoDiaryRegressionSpecs
{
    [Fact]
    public Task TheNextHealthyPhotoInTheSameEventClearsTheFailedPreviewAndItsReloadAction() =>
        MainPhotoSkia.RunAsync(StepPastFailureAsync);

    private static Task StepPastFailureAsync() =>
        CollectionAppDriver.RunWithSetupAsync(SeedHistory, async app =>
        {
            await app.OpenPhotoProfileByKeyboardAsync(5);
            var source = Entry(app);
            var failed = await app.OpenUnavailableEventPreviewAsync(source, count: 3, preview: 0);

            app.StepInViewer(next: true, keyboard: true);
            await app.AssertEventDiaryAsync(source, numbered: true);
            app.AssertDiaryEventPixels(32, 48, "BRYG");
            app.AssertEventPreviewRecovered(failed.Message);
        }, entryPoint: typeof(SkiaPhotoReview));

    [Fact]
    public Task EscapingDuringReloadRestoresTheScrolledHistoryPreviewWhenTheRowsReturn() =>
        CollectionAppDriver.RunWithSetupAsync(SeedLongHistory, async app =>
        {
            app.Search("Vanda");
            await app.SelectOrchidAsync(5);
            var source = Entry(app);
            var failed = await app.OpenUnavailableEventPreviewAsync(source, count: 12, preview: 5);
            Assert.True(failed.Position.Y > 0);

            await app.ReloadHistoryAndEscapeAsync();
            await app.ReturnToHistoryAsync(source, count: 12, preview: 5);
            app.AssertHistoryPosition(failed.Position);
        }, new(720, 600));
}
