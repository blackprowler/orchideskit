using System.Globalization;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Orchideskit.Tests;

public sealed class OrchidStoreTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("orchideskit-");
    private string DatabasePath => Path.Combine(_directory.FullName, "collection.db");

    private const long CurrentVersion = 5;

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
        Assert.Equal(CurrentVersion, ExecuteSql("PRAGMA user_version;"));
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
        Assert.Equal(CurrentVersion, ExecuteSql("PRAGMA user_version;"));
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
        Assert.Equal(CurrentVersion, ExecuteSql("PRAGMA user_version;"));
        var added = store.Add("Vanda");
        Assert.Equal([added, new(17, "Vanda", "", "Léa"), new(5, "Vanda", "Blue pot", "Maria")],
            new OrchidStore(DatabasePath).List());
        Assert.Equal(3L, ExecuteSql("SELECT count(*) FROM orchids WHERE purchase_price_cents IS NULL;"));
    }

    [Fact]
    public void AddingAcquisitionDatePreservesVersionThreePlants()
    {
        ExecuteSql("""
            CREATE TABLE orchids (
                id INTEGER PRIMARY KEY, name TEXT NOT NULL, notes TEXT NOT NULL DEFAULT '',
                seller TEXT NOT NULL DEFAULT '', purchase_price_cents INTEGER
            );
            INSERT INTO orchids VALUES (5, 'Vanda', 'Blue pot', 'Maria', 1250), (17, 'Vanda', '', 'Léa', 0);
            PRAGMA user_version = 3;
            """);

        var store = new OrchidStore(DatabasePath);
        Assert.Equal(CurrentVersion, ExecuteSql("PRAGMA user_version;"));
        var added = store.Add("Vanda");
        Assert.Equal([added, new(17, "Vanda", "", "Léa", 0), new(5, "Vanda", "Blue pot", "Maria", 1250)],
            new OrchidStore(DatabasePath).List());
        Assert.Equal(3L, ExecuteSql("SELECT count(*) FROM orchids WHERE acquisition_date IS NULL;"));
    }

    [Fact]
    public void AddingClassificationPreservesVersionFourPlants()
    {
        ExecuteSql("""
            CREATE TABLE orchids (
                id INTEGER PRIMARY KEY, name TEXT NOT NULL, notes TEXT NOT NULL DEFAULT '',
                seller TEXT NOT NULL DEFAULT '', purchase_price_cents INTEGER, acquisition_date TEXT
            );
            INSERT INTO orchids VALUES (5, 'Vanda', 'Blue pot', 'Maria', 1250, '2022-03'),
                                       (17, 'Vanda', '', 'Léa', 0, '2024-02-29');
            PRAGMA user_version = 4;
            """);

        var store = new OrchidStore(DatabasePath);
        Assert.Equal(CurrentVersion, ExecuteSql("PRAGMA user_version;"));
        var added = store.Add("Vanda");
        Assert.Equal([added, new(17, "Vanda", "", "Léa", 0, "2024-02-29"),
            new(5, "Vanda", "Blue pot", "Maria", 1250, "2022-03")], new OrchidStore(DatabasePath).List());
        Assert.Equal(3L, ExecuteSql("SELECT count(*) FROM orchids WHERE classification = 0;"));
    }

    [Fact]
    public void FailedClassificationUpgradeRollsBackDateAndVersion()
    {
        ExecuteSql("""
            CREATE TABLE orchids (id INTEGER PRIMARY KEY, name TEXT, notes TEXT, seller TEXT,
                                  purchase_price_cents INTEGER, classification TEXT);
            INSERT INTO orchids VALUES (5, 'Vanda', '', '', 1250, 'Original');
            PRAGMA user_version = 3;
            """);

        Assert.Throws<SqliteException>(() => new OrchidStore(DatabasePath));
        Assert.Equal(3L, ExecuteSql("PRAGMA user_version;"));
        Assert.Equal(0L, ExecuteSql("SELECT count(*) FROM pragma_table_info('orchids') WHERE name = 'acquisition_date';"));
        Assert.Equal("Original", ExecuteSql("SELECT classification FROM orchids WHERE id = 5;"));
    }

    [Fact]
    public void FailedDateUpgradeRollsBackPriceAndVersion()
    {
        ExecuteSql("""
            CREATE TABLE orchids (id INTEGER PRIMARY KEY, name TEXT, notes TEXT, seller TEXT, acquisition_date TEXT);
            INSERT INTO orchids VALUES (5, 'Vanda', '', '', 'Original');
            PRAGMA user_version = 2;
            """);

        Assert.Throws<SqliteException>(() => new OrchidStore(DatabasePath));
        Assert.Equal(2L, ExecuteSql("PRAGMA user_version;"));
        Assert.Equal(0L, ExecuteSql("SELECT count(*) FROM pragma_table_info('orchids') WHERE name = 'purchase_price_cents';"));
        Assert.Equal("Original", ExecuteSql("SELECT acquisition_date FROM orchids WHERE id = 5;"));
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
    public void ClassificationStaysWithOnePlantAcrossCorrectionsAndReopens()
    {
        var store = new OrchidStore(DatabasePath);
        var older = store.Add("Vanda");
        var newer = store.Add("Vanda");
        store.SaveNotes(older.Id, "Blue pot");
        store.SaveSeller(older.Id, "Léa");
        store.SavePurchasePrice(older.Id, 1250);
        store.SaveAcquisitionDate(older.Id, "2022-03");
        var original = store.List()[1];
        Assert.Equal(Classification.Unspecified, older.Classification);
        Assert.True(store.SaveClassification(newer.Id, Classification.Hybrid));
        foreach (var value in new[] { Classification.Species, Classification.Hybrid, Classification.Unspecified })
        {
            Assert.True(store.SaveClassification(older.Id, value));
            Assert.Equal([newer with { Classification = Classification.Hybrid }, original with { Classification = value }],
                new OrchidStore(DatabasePath).List());
        }
    }

    [Fact]
    public void AcquisitionDatePermitsCurrentButNotNextPeriod()
    {
        var today = new DateOnly(2024, 2, 28);
        Assert.True(Orchid.IsValidAcquisitionDate("2024", today));
        Assert.True(Orchid.IsValidAcquisitionDate("2024-02", today));
        Assert.False(Orchid.IsValidAcquisitionDate("2024-02-29", today));
        Assert.False(Orchid.IsValidAcquisitionDate("2024-03", today));
        Assert.False(Orchid.IsValidAcquisitionDate("2025", today));
    }

    [Fact]
    public void AcquisitionDateRejectsInvalidAndFutureValuesWithoutReplacingToday()
    {
        var store = new OrchidStore(DatabasePath);
        var plant = store.Add("Vanda");
        var today = DateOnly.FromDateTime(DateTime.Today);
        foreach (var format in new[] { "yyyy", "yyyy-MM", "yyyy-MM-dd" })
        {
            var current = today.ToString(format, CultureInfo.InvariantCulture);
            Assert.True(store.SaveAcquisitionDate(plant.Id, current));
            Assert.Equal(current, Assert.Single(store.List()).AcquisitionDate);
        }

        var original = Assert.Single(store.List());
        foreach (var invalid in new[] { "0000", "2022-00", "2022-13", "2023-02-29", "2022-04-31", "2022-3",
            "03/04/2022", "yesterday", "9999", "9999-12", today.AddDays(1).ToString("O", CultureInfo.InvariantCulture) })
        {
            Assert.Throws<ArgumentException>(() => store.SaveAcquisitionDate(plant.Id, invalid));
            Assert.Equal(original, Assert.Single(new OrchidStore(DatabasePath).List()));
        }
    }

    [Fact]
    public void AcquisitionDatesPreservePrecisionAndOtherDetailsAcrossReopens()
    {
        var store = new OrchidStore(DatabasePath);
        var older = store.Add("Vanda");
        var newer = store.Add("Vanda");
        store.SaveNotes(older.Id, "Blue pot");
        store.SaveSeller(older.Id, "Léa");
        store.SavePurchasePrice(older.Id, 1250);
        var original = store.List();
        Assert.All(original, plant => Assert.Null(plant.AcquisitionDate));
        Assert.True(store.SaveAcquisitionDate(newer.Id, "2022"));
        foreach (var date in new string?[] { "2024-02-29", "2022-03", "2021", null })
        {
            Assert.True(store.SaveAcquisitionDate(older.Id, date));
            Assert.Equal([newer with { AcquisitionDate = "2022" }, original[1] with { AcquisitionDate = date }],
                new OrchidStore(DatabasePath).List());
        }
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
