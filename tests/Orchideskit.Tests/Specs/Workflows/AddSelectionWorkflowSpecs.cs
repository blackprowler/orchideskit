using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class AddSelectionWorkflowSpecs
{
    [Fact]
    public Task FirstAndRepeatedAddsShowEachSavedProfileAndKeepNameEntryReady() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            Assert.Null(app.SelectedOrchid);
            await app.AddOrchidAsync("Vanda");
            var first = Assert.Single(app.OpenStore().List());
            await AssertAddedProfileAsync(app, first);

            await app.AddOrchidAsync("Miltonia");
            var second = Assert.Single(app.OpenStore().List(), plant => plant.Id != first.Id);
            await AssertAddedProfileAsync(app, second);
            app.CloseAddRow();
            app.AssertSelectedProfile(second);
        });

    [Fact]
    public Task AddingADuplicateReplacesThePreviousDetailsAndLetsMeEditOnlyTheNewPlant() =>
        CollectionAppDriver.RunWithSetupAsync(path =>
        {
            var store = new OrchidStore(path);
            var original = store.Add("Vanda");
            store.SaveSeller(original.Id, "Garden East");
            store.SaveEvent(original.Id, new(null, "Bloom", "2024", "First spike"));
        }, async app =>
        {
            app.Search("van");
            var original = Assert.Single(app.VisibleOrchids);
            await app.SelectOrchidAsync(original.Id);
            Assert.Contains("Garden East", app.VisibleProfileText);
            var bloom = Assert.Single(app.TimelineEntries);

            await app.AddOrchidAsync(original.Name);
            var added = Assert.Single(app.OpenStore().List(), plant => plant.Id != original.Id);
            await AssertAddedProfileAsync(app, added);
            Assert.Equal("van", app.SearchText);
            Assert.DoesNotContain("Garden East", app.VisibleProfileText);

            await app.RenameSelectedAsync("Vanda Blue");
            await app.ReopenAsync();
            Assert.Equal([added with { Name = "Vanda Blue" }, original], app.VisibleOrchids);
            await app.SelectOrchidAsync(original.Id);
            Assert.Contains("Garden East", app.VisibleProfileText);
            Assert.Equal(bloom, Assert.Single(app.TimelineEntries));
        });

    [Fact]
    public Task InvalidCancelledAndFailedAddsKeepThePreviousProfileUntilRetrySucceeds() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            app.Search("van");
            var original = Assert.Single(app.VisibleOrchids);
            await app.SelectOrchidAsync(original.Id);
            await app.AddOrchidAsync("   ");
            app.AssertSelectedProfile(original);
            app.CloseAddRow();
            app.AssertSelectedProfile(original);

            Sql(app.DatabasePath, """
                CREATE TRIGGER reject_add BEFORE INSERT ON orchids
                BEGIN SELECT RAISE(ABORT, 'Save interrupted'); END;
                """);
            await app.AddOrchidAsync("Cattleya");
            Assert.Contains("try again", app.StatusMessage ?? "", StringComparison.OrdinalIgnoreCase);
            app.AssertSelectedProfile(original);
            Assert.Equal("van", app.SearchText);
            Assert.Equal(original, Assert.Single(app.OpenStore().List()));

            Sql(app.DatabasePath, "DROP TRIGGER reject_add;");
            await app.ClickAddOrchidAsync();
            var added = Assert.Single(app.OpenStore().List(), plant => plant.Id != original.Id);
            Assert.Equal("Cattleya", added.Name);
            await AssertAddedProfileAsync(app, added);
            Assert.True(string.IsNullOrEmpty(app.SearchText));
            await app.ReopenAsync();
            Assert.Equal([added, original], app.VisibleOrchids);
        }, "Vanda");

    private static async Task AssertAddedProfileAsync(CollectionAppDriver app, Orchid saved)
    {
        await app.WaitForTimelineLoadedAsync();
        app.AssertSelectedProfile(saved);
        Assert.Empty(app.TimelineEntries);
        Assert.Equal("No events yet.", app.TimelineMessage);
        Assert.True(app.AddNameFocused);
    }
}
