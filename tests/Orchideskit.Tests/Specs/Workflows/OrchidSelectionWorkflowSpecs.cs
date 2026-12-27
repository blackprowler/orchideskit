using Orchideskit.Tests.Harness;
using Xunit;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class OrchidSelectionWorkflowSpecs
{
    [Theory]
    [InlineData(720, 600)]
    [InlineData(1280, 800)]
    [InlineData(1920, 1080)]
    public Task SelectOrchidsIsVisibleWithoutScrollingAndStartsWithNothingChecked(int width, int height) =>
        CollectionAppDriver.RunWithSetupAsync(path =>
        {
            // Enough rows to scroll even on the widest desktop.
            var store = new OrchidStore(path);
            for (var i = 0; i < 36; i++)
                store.Add($"Orchid {i}");
        }, async app =>
        {
            var current = app.VisibleOrchids[0];
            await app.SelectOrchidAsync(current.Id);
            app.BeginOrchidSelection();

            app.AssertSelectionReview();
            Assert.False(app.ChoiceChecked(current));
        }, new(width, height));

    [Fact]
    public Task ArrowsOnlyMoveFocusAndSpaceChecksTheIntendedDuplicateAcrossSearches() =>
        CollectionAppDriver.RunWithSetupAsync(SeedOrchids, app =>
        {
            var (chipped, basket, alba, snow) = SamplePlants(app);

            app.BeginOrchidSelection(byKeyboard: true);
            app.Search("blue");
            Assert.Contains(chipped.Notes, app.ChoiceText(chipped));
            Assert.Contains(basket.Notes, app.ChoiceText(basket));
            app.TabFromSearchToFilteredResults();
            Assert.True(app.ChoiceFocused(chipped));
            app.MoveChoiceDown();
            Assert.True(app.ChoiceFocused(basket));
            app.AssertSelectionReview();
            Assert.False(app.ChoiceChecked(chipped));
            Assert.False(app.ChoiceChecked(basket));

            app.MoveChoiceUp();
            Assert.True(app.ChoiceFocused(chipped));
            app.ToggleFocusedChoice();
            app.MoveChoiceDown();
            Assert.True(app.ChoiceFocused(basket));
            Assert.True(app.ChoiceChecked(chipped));
            Assert.False(app.ChoiceChecked(basket));
            app.AssertSelectionReview(chipped);

            app.Search("alba");
            app.TabFromSearchToFilteredResults();
            Assert.True(app.ChoiceFocused(alba));
            app.ToggleFocusedChoice();
            app.AssertSelectionReview(chipped, alba);
            app.Search("snow");
            app.TabFromSearchToFilteredResults();
            Assert.True(app.ChoiceFocused(snow));
            app.ToggleFocusedChoice();
            app.AssertSelectionReview(chipped, alba, snow);

            app.Search("BLUE");
            Assert.Equal("2 matches", app.MatchCount);
            Assert.True(app.ChoiceChecked(chipped));
            Assert.False(app.ChoiceChecked(basket));
            app.ClickChoice(chipped);
            app.AssertSelectionReview(alba, snow);
            app.ClickChoice(chipped);
            app.AssertSelectionReview(chipped, alba, snow);
            return Task.CompletedTask;
        });

    [Fact]
    public Task UndoRemovalWithNoMatchesRestoresAllThreeAndEscapeInEmptySearchKeepsThemChecked() =>
        CollectionAppDriver.RunWithSetupAsync(SeedOrchids, app =>
        {
            var (chipped, basket, alba, snow) = SamplePlants(app);
            app.BeginOrchidSelection();
            app.Search("Blue");
            app.ClickChoice(chipped);
            app.Search("Alba");
            app.ClickChoice(alba);
            app.Search("Snow");
            app.ClickChoice(snow);

            app.Search("missing");
            Assert.Equal("No orchids match this search.", app.SearchMessage);
            Assert.Equal("0 matches", app.MatchCount);
            Assert.False(app.HasVisibleChoices);
            app.AssertSelectionReview(chipped, alba, snow);
            app.RemoveFromReview(chipped);
            app.AssertSelectionReview(alba, snow);
            app.UndoRemoval();
            Assert.Equal("0 matches", app.MatchCount);
            app.AssertSelectionReview(chipped, alba, snow);

            app.ClearSearch();
            app.AssertSelectionReview(chipped, alba, snow);
            app.EscapeInEmptySearch();
            app.AssertSelectionReview(chipped, alba, snow);
            Assert.True(app.ChoiceChecked(chipped));
            Assert.True(app.ChoiceChecked(alba));
            Assert.True(app.ChoiceChecked(snow));
            Assert.False(app.ChoiceChecked(basket));
            Assert.Equal("4", app.CollectionTotal);
            return Task.CompletedTask;
        });

    [Fact]
    public Task CancellingSelectionAndRestartingLeaveNoChecksOrStoredChanges() =>
        CollectionAppDriver.RunWithSetupAsync(SeedOrchids, async app =>
        {
            var plants = app.VisibleOrchids;
            var chipped = plants.Single(p => p.Notes == "Chipped pot");
            app.BeginOrchidSelection();
            app.ClickChoice(chipped);
            app.AssertSelectionReview(chipped);
            app.CancelOrchidSelection();
            Assert.False(app.HasVisibleChoices);
            app.BeginOrchidSelection();
            app.AssertSelectionReview();
            Assert.False(app.ChoiceChecked(chipped));

            app.ClickChoice(chipped);
            app.AssertSelectionReview(chipped);
            await app.ReopenAsync();
            Assert.Equal(plants, app.VisibleOrchids);
            var store = app.OpenStore();
            Assert.All(plants, plant => Assert.Empty(store.History(plant.Id)));
            app.BeginOrchidSelection();
            app.AssertSelectionReview();
            Assert.All(plants, plant => Assert.False(app.ChoiceChecked(plant)));
        });

    [Fact]
    public Task OnlySuccessfulRecoveryClearsChecksEvenWhenTheReplacementReusesAnId() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var original = Assert.Single(app.VisibleOrchids);
            var path = Path.Combine(app.DataDirectory, "other.db");
            var replacement = new OrchidStore(path).Add("Cattleya Replacement");
            Assert.Equal(original.Id, replacement.Id);

            app.BeginOrchidSelection();
            app.ClickChoice(original);
            app.AssertSelectionReview(original);
            await app.RecoverFromAsync(path, confirmReplace: false);
            Assert.Equal("Recovery cancelled.", app.StatusMessage);
            app.AssertSelectionReview(original);
            Assert.True(app.ChoiceChecked(original));

            var invalid = Path.Combine(app.DataDirectory, "invalid.db");
            File.WriteAllText(invalid, "Not a collection");
            await app.RecoverFromAsync(invalid);
            Assert.StartsWith("Couldn’t recover", app.StatusMessage);
            app.AssertSelectionReview(original);
            Assert.True(app.ChoiceChecked(original));

            await app.RecoverFromAsync(path);
            Assert.Equal("Collection recovered.", app.StatusMessage);
            Assert.Equal(replacement, Assert.Single(app.VisibleOrchids));
            Assert.Null(app.SelectedOrchid);
            Assert.False(app.HasVisibleChoices);
            app.BeginOrchidSelection();
            app.AssertSelectionReview();
            Assert.False(app.ChoiceChecked(replacement));
        }, "Vanda Original");

    private static void SeedOrchids(string path)
    {
        var store = new OrchidStore(path);
        store.Add("Cymbidium Snow");
        Assert.True(store.SaveNotes(store.Add("Vanda Blue").Id, "White basket"));
        Assert.True(store.SaveNotes(store.Add("Vanda Blue").Id, "Chipped pot"));
        store.Add("Phalaenopsis Alba");
    }

    private static (Orchid Chipped, Orchid Basket, Orchid Alba, Orchid Snow) SamplePlants(CollectionAppDriver app)
    {
        var plants = app.VisibleOrchids;
        return (plants.Single(p => p.Notes == "Chipped pot"), plants.Single(p => p.Notes == "White basket"),
            plants.Single(p => p.Name == "Phalaenopsis Alba"), plants.Single(p => p.Name == "Cymbidium Snow"));
    }
}
