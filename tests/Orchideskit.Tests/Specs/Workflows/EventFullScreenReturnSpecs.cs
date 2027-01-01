using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Workflows.EventPhotoCorrectionScenario;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class EventFullScreenReturnSpecs
{
    [Theory]
    [InlineData(1280, 800, false)]
    [InlineData(720, 600, true)]
    public Task EscapeKeepsTheSixthTileInViewWhileFocusReturnsToFullScreen(int width, int height, bool moveFocus) =>
        CollectionAppDriver.RunWithSetupAsync(SeedLongHistory, async app =>
        {
            await app.SelectOrchidAsync(5);
            var bloom = Entry(app);
            await app.EnterHistoryDiaryAsync(bloom, 12, preview: 5, keyboard: true);
            await app.AssertEventDiaryAsync(bloom, numbered: true);
            app.AssertEventPictureLabel(6, 12, "Close-up 3");
            app.EnterFullScreen(keyboard: true);
            var columns = await app.OpenFullScreenEventGalleryAsync(bloom, 12, 5, "Close-up 3");
            if (moveFocus)
                app.FocusNextEventTile(tryNextRow: false);

            app.ExitFullScreen(escape: true);
            app.AssertReturnedEventTileInView(bloom, 5, "Close-up 3", columns);
            app.ShowCurrentEventPhoto(keyboard: true);
            await app.AssertEventDiaryAsync(bloom, numbered: true);
            app.AssertEventPictureLabel(6, 12, "Close-up 3");
            await app.ReturnToHistoryAsync(bloom, 12, preview: 5);
        }, new(width, height));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task TheSpokenHeadingIdentifiesTheCurrentEventEvenWhenTwoBloomsShareADateAndNote(bool fullScreen) =>
        CollectionAppDriver.RunWithSetupAsync(db =>
        {
            SeedHistory(db);
            var roots = Download(db, "roots.jpg", Camera(6));
            new OrchidStore(db).Import(5, 44, [(roots, null, "Root tips")]);
        }, async app =>
        {
            await app.SelectOrchidAsync(5);
            var bloom = Entry(app);
            await app.EnterHistoryDiaryAsync(bloom, 3, preview: 1, keyboard: true);
            await CheckHeadingAsync(bloom);
            app.SelectDiaryEvent(0, keyboard: true);
            await CheckHeadingAsync(Entry(app, 401));
            app.SelectDiaryEvent(2, keyboard: true);
            await CheckHeadingAsync(Entry(app, 44));
            await app.ReturnToHistoryAsync(bloom, 3, preview: 1);

            async Task CheckHeadingAsync(HistoryEntry entry)
            {
                await app.AssertEventDiaryAsync(entry);
                if (fullScreen)
                    app.EnterFullScreen(keyboard: true);
                app.AssertEventHeadingName(entry);
                if (fullScreen)
                    app.ExitFullScreen(escape: true);
            }
        }, new(1280, 800));
}
