using Avalonia;
using Orchideskit.Tests.Harness;
using Xunit;

namespace Orchideskit.Tests.Specs.AccessibilityAndLayout;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class EventSessionFocusSpecs
{
    [Fact]
    public Task SavingBeforeOpeningAnyProfileFocusesTheVisibleConfirmationAndEnterShowsRecipients() =>
        CollectionAppDriver.RunWithSetupAsync(path =>
        {
            var store = new OrchidStore(path);
            store.Add("Cymbidium Snow");
            store.Add("Phalaenopsis Alba");
            var blue = store.Add("Vanda Blue");
            Assert.True(store.SaveNotes(blue.Id, string.Join('\n', Enumerable.Repeat("Blue pot", 25))));
        }, async app =>
        {
            Assert.Null(app.SelectedOrchid);
            var plants = app.VisibleOrchids.ToArray();
            app.BeginOrchidSelection(byKeyboard: true);
            foreach (var plant in plants)
            {
                app.Search(plant.Name);
                app.TabFromSearchToFilteredResults();
                app.ToggleFocusedChoice();
            }
            app.Search("missing");
            Assert.Equal("0 matches", app.MatchCount);
            app.OpenSelectionEvent(3, byKeyboard: true);
            app.FillSession(new(null, "Fertilizing", null, ""));
            await app.SaveSessionAsync(3);

            app.AssertFocusedReceiptOpensWithEnter("Fertilizing", plants);
        }, new(720, 600));

    [Fact]
    public Task TabbingToRemoveKeepsTheWrappedRecipientNameAndIdTogetherInView() =>
        CollectionAppDriver.RunWithSetupAsync(path =>
        {
            var store = new OrchidStore(path);
            const string longName = "Vanda Sunset ‘Silver Summer Sky’";
            for (var i = 20; i >= 1; i--)
                store.Add(i == 9 ? longName : $"Vanda {i}");
        }, async app =>
        {
            var resources = CollectionAppDriver.Require(Application.Current).Resources;
            string[] sizes = ["CaptionSize", "ControlContentThemeFontSize", "SectionSize",
                "PlantTitleSize", "ProfileIdSize"];
            foreach (var key in sizes)
                resources[key] = 1.25 * Assert.IsType<double>(resources[key]);

            var plants = app.VisibleOrchids.ToArray();
            app.BeginOrchidSelection(byKeyboard: true);
            app.Search("Vanda");
            app.TabFromSearchToFilteredResults();
            foreach (var plant in plants)
            {
                Assert.True(app.ChoiceFocused(plant));
                app.ToggleFocusedChoice();
                app.MoveChoiceDown();
            }
            app.OpenSelectionEvent(20, byKeyboard: true);
            app.AssertRecipients(plants);
            app.TabToRemoveAndAssertRecipientVisible(plants[8]);
            await app.CancelEventAsync();
        }, new(720, 600));
}
