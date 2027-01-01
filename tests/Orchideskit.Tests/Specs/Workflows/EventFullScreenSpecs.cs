using Avalonia;
using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableBackupData;
using static Orchideskit.Tests.Specs.Workflows.EventPhotoCorrectionScenario;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class EventFullScreenSpecs
{
    private static void SeedSix(string db)
    {
        SeedAlbum(db);
        // #42 precedes #40 in History. Even the notes match. The fifth and sixth
        // pictures differ from one another and from the other Bloom's only photo.
        Sql(db, """
            INSERT INTO events (id, orchid_id, kind, event_date, note, fertilizer)
            VALUES (42, 5, 'Bloom', '2022-05', 'First flower', '');
            """);
        var store = new OrchidStore(db);
        var flower = Download(db, "flower.jpg", Camera());
        var lip = Download(db, "lip.jpg", Camera(3));
        var spike = Download(db, "spike.jpg", Camera(6));
        store.Import(5, 42, [(flower, null, "Bud"), (flower, null, "Opening"), (flower, null, "Sepals"),
            (flower, null, "Petals"), (lip, null, "Lip"), (spike, null, "Whole spike")]);
        for (var index = 1; index <= 10; index++)
            Assert.NotNull(store.SaveEvent(5, new(null, "General note", "2023", $"Newer note {index}")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task TheSixthHistoryPreviewStaysInItsBloomAndReturnsToTheSameScrolledOpener(bool keyboard) =>
        MainPhotoSkia.RunAsync(BrowseSixAsync, keyboard);

    private static Task BrowseSixAsync(bool keyboard) =>
        Run(SeedSix, async app =>
        {
            app.SetDiaryDisplay(dark: !keyboard, larger: true);
            app.Search("Vanda");
            await app.OpenPhotoProfileByKeyboardAsync(5);
            var bloom = Entry(app, 42);
            var position = await app.EnterHistoryDiaryAsync(bloom, 6, preview: 5, keyboard);
            await app.AssertEventDiaryAsync(bloom, numbered: true);
            app.AssertEventPictureLabel(6, 6, "Whole spike");
            app.AssertDiaryEventPixels(64, 96, "BRYG");

            app.EnterFullScreen(keyboard, maximized: keyboard);
            await app.AssertFullScreenEventAsync(bloom, 10, 6, 6, "Whole spike");
            app.AssertFullScreenEventPixels(64, 96, "BRYG");
            app.AssertViewerColors(dark: true);
            if (keyboard)
            {
                app.PressRightFromCurrentFocus();
                await app.AssertFullScreenEventAsync(bloom, 10, 6, 6, "Whole spike");
                app.TabAroundEventScreen();
            }
            app.StepInViewer(next: false, keyboard);
            await app.AssertFullScreenEventAsync(bloom, 9, 5, 6, "Lip");
            app.AssertFullScreenEventPixels(96, 64, "YBGR");
            app.StepInViewer(next: true, keyboard);
            await app.AssertFullScreenEventAsync(bloom, 10, 6, 6, "Whole spike");
            app.AssertFullScreenEventPixels(64, 96, "BRYG");

            app.ExitFullScreen(escape: false, keyboard, maximized: keyboard);
            await app.AssertEventDiaryAsync(bloom, numbered: true);
            app.AssertEventPictureLabel(6, 6, "Whole spike");
            app.AssertDiaryEventPixels(64, 96, "BRYG");
            app.AssertViewerColors(dark: !keyboard);
            await app.ReturnToHistoryAsync(bloom, 6, preview: 5, keyboard);
            app.AssertHistoryPosition(position);
        }, keyboard ? new(1280, 800) : new(720, 600), typeof(SkiaPhotoReview));

    [Fact]
    public Task TheGalleryEntersOnTileSixAndChoosingADifferentPictureDoesNotChangeTheHistoryOpener() =>
        Run(SeedSix, async app =>
        {
            await app.SelectOrchidAsync(5);
            var bloom = Entry(app, 42);
            await app.EnterHistoryDiaryAsync(bloom, 6, preview: 5, keyboard: true);
            await app.OpenEventGalleryAsync(6, 5, "Whole spike", keyboard: true);
            app.EnterFullScreen(keyboard: true);
            app.AssertEventScreenGrid(bloom, 6, 5, "Whole spike");
            app.ActivateEventTile(0, keyboard: false);
            await app.AssertFullScreenEventAsync(bloom, 5, 1, 6, "Bud");
            app.AssertFittedPicture();
            app.ExitFullScreen(escape: true);
            await app.AssertEventDiaryAsync(bloom, numbered: true);
            app.AssertEventPictureLabel(1, 6, "Bud");
            await app.ReturnToHistoryAsync(bloom, 6, preview: 5);
        }, new(720, 600));

    [Fact]
    public Task DoubleClickKeepsTheZoomedOriginalAndEscapeLeavesOneLayerAtATime() =>
        MainPhotoSkia.RunAsync(InspectBloomAsync);

    private static Task InspectBloomAsync() =>
        Run(SeedHistory, async app =>
        {
            await app.OpenPhotoProfileByKeyboardAsync(5);
            var bloom = Entry(app);
            await app.EnterHistoryDiaryAsync(bloom, 3, preview: 1, keyboard: false);
            await app.AssertEventDiaryAsync(bloom, numbered: true);
            var before = LiveFiles(app.DatabasePath);
            app.AssertDiaryEventPixels(32, 48, "BRYG");
            await app.InspectOriginalAsync(keyboard: false);
            app.MagnifyPicture(keyboard: false);
            app.DoubleClickPicture();
            await app.AssertFullScreenEventAsync(bloom, 5, 2, 3, "Opened today");
            app.AssertMagnifiedOriginal(96, 64, "RGBY");
            app.ExitFullScreen(escape: true);
            app.AssertMagnifiedOriginal(96, 64, "RGBY");
            app.EscapeOriginal();
            await app.AssertEventDiaryAsync(bloom, numbered: true);
            app.AssertEventPictureLabel(2, 3, "Opened today");
            app.AssertDiaryEventPixels(32, 48, "BRYG");
            app.AssertFittedPicture();
            await app.ReturnToHistoryAsync(bloom, 3, preview: 1);
            Assert.Equal(before, LiveFiles(app.DatabasePath));
        }, new(1280, 800), typeof(SkiaPhotoReview));

    [Fact]
    public Task SteppingDuringAnOriginalReadAndExitingCannotFlashThePreviousBloomPicture() =>
        MainPhotoSkia.RunAsync(StepDuringReadAsync);

    private static Task StepDuringReadAsync() =>
        Run(SeedHistory, async app =>
        {
            await app.OpenPhotoProfileByKeyboardAsync(5);
            var bloom = Entry(app);
            await app.EnterHistoryDiaryAsync(bloom, 3, preview: 0, keyboard: true);
            await app.AssertEventDiaryAsync(bloom, numbered: true);
            var displayed = await app.HoldEventOriginalAsync(id =>
            {
                Assert.Equal(3L, id);
                app.EnterFullScreen(keyboard: true);
                app.StepInViewer(next: true, keyboard: true);
                app.ExitFullScreen(escape: true);
                return Task.CompletedTask;
            }, () => app.AssertEventDiaryAsync(bloom, numbered: true));
            Assert.NotEmpty(displayed);
            Assert.All(displayed, size => Assert.Equal(new PixelSize(32, 48), size));
            app.AssertEventPictureLabel(2, 3, "Opened today");
            app.AssertDiaryEventPixels(32, 48, "BRYG");
            app.AssertFittedPicture();
            await app.ReturnToHistoryAsync(bloom, 3, preview: 0);
        }, entryPoint: typeof(SkiaPhotoReview));

    [Fact]
    public Task ReversedEntryRestoresTheEventAndRetryNeverDisplaysThePreviousProfileDate() =>
        Run(SeedHistory, async app =>
        {
            app.SetDiaryDisplay(dark: false, larger: false);
            await app.SelectOrchidAsync(5);
            var bloom = Entry(app, 401);
            await app.EnterProfileAlbumAsync(keyboard: true);
            await app.AssertDiaryPhotoAsync(2, 1, 2, "April 2023", "", main: false);
            app.SwitchDiaryAlbum(toEvents: true, keyboard: true);
            await app.AssertEventDiaryAsync(bloom, numbered: true);
            app.ReverseFullScreenEntryOnce();
            app.AssertRestoredEventWindow();
            app.AssertEventViewerActionFocused("Full screen");
            await app.AssertEventDiaryAsync(bloom, numbered: true);
            app.EnterFullScreen(keyboard: true);
            await app.AssertFullScreenEventAsync(bloom, 7, 1, 1, "Another flower");
            Assert.DoesNotContain("April 2023", app.VisibleAlbumText);
            app.ExitFullScreen(escape: true);
            await app.ReturnToProfileAsync(keyboard: true);
        });
}
