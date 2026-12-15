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
