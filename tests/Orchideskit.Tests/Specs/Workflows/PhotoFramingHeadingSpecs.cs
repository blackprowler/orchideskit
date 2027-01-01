using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Workflows.EventPhotoCorrectionScenario;
using static Orchideskit.Tests.Specs.Workflows.PhotoFramingScenario;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class PhotoFramingHeadingSpecs
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task ShowingThePhotoNumberKeepsBothTabsInPlaceWhenThePlantNameIsNearWrapping(bool profile) =>
        MainPhotoSkia.RunAsync(SwitchPagesAsync, profile);

    private static Task SwitchPagesAsync(bool profile) =>
        Run(db =>
        {
            SeedHistory(db);
            // With real text metrics this name fits beside the album label at the minimum
            // window size, but can wrap if the photo number takes space from the name.
            const string name = "Rhyncholaeliocattleya Hawaiian Sunset ‘Peach Blossom’";
            Assert.True(new OrchidStore(db).Rename(5, name));
        }, async app =>
        {
            if (profile)
                await EditMainAsync(app);
            else
                await EditBloomAsync(app);

            var initial = app.PhotoTabCenters(cropSelected: false);
            await app.ShowCropAsync();
            var cropping = app.PhotoTabCenters(cropSelected: true);
            app.ShowPhotoDetails();
            var returned = app.PhotoTabCenters(cropSelected: false);
            Assert.Equal(initial, cropping);
            Assert.Equal(initial, returned);

            if (profile)
                await app.CancelProfileEditAsync(1, keyboard: true);
            else
                await app.CancelEventViewerDialogAsync("Edit photo", keyboard: true);
        }, new(720, 600), typeof(SkiaPhotoReview));
}
