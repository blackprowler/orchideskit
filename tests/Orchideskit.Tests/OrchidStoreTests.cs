using Xunit;

namespace Orchideskit.Tests;

public sealed class OrchidStoreTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("orchideskit-");
    private string DatabasePath => Path.Combine(_directory.FullName, "collection.db");

    [Fact]
    public void NewCollectionIsEmpty() => Assert.Empty(new OrchidStore(DatabasePath).List());

    [Fact]
    public void ReopeningPreservesNamesAndListsNewestFirst()
    {
        var store = new OrchidStore(DatabasePath);
        var first = store.Add("  Phalaenopsis 'Léa'  ");
        var second = store.Add("Cattleya × hybrida");

        Assert.Equal("Phalaenopsis 'Léa'", first.Name);
        Assert.Equal([second, first], new OrchidStore(DatabasePath).List());
    }

    [Fact]
    public void TwoPlantsCanHaveTheSameName()
    {
        var store = new OrchidStore(DatabasePath);
        var first = store.Add("Vanda");
        var second = store.Add("Vanda");

        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal(2, store.List().Count);
    }

    [Fact]
    public void ReopeningPreservesRenameOfOnlyTheOlderSameNamedPlant()
    {
        var store = new OrchidStore(DatabasePath);
        var older = store.Add("Vanda");
        var newer = store.Add("Vanda");

        Assert.True(store.Rename(older.Id, "  Vanda Blue  "));

        Assert.Equal([newer, older with { Name = "Vanda Blue" }], new OrchidStore(DatabasePath).List());
    }

    [Fact]
    public void RenameAllowsANameAlreadyInUse()
    {
        var store = new OrchidStore(DatabasePath);
        var first = store.Add("Vanda");
        var second = store.Add("Cattleya");

        Assert.True(store.Rename(second.Id, first.Name));

        Assert.Equal([second with { Name = first.Name }, first], new OrchidStore(DatabasePath).List());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t ")]
    public void RenameRejectsMissingNameWithoutChangingSavedPlant(string? name)
    {
        var store = new OrchidStore(DatabasePath);
        var plant = store.Add("Vanda");

        Assert.ThrowsAny<ArgumentException>(() => store.Rename(plant.Id, name));
        Assert.Equal([plant], new OrchidStore(DatabasePath).List());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t ")]
    public void MissingNameDoesNotWriteARow(string? name)
    {
        var store = new OrchidStore(DatabasePath);

        Assert.ThrowsAny<ArgumentException>(() => store.Add(name));
        Assert.Empty(store.List());
    }

    public void Dispose() => _directory.Delete(recursive: true);
}
