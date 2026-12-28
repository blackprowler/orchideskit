using Orchideskit.Tests.Harness;
using Xunit;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class HeaderSearchSpecs
{
    [Fact]
    public Task EachPlantListShowsItsOwnTotalBesideSearchAndActivityHasNeither() =>
        CollectionAppDriver.RunWithSetupAsync(SeedBothLists, async app =>
        {
            app.AssertSearchSummary("4 total");
            app.SwitchToArchive();
            app.AssertSearchSummary("1 total");
            await app.OpenEmptyActivityAsync();
            app.AssertActivityWithoutPlantControls();
            app.SwitchToMyOrchids();
            app.AssertSearchSummary("4 total");
        }, new(1280, 800));

    [Theory]
    [InlineData(false, "2 of 4", "1 of 4", "0 of 4", "4 total")]
    [InlineData(true, "1 of 1", "1 of 1", "0 of 1", "1 total")]
    public Task SearchCountsOnlyMatchesInThisListAndClearRestoresItsTotal(
        bool archived, string blue, string moon, string missing, string total) =>
        CollectionAppDriver.RunWithSetupAsync(SeedBothLists, app =>
        {
            if (archived)
                app.SwitchToArchive();
            app.Search("Blue");
            app.AssertSearchSummary(blue);
            app.Search("Moon");
            app.AssertSearchSummary(moon);
            app.Search("absent");
            app.AssertSearchSummary(missing);
            Assert.Empty(app.VisibleOrchids);
            Assert.Equal("No orchids match this search.", app.SearchMessage);
            app.ClearSearch();
            app.AssertSearchSummary(total);
            Assert.Null(app.SearchMessage);
            return Task.CompletedTask;
        }, new(720, 600));

    [Fact]
    public Task EmptyArchiveShowsZeroAndKeepsItsEmptyState() =>
        CollectionAppDriver.RunAsync(app =>
        {
            app.SwitchToArchive();
            app.AssertSearchSummary("0 total");
            Assert.Equal("No archived orchids.", app.SearchMessage);
            return Task.CompletedTask;
        }, "Vanda");

    [Fact]
    public Task AKeptProfileCountsTowardTheTotalButNotTheMatchesAfterRename() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            app.Search("and");
            var renamed = app.VisibleOrchids[0];
            var remaining = app.VisibleOrchids[1];
            await app.SelectOrchidAsync(renamed.Id);
            app.EnterSelectedProfile();
            await app.RenameSelectedAsync("Blue");
            Assert.Equal(renamed.Id, app.SelectedOrchid?.Id);
            Assert.Equal([renamed with { Name = "Blue" }, remaining], app.VisibleOrchids);
            Assert.Equal(remaining, Assert.Single(app.VisibleOrchids, plant => plant.MatchesName("and")));
            app.AssertSearchSummary("1 of 3");
            app.ClearSearch();
            app.AssertSearchSummary("3 total");
        }, "Vanda", "Cattleya", "Vanda");

    private static void SeedBothLists(string path)
    {
        var store = new OrchidStore(path);
        store.Add("Vanda Blue");
        store.Add("Blue Moon");
        store.Add("Cattleya");
        store.Add("Miltonia");
        store.Archive(store.Add("Blue Moon").Id, "Sold", null, "");
    }
}
