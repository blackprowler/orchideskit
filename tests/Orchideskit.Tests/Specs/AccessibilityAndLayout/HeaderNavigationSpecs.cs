using Avalonia;
using Avalonia.Styling;
using Orchideskit.Tests.Harness;
using Xunit;

namespace Orchideskit.Tests.Specs.AccessibilityAndLayout;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class HeaderNavigationSpecs
{
    [Fact]
    public Task AllThreeLabelsUseSemiboldBodyTypeRegardlessOfSelection() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            app.AssertNavigationType(15);
            await app.OpenEmptyActivityAsync();
            app.AssertNavigationType(15);
            app.SwitchToArchive();
            app.AssertNavigationType(15);
        }, "Vanda");

    [Theory]
    [InlineData(1280, 800, false)]
    [InlineData(720, 600, true)]
    public Task OnlyTheAccentUnderlineMovesWhenChangingSections(int width, int height, bool dark) =>
        CollectionAppDriver.RunWithSetupAsync(path => new OrchidStore(path).Add("Vanda"), async app =>
        {
            app.Window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            app.Window.UpdateLayout();
            var start = app.NavigationPositions("My orchids");
            await app.OpenEmptyActivityAsync();
            app.AssertActivityWithoutPlantControls();
            Assert.Equal(start, app.NavigationPositions("Activity"));
            app.SwitchToArchive();
            Assert.Equal(start, app.NavigationPositions("Archive"));
            app.SwitchToMyOrchids();
            Assert.Equal(start, app.NavigationPositions("My orchids"));
        }, new(width, height));

    [Fact]
    public Task LargerTextLeavesRoomForBothActionsAndTheSearchSummaryAtMinimumSize() =>
        CollectionAppDriver.RunWithSetupAsync(path => new OrchidStore(path).Add("Vanda"), app =>
        {
            var resources = CollectionAppDriver.Require(Application.Current).Resources;
            resources["ControlContentThemeFontSize"] = 15 * 1.25;
            resources["CaptionSize"] = 14 * 1.25;
            resources["SectionSize"] = 18 * 1.25;
            app.Window.UpdateLayout();
            app.AssertNavigationType(15 * 1.25);
            var start = app.NavigationPositions("My orchids");
            app.Search("Vanda");
            app.AssertSearchSummary("1 of 1");
            app.SwitchToArchive();
            Assert.Equal(start, app.NavigationPositions("Archive"));
            app.AssertSearchSummary("0 total");
            return Task.CompletedTask;
        }, new(720, 600));

    [Fact]
    public Task ThreeDigitTotalsLeaveNoBadgeOrBlankSpaceInTheNavigation() =>
        CollectionAppDriver.RunWithSetupAsync(path =>
        {
            var store = new OrchidStore(path);
            for (var i = 0; i < 128; i++)
                store.Add(i < 3 ? "Vanda Blue" : "Cattleya");
        }, app =>
        {
            app.AssertNoNavigationCounts();
            var start = app.NavigationPositions("My orchids");
            app.AssertSearchSummary("128 total");
            app.Search("Blue");
            app.AssertSearchSummary("3 of 128");
            app.SwitchToArchive();
            app.AssertNoNavigationCounts();
            Assert.Equal(start, app.NavigationPositions("Archive"));
            app.AssertSearchSummary("0 total");
            return Task.CompletedTask;
        }, new(720, 600));
}
