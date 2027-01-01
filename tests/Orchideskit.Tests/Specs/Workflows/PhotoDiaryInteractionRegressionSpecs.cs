using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Workflows.EventPhotoCorrectionScenario;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class PhotoDiaryInteractionRegressionSpecs
{
    [Fact]
    public Task OpeningAnOlderPreviewKeepsItsShortEntryAndViewerInSightBelowAMuchLongerEvent() =>
        CollectionAppDriver.RunWithSetupAsync(db =>
        {
            SeedAlbum(db);
            var store = new OrchidStore(db);
            var note = string.Join("\n", Enumerable.Repeat("Another root tip", 60));
            var newer = Assert.IsType<long>(store.SaveEvent(5, new(null, "Repotting", "2024", note)));
            var roots = Download(db, "roots.jpg", Camera(6));
            store.Import(5, newer, [(roots, null, "Roots")]);
        }, async app =>
        {
            await app.SelectOrchidAsync(5);
            var older = Entry(app);
            await app.EnterHistoryDiaryAsync(older, 1, preview: 0, keyboard: false);
            await app.AssertEventDiaryAsync(older);
            app.AssertOlderEventInViewOnEntry();
        }, new(720, 600));

    [Fact]
    public Task RightFromReloadHistoryKeepsFocusInTheViewerForTheNextArrowAndEscape() =>
        MainPhotoSkia.RunAsync(NavigateFromReloadAsync);

    private static Task NavigateFromReloadAsync() =>
        CollectionAppDriver.RunWithSetupAsync(SeedHistory, async app =>
        {
            await app.OpenPhotoProfileByKeyboardAsync(5);
            var source = Entry(app);
            var failed = await app.OpenUnavailableEventPreviewAsync(source, count: 3, preview: 0);
            app.TabToDiaryReload();

            app.PressRightFromCurrentFocus();
            await app.AssertEventDiaryAsync(source, numbered: true);
            app.AssertDiaryEventPixels(32, 48, "BRYG");
            app.AssertEventPreviewRecovered(failed.Message);
            app.AssertUsefulDiaryFocus();

            app.PressRightFromCurrentFocus();
            await app.AssertEventDiaryAsync(source, numbered: true);
            app.AssertDiaryEventPixels(96, 64, "RGBY");
            app.AssertUsefulDiaryFocus();
            await app.ReturnToHistoryAsync(source, count: 3, preview: 0);
        }, entryPoint: typeof(SkiaPhotoReview));

    [Theory]
    [InlineData(1280, 800)]
    [InlineData(720, 600)]
    public Task BothAlbumTabsStayInPlaceFromProfileToEventsAndBack(int width, int height) =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            await app.SelectOrchidAsync(5);
            var source = Entry(app);
            await app.EnterProfileAlbumAsync(keyboard: false);
            await app.AssertDiaryPhotoAsync(2, 1, 2, "April 2023", "", main: false);
            var before = app.DiaryTabPositions();

            app.SwitchDiaryAlbum(toEvents: true, keyboard: false);
            await app.AssertEventDiaryAsync(source);
            var events = app.DiaryTabPositions();

            app.SwitchDiaryAlbum(toEvents: false, keyboard: false);
            await app.AssertDiaryPhotoAsync(2, 1, 2, "April 2023", "", main: false);
            var returned = app.DiaryTabPositions();
            Assert.Equal(before, events);
            Assert.Equal(before, returned);
        }, new(width, height));
}
