using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Workflows.EventPhotoCorrectionScenario;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class EventFullScreenActionSpecs
{
    private static async Task<HistoryEntry> OpenMiddleAsync(CollectionAppDriver app, bool keyboard = true)
    {
        app.Search("Vanda");
        await app.OpenPhotoProfileByKeyboardAsync(5);
        var bloom = Entry(app);
        await app.EnterHistoryDiaryAsync(bloom, 3, preview: 1, keyboard);
        await app.AssertEventDiaryAsync(bloom, numbered: true);
        app.EnterFullScreen(keyboard);
        await app.AssertFullScreenEventAsync(bloom, 5, 2, 3, "Opened today");
        return bloom;
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public Task EditingThePictureReachedInFullScreenAndCancellingRemovalKeepsTheOpeningPreview(
        bool keyboard, bool archive) =>
        Run(archive ? SeedArchive : SeedHistory, async app =>
        {
            if (archive)
                app.SwitchToArchive();
            var db = app.DatabasePath;
            var saved = Rows(db);
            var events = ReadEvents(db);
            await app.SelectOrchidAsync(5);
            var bloom = Entry(app);
            await app.EnterHistoryDiaryAsync(bloom, 3, preview: 0, keyboard);
            await app.AssertEventDiaryAsync(bloom, numbered: true);
            app.EnterFullScreen(keyboard);
            app.StepInViewer(next: true, keyboard);
            await app.AssertFullScreenEventAsync(bloom, 5, 2, 3, "Opened today");

            await app.EditEventViewerPhotoAsync(bloom, 5, "Opened today", keyboard);
            app.ChangeEventCaption(0, "Discard");
            await app.CancelScreenEventDialogAsync("Edit photo", keyboard);
            await app.AssertFullScreenEventAsync(bloom, 5, 2, 3, "Opened today");
            Assert.Equal(saved, Rows(db));
            await app.EditEventViewerPhotoAsync(bloom, 5, "Opened today", keyboard);
            app.ChangeEventCaption(0, "Lip detail");
            await app.SaveScreenEventDialogAsync("Save changes", keyboard);
            app.AssertEventViewerActionFocused("Edit photo");
            await app.AssertFullScreenEventAsync(bloom, 5, 2, 3, "Lip detail");
            app.AssertEventScreenNotice("saved", 5);
            await app.ReviewDiaryEventRemovalAsync(5, keyboard);
            await app.CancelScreenEventDialogAsync("Remove photo", keyboard);
            await app.AssertFullScreenEventAsync(bloom, 5, 2, 3, "Lip detail");

            app.ExitFullScreen(escape: keyboard, keyboard);
            await app.AssertEventDiaryAsync(bloom, numbered: true);
            app.AssertEventPictureLabel(2, 3, "Lip detail");
            await app.ReturnToHistoryAsync(bloom, 3, preview: 0, keyboard);
            saved[4] = saved[4] with { Caption = "Lip detail" };
            Assert.Equal(saved, Rows(db));
            Assert.Equal(events, ReadEvents(db));
        }, new(720, 600));

    [Fact]
    public Task OnlyTheProfilePictureCanBecomeMainAndClosingStillReturnsToTheUndatedBloom() =>
        Run(db =>
        {
            SeedHistory(db);
            Sql(db, "UPDATE events SET event_date = NULL WHERE id IN (40, 401, 4012);");
        }, async app =>
        {
            await app.SelectOrchidAsync(5);
            var bloom = Entry(app);
            Assert.Equal("Date unknown", bloom.DateText);
            var saved = Rows(app.DatabasePath);
            await app.EnterHistoryDiaryAsync(bloom, 3, preview: 0, keyboard: true);
            await app.AssertEventDiaryAsync(bloom, numbered: true);
            app.EnterFullScreen(keyboard: true);
            await app.AssertFullScreenEventAsync(bloom, 3, 1, 3, "Bloom caption");
            app.InspectEventCorners(keyboard: true);
            app.ExitFullScreen(escape: true);
            app.SwitchDiaryAlbum(toEvents: false, keyboard: true);
            await app.AssertDiaryPhotoAsync(2, 1, 2, "April 2023", "", main: false);
            app.EnterFullScreen(keyboard: true);
            app.AssertFullScreenPhoto(2, "April 2023", "", "1 of 2", main: false);
            await app.EditFullScreenCaptionAsync(2, "New roots");
            await app.SetFullScreenMainAsync(2);
            await app.CancelFullScreenRemovalAsync(2);
            app.AssertFullScreenPhoto(2, "April 2023", "New roots", "1 of 2", main: true);
            app.ExitFullScreen(escape: true);
            await app.AssertDiaryPhotoAsync(2, 1, 2, "April 2023", "New roots", main: true);
            await app.ReturnToHistoryAsync(bloom, 3, preview: 0);
            saved[0] = saved[0] with { Main = null };
            saved[1] = saved[1] with { Main = 5, Caption = "New roots" };
            Assert.Equal(saved, Rows(app.DatabasePath));
        }, new(1280, 800));

    [Fact]
    public Task ReplacingTheOpeningPictureKeepsItsPositionButReturnsToThatBloomsCount() =>
        MainPhotoSkia.RunAsync(ReplaceMiddleAsync);

    private static Task ReplaceMiddleAsync() =>
        Run(SeedHistory, async app =>
        {
            var db = app.DatabasePath;
            var saved = Rows(db);
            var events = ReadEvents(db);
            var bloom = await OpenMiddleAsync(app, keyboard: false);
            app.AssertFullScreenEventPixels(32, 48, "BRYG");
            var portrait = Picture(width: 480, height: 960);
            var path = Download(db, "portrait.png", portrait);
            await app.ReviewEventViewerReplacementAsync(5, path, keyboard: false);
            app.AssertCorrectionPixels("RGBY", confirmation: true);
            await app.CancelScreenEventDialogAsync("Replace photo", keyboard: false);
            await app.AssertFullScreenEventAsync(bloom, 5, 2, 3, "Opened today");
            app.AssertFullScreenEventPixels(32, 48, "BRYG");
            Assert.Equal(saved, Rows(db));

            await app.ReviewEventViewerReplacementAsync(5, path, keyboard: true);
            await app.SaveScreenEventDialogAsync("Replace", keyboard: true);
            app.AssertEventViewerActionFocused("Replace photo");
            await app.AssertFullScreenEventAsync(bloom, 5, 2, 3, "Opened today");
            app.AssertFullScreenEventPixels(480, 960, "RGBY");
            app.AssertEventScreenNotice("replaced", 5);
            app.ExitFullScreen(escape: true);
            await app.AssertEventDiaryAsync(bloom, numbered: true);
            app.AssertDiaryEventPixels(480, 960, "RGBY");
            await app.ReturnToHistoryAsync(bloom, 3, preview: null);
            app.AssertEventPixels(bloom, 1, "RGBY");
            var current = Rows(db);
            Assert.NotEqual(saved[4].Key, current[4].Key);
            saved[4] = saved[4] with { Key = current[4].Key, Digest = current[4].Digest };
            Assert.Equal(saved, current);
            Assert.Equal(events, ReadEvents(db));
            Assert.Equal(portrait, File.ReadAllBytes(app.OpenStore().Original(5)));
        }, entryPoint: typeof(SkiaPhotoReview));

    [Fact]
    public Task RemovingTheOpeningPictureSelectsItsSuccessorWithFocusAwayFromRemove() =>
        Run(SeedHistory, async app =>
        {
            var saved = Rows(app.DatabasePath);
            var bloom = await OpenMiddleAsync(app);
            await app.ReviewDiaryEventRemovalAsync(5, keyboard: true);
            await app.SaveScreenEventDialogAsync("Remove", keyboard: true);
            await app.AssertFullScreenEventAsync(bloom, 6, 2, 2, "Accepted copy");
            app.AssertUsefulDiaryFocus();
            app.AssertEventScreenNotice("removed", 5);
            app.ExitFullScreen(escape: true);
            await app.AssertEventDiaryAsync(bloom, numbered: true);
            app.AssertEventPictureLabel(2, 2, "Accepted copy");
            await app.ReturnToHistoryAsync(bloom, 2, preview: null);
            Assert.Equal("Vanda", app.SearchText);
            Assert.Equal(5L, app.SelectedOrchid?.Id);
            Assert.Equal(saved.Where(row => row.Id != 5), Rows(app.DatabasePath));
        });

    [Fact]
    public Task RemovingTheOnlyPictureReturnsToAddPhotosOnThatBloomEvenWhenAnotherBloomHasPictures() =>
        Run(SeedHistory, async app =>
        {
            app.Search("Vanda");
            await app.SelectOrchidAsync(5);
            var bloom = Entry(app, 401);
            var other = Entry(app);
            var saved = Rows(app.DatabasePath);
            var events = ReadEvents(app.DatabasePath);
            await app.EnterHistoryDiaryAsync(bloom, 1, preview: 0, keyboard: true);
            await app.AssertEventDiaryAsync(bloom, numbered: true);
            app.EnterFullScreen(keyboard: true);
            await app.AssertFullScreenEventAsync(bloom, 7, 1, 1, "Another flower");
            await app.ReviewDiaryEventRemovalAsync(7, keyboard: true);
            await app.SaveScreenEventDialogAsync("Remove", keyboard: true);
            app.AssertRestoredEventWindow();
            await app.AssertEventCorrectionAsync(bloom, 0, "removed");
            Assert.Equal("Vanda", app.SearchText);
            Assert.Equal(5L, app.SelectedOrchid?.Id);
            Assert.Equal(saved.Where(row => row.Id != 7), Rows(app.DatabasePath));
            Assert.Equal(events, ReadEvents(app.DatabasePath));
            await app.AssertEventPicturesAsync(other, 3);
        }, new(720, 600));

    [Fact]
    public Task ReloadAfterACommittedRemovalShowsTheRemainingPictureWithoutRepeatingTheSave() =>
        Run(SeedHistory, async app =>
        {
            var saved = Rows(app.DatabasePath);
            var bloom = await OpenMiddleAsync(app);
            await app.ReviewDiaryEventRemovalAsync(5, keyboard: true);
            await app.RemoveBeforeFailedScreenRefreshAsync();
            var committed = Rows(app.DatabasePath);
            Assert.Equal(saved.Where(row => row.Id != 5), committed);
            app.AssertEventViewerActionFocused("Reload History");
            app.AssertEventScreenNotice("removed", 5);
            await app.ReloadDiaryPicturesAsync();
            await app.AssertFullScreenEventAsync(bloom, 6, 2, 2, "Accepted copy");
            app.AssertUsefulDiaryFocus();
            app.ExitFullScreen(escape: true);
            await app.AssertEventDiaryAsync(bloom, numbered: true);
            await app.ReturnToHistoryAsync(bloom, 2, preview: null);
            Assert.Equal(committed, Rows(app.DatabasePath));
        });
}
