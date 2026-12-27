using Orchideskit.Tests.Harness;
using Xunit;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class EventSessionWorkflowSpecs
{
    [Theory]
    [InlineData(720, 600, true)]
    [InlineData(1280, 800, false)]
    public Task CancelRestoresTheOriginalChecksThenFertilizingReachesExactlyTheThreeReviewedIds(
        int width, int height, bool byKeyboard) =>
        CollectionAppDriver.RunWithSetupAsync(SeedOrchids, async app =>
        {
            var plants = app.VisibleOrchids;
            var chipped = plants.Single(p => p.Notes == "Chipped pot");
            var basket = plants.Single(p => p.Notes == "White basket");
            var alba = plants.Single(p => p.Name == "Phalaenopsis Alba");
            var snow = plants.Single(p => p.Name == "Cymbidium Snow");
            var draft = new HistoryEntry(null, "Fertilizing", "2024-02", "Half strength\nAfter watering", "Orchid Grow");

            app.BeginOrchidSelection(byKeyboard);
            app.AssertCannotRecordEmptySelection();
            Choose(app, "Blue", chipped, byKeyboard);
            Choose(app, "Alba", alba, byKeyboard);
            Choose(app, "Snow", snow, byKeyboard);
            app.Search("missing");
            Assert.Equal("0 matches", app.MatchCount);
            app.AssertSelectionReview(chipped, alba, snow);

            app.OpenSelectionEvent(3, byKeyboard);
            app.AssertRecipients(chipped, alba, snow);
            app.FillSession(draft);
            app.RemoveRecipient(alba);
            app.AssertRecipients(chipped, snow);
            await app.CancelEventAsync();
            app.AssertSelectionEventFocused(3);
            app.AssertSelectionReview(chipped, alba, snow);
            Assert.Equal("missing", app.SearchText);
            var store = app.OpenStore();
            Assert.All(plants, plant => Assert.Empty(store.History(plant.Id)));

            app.OpenSelectionEvent(3, byKeyboard);
            app.AssertRecipients(chipped, alba, snow);
            app.FillSession(draft);
            await app.SaveSessionAsync(3);
            app.AssertSavedRecipients("Fertilizing", chipped, alba, snow);
            Assert.Equal("missing", app.SearchText);
            Assert.Equal("0 matches", app.MatchCount);
            Assert.Contains(CollectionAppDriver.Require(app.SelectedOrchid), new[] { chipped, alba, snow });
            Assert.Equal(draft, Assert.Single(app.TimelineEntries) with { EventId = null });
            app.ClearSearch();
            app.BeginOrchidSelection();
            app.AssertCannotRecordEmptySelection();

            await app.ReopenAsync();
            Assert.Equal(plants, app.VisibleOrchids);
            await AssertTimelinesAsync(app, draft, chipped, alba, snow);
            await app.SelectOrchidAsync(basket.Id);
            Assert.Empty(app.TimelineEntries);
            Assert.Empty(app.OpenStore().History(basket.Id));
        }, new(width, height));

    [Theory]
    [InlineData("Bloom", "2024-02-29")]
    [InlineData("Repotting", "2024")]
    [InlineData("General note", null)]
    public Task OneDraftPreservesDatePrecisionAndOnlyChangesTheCheckedTimelines(string kind, string? date) =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var plants = app.VisibleOrchids;
            var first = plants[0];
            var second = plants[2];
            var excluded = plants[1];
            var draft = new HistoryEntry(null, kind, date, "Léa’s notes");
            app.BeginOrchidSelection();
            app.ClickChoice(first);
            app.ClickChoice(second);
            app.OpenSelectionEvent(2);
            app.AssertRecipients(first, second);
            app.FillSession(draft);
            await app.SaveSessionAsync(2);
            app.AssertSavedRecipients(kind, first, second);

            await app.ReopenAsync();
            Assert.Equal(plants, app.VisibleOrchids);
            await AssertTimelinesAsync(app, draft, first, second);
            Assert.Empty(app.OpenStore().History(excluded.Id));
        }, "Vanda Blue", "Vanda Blue", "Alba");

    [Fact]
    public Task ARecipientRemovedInTheEditorStaysOutWhenTheCorrectedDraftIsSaved() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var chosen = app.VisibleOrchids[0];
            var removed = app.VisibleOrchids[1];
            app.BeginOrchidSelection();
            app.ClickChoice(chosen);
            app.ClickChoice(removed);
            app.OpenSelectionEvent(2);
            app.RemoveRecipient(removed);
            var invalid = new HistoryEntry(null, "Fertilizing", "2023-02-29", "Half dose", "Mix");
            app.FillSession(invalid);

            Assert.Contains("date", await app.AttemptRejectedSessionAsync(1), StringComparison.OrdinalIgnoreCase);
            app.AssertRecipients(chosen);
            app.AssertSessionDraft(invalid);
            Assert.Empty(app.OpenStore().History(chosen.Id));
            Assert.Empty(app.OpenStore().History(removed.Id));

            var corrected = invalid with { Date = "2024-02-29" };
            app.FillSession(corrected);
            await app.SaveSessionAsync(1);
            app.AssertSavedRecipients("Fertilizing", chosen);
            await app.ReopenAsync();
            await AssertTimelinesAsync(app, corrected, chosen);
            Assert.Empty(app.OpenStore().History(removed.Id));
        }, "Vanda Blue", "Vanda Blue");

    [Fact]
    public Task EachMotherGetsHerOwnDivisionBeforeChildrenAreAddedFromHerTimeline() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var mothers = app.VisibleOrchids;
            var division = new HistoryEntry(null, "Division", "2024-02", "Split");
            app.BeginOrchidSelection();
            foreach (var mother in mothers)
                app.ClickChoice(mother);
            app.OpenSelectionEvent(2);
            app.AssertRecipients(mothers[0], mothers[1]);
            app.FillSession(division);
            app.AssertNoChildEntry();
            await app.SaveSessionAsync(2);
            app.AssertSavedRecipients("Division", mothers[0], mothers[1]);
            Assert.Equal(mothers, app.OpenStore().ListAll());

            await app.ReopenAsync();
            var origins = new Dictionary<string, DivisionOrigin>();
            foreach (var mother in mothers)
            {
                await app.SelectOrchidAsync(mother.Id);
                var saved = Assert.Single(app.TimelineEntries);
                Assert.Equal(division, saved with { EventId = null });
                var childName = $"Child of #{mother.Id}";
                origins.Add(childName, new(CollectionAppDriver.RequireValue(saved.EventId), mother.Id, division.Date));
                app.BeginAddingChildren(saved);
                app.SetChildName(0, childName);
                await app.SaveEventDraftAsync();
            }

            await app.ReopenAsync();
            Assert.Distinct(origins.Values.Select(origin => origin.EventId));
            var store = app.OpenStore();
            var family = store.ListAll();
            Assert.Equal(4, family.Count);
            foreach (var (name, origin) in origins)
            {
                var child = Assert.Single(family, plant => plant.Name == name);
                Assert.Equal(origin, child.Origin);
                Assert.Empty(store.History(child.Id));
                Assert.Equal(division with { EventId = origin.EventId }, Assert.Single(store.History(origin.MotherId)));
            }
        }, "Vanda Blue", "Vanda Blue");

    private static void SeedOrchids(string path)
    {
        var store = new OrchidStore(path);
        store.Add("Cymbidium Snow");
        Assert.True(store.SaveNotes(store.Add("Vanda Blue").Id, "White basket"));
        Assert.True(store.SaveNotes(store.Add("Vanda Blue").Id, "Chipped pot"));
        store.Add("Phalaenopsis Alba");
    }

    private static void Choose(CollectionAppDriver app, string search, Orchid plant, bool byKeyboard)
    {
        app.Search(search);
        if (byKeyboard)
        {
            app.TabFromSearchToFilteredResults();
            Assert.True(app.ChoiceFocused(plant));
            app.ToggleFocusedChoice();
        }
        else
            app.ClickChoice(plant);
        Assert.True(app.ChoiceChecked(plant));
    }

    private static async Task AssertTimelinesAsync(CollectionAppDriver app, HistoryEntry draft, params Orchid[] plants)
    {
        var store = app.OpenStore();
        var ids = new HashSet<long>();
        foreach (var plant in plants)
        {
            await app.SelectOrchidAsync(plant.Id);
            var entry = Assert.Single(app.TimelineEntries);
            Assert.Equal(entry, Assert.Single(store.History(plant.Id)));
            Assert.Equal(draft, entry with { EventId = null });
            Assert.True(ids.Add(CollectionAppDriver.RequireValue(entry.EventId)), "Each orchid needs its own event ID.");
        }
    }
}
