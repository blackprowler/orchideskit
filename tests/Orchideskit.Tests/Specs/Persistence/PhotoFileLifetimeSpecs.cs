using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;

namespace Orchideskit.Tests.Specs.Persistence;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class PhotoFileLifetimeSpecs
{
    [Fact]
    public Task CloseKeepsTheCollectionLeaseUntilTheBackgroundImportFinishes() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var plant = Assert.Single(app.VisibleOrchids);
            var path = Path.Combine(app.DataDirectory, "phone.jpg");
            var bytes = Camera();
            await File.WriteAllBytesAsync(path, bytes);
            using var writer = Connection(app.DatabasePath);
            await writer.OpenAsync();
            using var transaction = await writer.BeginTransactionAsync();
            var saving = app.Window.ImportAsync(plant.Id, null, [(path, null, "Bloom")]);
            try
            {
                Assert.False(saving.IsCompleted);
                app.Window.Close();
                Assert.True(app.Window.IsVisible);
                Assert.True(app.HoldsCollectionLease);
            }
            finally
            {
                await transaction.RollbackAsync();
                await saving;
            }

            var id = Assert.Single(await saving);
            await app.ReopenAsync(_ => Assert.False(app.HoldsCollectionLease));
            var reopened = app.OpenStore();
            Assert.Equal(plant, Assert.Single(app.VisibleOrchids));
            Assert.Equal(bytes, await File.ReadAllBytesAsync(reopened.Original(id)));
            AssertPicture(reopened.Preview(id));
            Assert.Equal(1L, Sql(app.DatabasePath, "SELECT count(*) FROM photos;"));
        }, "Vanda");
}
