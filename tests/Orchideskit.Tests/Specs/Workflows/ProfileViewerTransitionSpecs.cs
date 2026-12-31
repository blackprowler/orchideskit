using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class ProfileViewerTransitionSpecs
{
    [Fact]
    public Task FullScreenStaysDarkWhileBrowsingAndEscapeRestoresTheLightDiary() =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            await OpenDiaryAsync(app);
            app.EnterFullScreen(keyboard: true);
            app.AssertViewerColors(dark: true);
            app.StepInFullScreen(keyboard: true);
            app.AssertFullScreenPhoto(1, "2021", "Blue pot", "2 of 2", main: true);
            app.AssertViewerColors(dark: true);
            app.ExitFullScreen(escape: true);
            await AssertReturnedToSecondPhotoAsync(app);
        });

    [Fact]
    public Task AReversalDuringFullScreenEntryRestoresNavigationAndAllowsAnotherAttempt() =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            await OpenDiaryAsync(app);
            app.StepInViewer(next: true, keyboard: true);
            await app.AssertDiaryPhotoAsync(1, 2, 2, "2021", "Blue pot", main: true);
            app.ReverseFullScreenEntryOnce();
            await AssertReturnedToSecondPhotoAsync(app);

            app.EnterFullScreen(keyboard: true);
            app.AssertFullScreenPhoto(1, "2021", "Blue pot", "2 of 2", main: true);
            app.AssertViewerColors(dark: true);
            app.ExitFullScreen(escape: true);
            await AssertReturnedToSecondPhotoAsync(app);
            await app.EscapeDiaryAsync();
        });

    private static async Task OpenDiaryAsync(CollectionAppDriver app)
    {
        // Leave the application on the headless platform's default light theme.
        app.Search("Vanda");
        await app.SelectOrchidAsync(5);
        await app.WaitForMainPreviewAsync();
        await app.EnterProfileAlbumAsync(keyboard: true);
        await app.AssertDiaryPhotoAsync(2, 1, 2, "April 2023", "", main: false);
        app.AssertViewerColors(dark: false);
    }

    private static async Task AssertReturnedToSecondPhotoAsync(CollectionAppDriver app)
    {
        app.AssertWindowedDiaryNavigation();
        app.AssertViewerColors(dark: false);
        await app.AssertDiaryPhotoAsync(1, 2, 2, "2021", "Blue pot", main: true);
    }
}
