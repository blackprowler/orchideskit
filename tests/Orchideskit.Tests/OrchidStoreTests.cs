using Microsoft.Data.Sqlite;
using Xunit;

namespace Orchideskit.Tests;

public sealed class OrchidStoreTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("orchideskit-");
    private string DatabasePath => Path.Combine(_directory.FullName, "collection.db");

    [Fact]
    public void NewCollectionIsEmpty() => Assert.Empty(new OrchidStore(DatabasePath).List());

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OpeningCollectionAddsEmptyNotesWithoutReplacingPlants(bool upgrade)
    {
        if (upgrade)
            ExecuteSql("""
                CREATE TABLE orchids (
                    id INTEGER PRIMARY KEY,
                    name TEXT NOT NULL CHECK (length(trim(name)) > 0)
                );
                INSERT INTO orchids VALUES (5, 'Vanda'), (17, 'Vanda');
                """);

        var store = new OrchidStore(DatabasePath);
        Assert.Equal(3L, ExecuteSql("PRAGMA user_version;"));
        var added = store.Add("Léa");
        Orchid[] expected = upgrade ? [added, new(17, "Vanda"), new(5, "Vanda")] : [added];
        Assert.Equal(expected, new OrchidStore(DatabasePath).List());
        Assert.Equal((long)expected.Length, ExecuteSql("SELECT count(*) FROM orchids WHERE notes = '';"));
        Assert.Equal((long)expected.Length, ExecuteSql("SELECT count(*) FROM orchids WHERE seller = '';"));
    }

    [Fact]
    public void AddingSellerPreservesVersionOneNotesAndDuplicateIds()
    {
        ExecuteSql("""
            CREATE TABLE orchids (
                id INTEGER PRIMARY KEY,
                name TEXT NOT NULL CHECK (length(trim(name)) > 0),
                notes TEXT NOT NULL DEFAULT ''
            );
            INSERT INTO orchids VALUES (5, 'Vanda', 'Blue pot'), (17, 'Vanda', 'Léa');
            PRAGMA user_version = 1;
            """);

        var store = new OrchidStore(DatabasePath);
        Assert.Equal(3L, ExecuteSql("PRAGMA user_version;"));
        var added = store.Add("Cattleya");
        Assert.Equal([added, new(17, "Vanda", "Léa"), new(5, "Vanda", "Blue pot")],
            new OrchidStore(DatabasePath).List());
        Assert.Equal(3L, ExecuteSql("SELECT count(*) FROM orchids WHERE seller = '';"));
    }

    [Fact]
    public void AddingPricePreservesVersionTwoPlantsAndLeavesPricesUnknown()
    {
        ExecuteSql("""
            CREATE TABLE orchids (
                id INTEGER PRIMARY KEY,
                name TEXT NOT NULL CHECK (length(trim(name)) > 0),
                notes TEXT NOT NULL DEFAULT '',
                seller TEXT NOT NULL DEFAULT ''
            );
            INSERT INTO orchids VALUES (5, 'Vanda', 'Blue pot', 'Maria'), (17, 'Vanda', '', 'Léa');
            PRAGMA user_version = 2;
            """);

        var store = new OrchidStore(DatabasePath);
        Assert.Equal(3L, ExecuteSql("PRAGMA user_version;"));
        var added = store.Add("Vanda");
        Assert.Equal([added, new(17, "Vanda", "", "Léa"), new(5, "Vanda", "Blue pot", "Maria")],
            new OrchidStore(DatabasePath).List());
        Assert.Equal(3L, ExecuteSql("SELECT count(*) FROM orchids WHERE purchase_price_cents IS NULL;"));
    }

    [Fact]
    public void FailedPriceUpgradeRollsBackSellerAndVersion()
    {
        ExecuteSql("""
            CREATE TABLE orchids (id INTEGER PRIMARY KEY, name TEXT, notes TEXT, purchase_price_cents INTEGER);
            INSERT INTO orchids VALUES (5, 'Vanda', 'Original', 1250);
            PRAGMA user_version = 1;
            """);

        Assert.Throws<SqliteException>(() => new OrchidStore(DatabasePath));
        Assert.Equal(1L, ExecuteSql("PRAGMA user_version;"));
        Assert.Equal(0L, ExecuteSql("SELECT count(*) FROM pragma_table_info('orchids') WHERE name = 'seller';"));
        Assert.Equal(1250L, ExecuteSql("SELECT purchase_price_cents FROM orchids WHERE id = 5;"));
    }

    [Fact]
    public void FailedSellerUpgradeRollsBackNotesAndVersion()
    {
        ExecuteSql("""
            CREATE TABLE orchids (id INTEGER PRIMARY KEY, name TEXT, seller TEXT);
            INSERT INTO orchids VALUES (5, 'Vanda', 'Original');
            """);

        Assert.Throws<SqliteException>(() => new OrchidStore(DatabasePath));
        Assert.Equal(0L, ExecuteSql("PRAGMA user_version;"));
        Assert.Equal(0L, ExecuteSql("SELECT count(*) FROM pragma_table_info('orchids') WHERE name = 'notes';"));
        Assert.Equal("Original", ExecuteSql("SELECT seller FROM orchids WHERE id = 5;"));
    }

    [Fact]
    public void FailedUpgradePreservesUnversionedCollection()
    {
        ExecuteSql("""
            CREATE TABLE orchids (id INTEGER PRIMARY KEY, name TEXT, notes TEXT);
            INSERT INTO orchids VALUES (5, 'Vanda', 'Original');
            """);

        Assert.Throws<SqliteException>(() => new OrchidStore(DatabasePath));
        Assert.Equal(0L, ExecuteSql("PRAGMA user_version;"));
        Assert.Equal("Original", ExecuteSql("SELECT notes FROM orchids WHERE id = 5 AND name = 'Vanda';"));
    }

    [Fact]
    public void NewerCollectionIsRejectedWithoutChanges()
    {
        ExecuteSql("PRAGMA user_version = 99;");

        Assert.Throws<IOException>(() => new OrchidStore(DatabasePath));
        Assert.Equal(99L, ExecuteSql("PRAGMA user_version;"));
        Assert.Equal(0L, ExecuteSql("SELECT count(*) FROM sqlite_schema;"));
    }

    private object? ExecuteSql(string sql)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Pooling = false
        }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }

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
    public void PurchasePricesStayWithTheirPlantAndDistinguishZeroFromUnknown()
    {
        var store = new OrchidStore(DatabasePath);
        var older = store.Add("Vanda");
        var newer = store.Add("Vanda");
        store.SaveNotes(older.Id, "Blue pot");
        store.SaveSeller(older.Id, "Léa");
        store.SaveSeller(newer.Id, "Maria");
        Assert.True(store.SavePurchasePrice(older.Id, 1250));
        Assert.True(store.SavePurchasePrice(newer.Id, 0));
        var added = store.Add("Vanda");

        Assert.Null(added.PurchasePriceCents);
        var priced = older with { Notes = "Blue pot", Seller = "Léa", PurchasePriceCents = 1250 };
        var free = newer with { Seller = "Maria", PurchasePriceCents = 0 };
        Assert.Equal([added, free, priced], new OrchidStore(DatabasePath).List());
    }

    [Fact]
    public void ReopeningPreservesDifferentSellersForSameNamedPlants()
    {
        var store = new OrchidStore(DatabasePath);
        var older = store.Add("Vanda");
        var newer = store.Add("Vanda");
        store.SaveNotes(older.Id, "Blue pot");

        Assert.Equal("Léa's Nursery", store.SaveSeller(older.Id, "  Léa's Nursery  "));
        Assert.Equal("Maria Silva", store.SaveSeller(newer.Id, "Maria Silva"));

        Assert.Equal([newer with { Seller = "Maria Silva" }, older with { Seller = "Léa's Nursery", Notes = "Blue pot" }],
            new OrchidStore(DatabasePath).List());
    }

    [Theory]
    [InlineData("New nursery", "New nursery")]
    [InlineData("  ", "")]
    [InlineData(null, "")]
    public void ChangingAReusedSellerOnlyUpdatesOnePlant(string? draft, string expected)
    {
        var store = new OrchidStore(DatabasePath);
        var first = store.Add("Vanda");
        var second = store.Add("Vanda");
        store.SaveSeller(first.Id, "Orchid Garden");
        store.SaveSeller(second.Id, "Orchid Garden");
        store.SaveNotes(first.Id, "Blue pot");

        Assert.Equal(expected, store.SaveSeller(first.Id, draft));
        Assert.Null(store.SaveSeller(-1, draft));
        Assert.Equal([second with { Seller = "Orchid Garden" }, first with { Notes = "Blue pot", Seller = expected }],
            new OrchidStore(DatabasePath).List());
    }

    [Fact]
    public void ReopeningPreservesMultilineNotesOnlyForTheSelectedId()
    {
        var store = new OrchidStore(DatabasePath);
        var older = store.Add("Vanda");
        var newer = store.Add("Vanda");
        const string notes = "  Léa's pot — chipped!\n‘Bleu’ × 2.  ";

        Assert.True(store.SaveNotes(older.Id, notes));

        Assert.Equal([newer, older with { Notes = notes }], new OrchidStore(DatabasePath).List());
    }

    [Theory]
    [InlineData("New pot")]
    [InlineData("")]
    public void EditingOrClearingNotesPreservesOtherDetails(string replacement)
    {
        var store = new OrchidStore(DatabasePath);
        var older = store.Add("Vanda");
        var newer = store.Add("Vanda");
        store.SaveNotes(older.Id, "Blue pot");
        store.SaveNotes(newer.Id, "White pot");

        Assert.True(store.SaveNotes(older.Id, replacement));
        Assert.True(store.Rename(older.Id, "Vanda Blue"));

        Assert.Equal([newer with { Notes = "White pot" }, older with { Name = "Vanda Blue", Notes = replacement }],
            new OrchidStore(DatabasePath).List());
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
