using Avalonia.Controls;
using Orchideskit.Tests.Harness;
using Xunit;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class CollectionWorkflowSpecs
{
    [Fact]
    public Task AddDuplicatePlantsSearchArchiveRestoreAndVerifyAcrossRestart() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            await app.AddOrchidAsync("Phalaenopsis 'Léa'");
            await app.AddOrchidAsync("Phalaenopsis 'Léa'");
            await app.AddOrchidAsync("Cattleya Amber");
            app.CloseAddRow();

            Assert.Equal("3", app.CollectionTotal);
            var duplicates = app.VisibleOrchids.Where(p => p.Name == "Phalaenopsis 'Léa'").ToArray();
            Assert.Equal(2, duplicates.Length);
            Assert.NotEqual(duplicates[0].Id, duplicates[1].Id);

            app.Search("léa");
            Assert.Equal("2 matches", app.MatchCount);
            Assert.Equal("3", app.CollectionTotal);
            Assert.Equal(2, app.VisibleOrchids.Count);

            // Archive only the older duplicate and confirm the newer duplicate stays active.
            var older = duplicates[1];
            var newer = duplicates[0];
            await app.SelectOrchidAsync(older.Id);
            await app.ArchiveSelectedAsync("Sold", "2024-05", "Spring show");

            Assert.Equal("2", app.CollectionTotal);
            Assert.Equal([newer.Id], app.VisibleOrchids.Select(p => p.Id));

            await app.ReopenAsync();
            app.SwitchToArchive();
            Assert.Equal([older.Id], app.VisibleOrchids.Select(p => p.Id));

            await app.SelectOrchidAsync(older.Id);
            Assert.Contains("Sold", app.VisibleProfileText);
            Assert.Contains("Spring show", app.VisibleProfileText);

            await app.RestoreSelectedAsync();
            Assert.Empty(app.VisibleOrchids);

            app.SwitchToMyOrchids();
            Assert.Equal("3", app.CollectionTotal);
            Assert.Equal(3, app.OpenStore().List().Count);
        });

    [Fact]
    public Task BlankAddLeavesFilteredCollectionUnchangedAndNonMatchingAddClearsFilter() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            app.Search("vanda");
            Assert.Single(app.VisibleOrchids);

            await app.AddOrchidAsync("   ");
            Assert.Contains("Enter an orchid name", app.StatusMessage ?? "");
            Assert.Single(app.VisibleOrchids);
            Assert.Equal(2, app.OpenStore().List().Count);

            await app.AddOrchidAsync("Dendrobium Nobile");
            Assert.Null(app.MatchCount);
            Assert.Equal(3, app.VisibleOrchids.Count);
            Assert.Equal("Dendrobium Nobile", app.VisibleOrchids[0].Name);
        }, "Vanda Blue", "Cattleya Snow");

    [Fact]
    public Task OfflineDatabaseDuringAddPreservesDraftAndRecoversOnRetryWithoutDuplicates() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            app.Search("van");
            File.Move(app.DatabasePath, app.DatabasePath + ".offline");
            Directory.CreateDirectory(app.DatabasePath);

            try
            {
                await app.AddOrchidAsync("Miltoniopsis");
                Assert.Contains("try again", app.StatusMessage ?? "", StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("SQLite", app.StatusMessage ?? "", StringComparison.OrdinalIgnoreCase);
                Assert.Equal("Miltoniopsis", CollectionAppDriver.Require(app.Window.FindControl<TextBox>("NameInput")).Text);
            }
            finally
            {
                Directory.Delete(app.DatabasePath);
                File.Move(app.DatabasePath + ".offline", app.DatabasePath);
            }

            await app.AddOrchidAsync("Miltoniopsis");
            Assert.Equal(2, app.OpenStore().List().Count);
            Assert.Equal("Miltoniopsis", app.VisibleOrchids[0].Name);
        }, "Vanda Blue");
}
