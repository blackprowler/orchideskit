using Orchideskit.Tests.Harness;
using Xunit;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class ProfileWidthSpecs
{
    private const string Marker = "First double spike";

    [Fact]
    public Task DefaultProfileUsesTheWholePaneWithNotesAndHistoryInsideTheScrollbar() =>
        CollectionAppDriver.RunWithSetupAsync(SeedHistories, async app =>
        {
            await app.SelectOrchidAsync(LongHistory(app).Id);
            app.AssertStackedProfileEdges(overflowing: true);
            app.AssertProfileFillsPane();
        }, new(1280, 800));

    [Fact]
    public Task SwitchingBetweenShortAndLongHistoriesKeepsRulesAndActionsAligned() =>
        CollectionAppDriver.RunWithSetupAsync(SeedHistories, async app =>
        {
            var shortHistory = app.VisibleOrchids.Single(p => p.Name == "Cattleya");
            await app.SelectOrchidAsync(shortHistory.Id);
            var edges = app.AssertStackedProfileEdges(overflowing: false);

            await app.SelectOrchidAsync(LongHistory(app).Id);
            Assert.Equal(edges, app.AssertStackedProfileEdges(overflowing: true));

            await app.SelectOrchidAsync(shortHistory.Id);
            Assert.Equal(edges, app.AssertStackedProfileEdges(overflowing: false));
            app.AssertProfileFillsPane();
        }, new(1280, 800));

    [Theory]
    [InlineData(720, 600, false)]
    [InlineData(720, 600, true)]
    [InlineData(1280, 800, true)]
    public Task LongNameAndNotesWrapAndActionsStayReachableWithoutHorizontalScrolling(
        int width, int height, bool largerText) =>
        CollectionAppDriver.RunWithSetupAsync(path =>
        {
            var store = new OrchidStore(path);
            var plant = store.Add("Cattleya José María ‘Étoile de la Méditerranée’ from the west greenhouse");
            var notes = string.Concat(Enumerable.Repeat("Move to the east window when the new roots appear. ", 24));
            Assert.True(store.SaveNotes(plant.Id, notes + "Keep the old label."));
            store.SaveEvent(plant.Id, new(null, "Bloom", "2024", Marker));
        }, async app =>
        {
            if (largerText)
                app.EnlargeProfileText();
            var plant = Assert.Single(app.VisibleOrchids);
            await app.SelectOrchidAsync(plant.Id);
            app.AssertStackedProfileEdges(overflowing: true);
            app.EnterSelectedProfile();
            app.AssertWrappedProfileAndTabToActions(plant);
            app.AssertProfileFillsPane();
        }, new(width, height));

    [Theory]
    [InlineData("window")]
    [InlineData("divider")]
    public Task ReturningFromTheWideSplitFillsThePaneAndKeepsTheSameEventAndFocus(string resize) =>
        CollectionAppDriver.RunWithSetupAsync(SeedHistories, async app =>
        {
            var plant = LongHistory(app);
            await app.SelectOrchidAsync(plant.Id);
            app.ReadStackedEvent(Marker, resize);
            app.AssertReadingPosition(plant, Marker, resize, wide: false);

            app.SetProfileSpace(resize, wide: true);
            app.AssertReadingPosition(plant, Marker, resize, wide: true);

            app.SetProfileSpace(resize, wide: false);
            app.AssertReadingPosition(plant, Marker, resize, wide: false);
            app.AssertProfileFillsPane();
        }, new(1440, 900));

    private static Orchid LongHistory(CollectionAppDriver app) =>
        app.VisibleOrchids.Single(p => p.Name == "Vanda Blue");

    private static void SeedHistories(string path)
    {
        var store = new OrchidStore(path);
        var brief = store.Add("Cattleya");
        store.SaveEvent(brief.Id, new(null, "Bloom", "2024", "One flower"));
        var plant = store.Add("Vanda Blue");
        Assert.True(store.SaveNotes(plant.Id, "Small chip in the blue pot."));
        for (var i = 1; i <= 30; i++)
            store.SaveEvent(plant.Id, new(null, "Bloom", "2024", i == 15 ? Marker :
                $"Bloom {i}. Several buds opened on the same day. The oldest flowers are still in good condition."));
    }
}
