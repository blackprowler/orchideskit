using System.Globalization;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Orchideskit.Tests;

public sealed class OrchidStoreTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("orchideskit-");
    private string DatabasePath => Path.Combine(_directory.FullName, "collection.db");

    private const long CurrentVersion = 9;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RecordingTimeUpgradePreservesVersionEightWithoutInventingTimes(bool recover)
    {
        ExecuteSql("""
            CREATE TABLE orchids (id INTEGER PRIMARY KEY, name TEXT NOT NULL, notes TEXT DEFAULT '',
                seller TEXT DEFAULT '', purchase_price_cents INTEGER, acquisition_date TEXT, classification INTEGER DEFAULT 0,
                division_id INTEGER REFERENCES events(id));
            CREATE TABLE events (id INTEGER PRIMARY KEY, orchid_id INTEGER REFERENCES orchids(id), kind TEXT,
                event_date TEXT, note TEXT, fertilizer TEXT);
            CREATE TABLE archives (id INTEGER PRIMARY KEY, orchid_id INTEGER REFERENCES orchids(id), reason TEXT,
                event_date TEXT, note TEXT, recorded_on TEXT, restored_on TEXT);
            INSERT INTO orchids VALUES (5, 'Vanda', 'Blue pot', 'Maria', 1250, '2022-03', 1, NULL);
            INSERT INTO events VALUES (9, 5, 'Division', '2023', 'Split', '');
            INSERT INTO orchids VALUES (17, 'Vanda', '', '', NULL, NULL, 0, 9);
            INSERT INTO events VALUES (21, 17, 'Fertilizing', NULL, 'Weekly', 'Mix');
            INSERT INTO archives VALUES (8, 5, 'Sold', '2024-02', 'Fair', '2024-02-29', NULL);
            PRAGMA user_version = 8;
            """);
        if (recover)
        {
            var backup = DatabasePath + ".v8";
            File.Move(DatabasePath, backup);
            var bytes = File.ReadAllBytes(backup);
            new OrchidStore(DatabasePath).Recover(backup);
            Assert.Equal(bytes, File.ReadAllBytes(backup));
        }
        var store = new OrchidStore(DatabasePath);
        Assert.Equal(CurrentVersion, ExecuteSql("PRAGMA user_version;"));
        var plants = store.ListAll();
        Assert.Equal([new Orchid(17, "Vanda", Origin: new(9, 5, "2023")),
            new(5, "Vanda", "Blue pot", "Maria", 1250, "2022-03", Classification.Species, new("Sold", "2024-02", "Fair"))],
            plants);
        Assert.Equal("2024-02-29", ExecuteSql("SELECT recorded_on FROM archives WHERE id = 8;"));
        Assert.Equal([new HistoryEntry(null, "Archived: Sold", "2024-02", "Fair"),
            new(9, "Division", "2023", "Split")], store.History(5));
        var feeding = Assert.Single(store.History(17));
        Assert.Equal(new HistoryEntry(21, "Fertilizing", null, "Weekly", "Mix"), feeding);
        Assert.Equal(21L, store.SaveEvent(17, feeding with { Note = "Monthly" }));
        var reopened = new OrchidStore(DatabasePath);
        Assert.Equal(2L, ExecuteSql("SELECT count(*) FROM events WHERE recorded_at IS NULL;"));
        Assert.Equal(22L, reopened.SaveEvent(5, new(null, "Bloom", "2023-02-14", "Pink")));
        Assert.Equal(1L, ExecuteSql("SELECT count(*) FROM events WHERE recorded_at IS NOT NULL AND id = 22;"));
        Assert.Equal(plants, new OrchidStore(DatabasePath).ListAll());
    }

    [Fact]
    public void RecordingTimeUpgradeFailureRollsBackDivisionLinkAndVersion()
    {
        ExecuteSql("""
            CREATE TABLE orchids (id INTEGER PRIMARY KEY, name TEXT);
            INSERT INTO orchids VALUES (5, 'Vanda'), (17, 'Vanda');
            CREATE TABLE events (id INTEGER PRIMARY KEY, recorded_at TEXT);
            INSERT INTO events VALUES (9, 'Original');
            PRAGMA user_version = 7;
            """);
        Assert.Throws<SqliteException>(() => new OrchidStore(DatabasePath));
        Assert.Equal(7L, ExecuteSql("PRAGMA user_version;"));
        Assert.Equal(2L, ExecuteSql("SELECT count(*) FROM pragma_table_info('orchids');"));
        Assert.Equal(2L, ExecuteSql("SELECT count(*) FROM orchids WHERE name = 'Vanda';"));
        Assert.Equal("Original", ExecuteSql("SELECT recorded_at FROM events WHERE id = 9;"));
    }

    [Fact]
    public void RecordingTimeSurvivesCorrectionBackupAndRecoverySeparatelyFromEventDate()
    {
        var store = new OrchidStore(DatabasePath);
        var id = store.Add("Vanda").Id;
        var year = DateTime.Today.AddYears(-1).ToString("yyyy", CultureInfo.InvariantCulture);
        var before = DateTime.UtcNow;
        var bloom = store.SaveEvent(id, new(null, "Bloom", year, "First bloom"));
        var after = DateTime.UtcNow;
        Assert.Equal(CurrentVersion, ExecuteSql("PRAGMA user_version;"));
        var recorded = Assert.IsType<string>(ExecuteSql("SELECT recorded_at FROM events;"));
        var time = DateTime.ParseExact(recorded, "O", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
        Assert.Equal(DateTimeKind.Utc, time.Kind);
        Assert.InRange(time, before, after);
        var edited = new HistoryEntry(bloom, "Bloom", year, "Three flowers");
        Assert.Equal(bloom, new OrchidStore(DatabasePath).SaveEvent(id, edited));
        var later = store.SaveEvent(id, new(null, "Repotting", null, "Bark"));
        var backup = DatabasePath + ".backup";
        store.Backup(backup);
        Assert.True(store.Rename(id, "Changed"));
        store.Recover(backup, replace: true);
        var reopened = new OrchidStore(DatabasePath);
        Assert.Equal([edited, new(later, "Repotting", null, "Bark")], reopened.History(id));
        Assert.Equal(recorded, ExecuteSql("SELECT recorded_at FROM events WHERE kind = 'Bloom';"));
        Assert.Equal(2L, ExecuteSql("SELECT count(recorded_at) FROM events;"));
    }

    [Fact]
    public void RecoveryRestoresAnIndependentCollectionWithHistoryAndDivisionLinks()
    {
        var source = new OrchidStore(Path.Combine(_directory.FullName, "source.db"));
        var id = source.Add("Vanda").Id;
        source.SaveNotes(id, "Léa");
        source.SaveSeller(id, "Nursery");
        source.SavePurchasePrice(id, 1500);
        source.SaveAcquisitionDate(id, "2023-02");
        source.SaveClassification(id, Classification.Hybrid);
        source.SaveEvent(id, new(null, "Division", "2024", "Split"), "Vanda", "Vanda");
        source.SaveEvent(source.List()[0].Id, new(null, "Bloom", "2025", "Blue"));
        source.Archive(id, "Sold", "2025", "Market");
        var path = Path.Combine(_directory.FullName, "backup.db");
        source.Backup(path);
        var bytes = File.ReadAllBytes(path);

        var result = new OrchidStore(DatabasePath).Recover(path);
        Assert.Null(result.SafetyPath);
        Assert.Equal(source.ListAll(), result.Plants);
        var recovered = new OrchidStore(DatabasePath);
        Assert.Equal(source.ListAll(), recovered.ListAll());
        foreach (var plant in source.ListAll())
            Assert.Equal(source.History(plant.Id), recovered.History(plant.Id));
        Assert.True(recovered.Restore(id));
        Assert.Equal(bytes, File.ReadAllBytes(path));
    }

    [Fact]
    public void RecoveryRequiresConfirmationAndKeepsARecoverableCopyEvenForArchiveOnly()
    {
        var path = Path.Combine(_directory.FullName, "other.db");
        var other = new OrchidStore(path).Add("Vanda");
        var store = new OrchidStore(DatabasePath);
        var id = store.Add("Léa").Id;
        store.Archive(id, "Died", null, "Frost");
        var original = store.ListAll();
        var history = store.History(id);
        Assert.Throws<IOException>(() => store.Recover(path));
        Assert.Equal(original, store.ListAll());

        var safety = store.Recover(path, replace: true).SafetyPath;
        Assert.True(File.Exists(safety));
        Assert.Equal([other], new OrchidStore(DatabasePath).ListAll());
        var next = store.Recover(safety, replace: true).SafetyPath;
        Assert.NotEqual(safety, next);
        Assert.Equal(original, new OrchidStore(DatabasePath).ListAll());
        Assert.Equal(history, store.History(id));
        Assert.Equal([other], new OrchidStore(next!).ListAll());
    }

    [Fact]
    public void RecoveryStopsIfSafetyCopyFailsAndRollsBackInterruptedReplacement()
    {
        var path = Path.Combine(_directory.FullName, "other.db");
        new OrchidStore(path).Add("Vanda");
        var store = new OrchidStore(DatabasePath);
        var original = store.Add("Léa");
        var folder = Path.Combine(_directory.FullName, "Recovery backups");
        File.WriteAllText(folder, "Not a directory");
        Assert.Throws<IOException>(() => store.Recover(path, replace: true));
        Assert.Equal([original], store.ListAll());
        File.Delete(folder);
        // A trigger would now fail safety-copy validation before the transaction reaches INSERT.
        new OrchidStore(path).Add("Vanda");
        ExecuteSql("CREATE UNIQUE INDEX interrupt_second_insert ON orchids(name);");
        Assert.Throws<SqliteException>(() => store.Recover(path, replace: true));
        Assert.Equal([original], new OrchidStore(DatabasePath).ListAll());
        Assert.True(store.Rename(original.Id, "Still usable"));
    }

    [Fact]
    public void RecoveryRejectsWhitespaceOnlyNamesBeforeReplacingPlants()
    {
        var store = new OrchidStore(DatabasePath);
        var original = store.Add("Vanda");
        // SQLite trim() only removes spaces, not other whitespace rejected by Add and Rename.
        ExecuteSql("UPDATE orchids SET name = char(9);");
        var path = DatabasePath + ".invalid";
        store.Backup(path);
        Assert.True(store.Rename(original.Id, original.Name));
        var bytes = File.ReadAllBytes(path);

        Assert.Throws<IOException>(() => store.Recover(path, replace: true));
        Assert.Equal([original], new OrchidStore(DatabasePath).List());
        Assert.Empty(_directory.GetDirectories());
        Assert.Equal(bytes, File.ReadAllBytes(path));
    }

    [Fact]
    public void RecoveryRejectsTheLiveFileAndTruncatedBackupsWithoutChangingAnyPlants()
    {
        var store = new OrchidStore(DatabasePath);
        var original = store.Add("Original");
        var path = DatabasePath + ".truncated";
        store.Backup(path);
        using (var file = File.OpenWrite(path))
            file.SetLength(file.Length / 2);
        var bytes = File.ReadAllBytes(path);
        Assert.Throws<IOException>(() => store.Recover(path, replace: true));
        Assert.Equal(bytes, File.ReadAllBytes(path));
        Assert.Throws<IOException>(() => store.Recover(DatabasePath, replace: true));
        Assert.Empty(_directory.GetDirectories());
        Assert.Equal([original], new OrchidStore(DatabasePath).List());
        Assert.True(store.Rename(original.Id, "Still usable"));
    }

    [Fact]
    public void RecoveryStopsIfTheSafetyBackupWouldNotBeRecoverable()
    {
        var path = Path.Combine(_directory.FullName, "other.db");
        new OrchidStore(path).Add("Vanda");
        var store = new OrchidStore(DatabasePath);
        var original = store.Add("Original");
        ExecuteSql("CREATE VIEW extra AS SELECT name FROM orchids;");
        Assert.Throws<IOException>(() => store.Recover(path, replace: true));
        Assert.Equal([original], store.ListAll());
    }

    [Fact]
    public void RecoveryUpgradesOnlyTheCopyOfAnOriginalNameOnlyCollection()
    {
        ExecuteSql("CREATE TABLE orchids (id INTEGER PRIMARY KEY, name TEXT NOT NULL); INSERT INTO orchids VALUES (5, 'Vanda'), (8, 'Vanda');");
        var path = DatabasePath + ".original";
        File.Move(DatabasePath, path);
        var bytes = File.ReadAllBytes(path);
        new OrchidStore(DatabasePath).Recover(path);
        var reopened = new OrchidStore(DatabasePath);
        Assert.Equal([new Orchid(8, "Vanda"), new Orchid(5, "Vanda")], reopened.List());
        Assert.Equal(9, reopened.Add("New").Id);
        Assert.Equal(bytes, File.ReadAllBytes(path));
    }

    [Theory]
    [InlineData("PRAGMA user_version = 99;")]
    [InlineData("DROP TABLE events;")]
    [InlineData("DROP TABLE orchids; DROP TABLE events; DROP TABLE archives; PRAGMA user_version = 0;")]
    [InlineData("PRAGMA foreign_keys = OFF; UPDATE orchids SET division_id = 42;")]
    [InlineData("UPDATE orchids SET acquisition_date = 'not a date';")]
    [InlineData("UPDATE orchids SET acquisition_date = '9999';")]
    [InlineData("INSERT INTO events VALUES (1, 1, 'Bloom', '2023', '', '', '2023-02');")]
    [InlineData("INSERT INTO events VALUES (1, 1, 'Bloom', '2023', '', '', '2023-02-29T12:00:00.0000000Z');")]
    [InlineData("INSERT INTO events VALUES (1, 1, 'Bloom', '2023', '', '', '2023-02-14T12:00:00.0000000');")]
    [InlineData("DROP TABLE orchids; DROP TABLE events; DROP TABLE archives; PRAGMA user_version = 0; CREATE TABLE orchids(id INTEGER UNIQUE, name TEXT); INSERT INTO orchids VALUES(NULL, 'Missing ID');")]
    [InlineData("ALTER TABLE orchids ADD COLUMN unrelated TEXT;")]
    [InlineData("CREATE TRIGGER unexpected AFTER INSERT ON orchids BEGIN DELETE FROM orchids; END;")]
    public void RecoveryRejectsInvalidCollectionsBeforeImport(string damage)
    {
        new OrchidStore(DatabasePath).Add("Vanda");
        ExecuteSql(damage);
        var path = DatabasePath + ".invalid";
        File.Move(DatabasePath, path);
        var bytes = File.ReadAllBytes(path);
        var store = new OrchidStore(DatabasePath);
        Assert.Throws<IOException>(() => store.Recover(path));
        Assert.Empty(store.ListAll());
        Assert.Equal(bytes, File.ReadAllBytes(path));
    }

    [Theory]
    [InlineData("")]
    [InlineData("-journal")]
    [InlineData("-wal")]
    [InlineData("-shm")]
    public void BackupNeverPublishesOverLiveFilesEvenWithConfirmation(string suffix)
    {
        var store = new OrchidStore(DatabasePath);
        var plant = store.Add("Vanda");
        Assert.Throws<IOException>(() => store.Backup(DatabasePath + suffix, overwrite: true));
        Assert.Equal(plant, Assert.Single(store.List()));
        Assert.Single(_directory.GetFiles());
    }

    [Fact]
    public void BackupOnlyReplacesOnConfirmationAndPreservesPreviousCopyOnFailure()
    {
        var store = new OrchidStore(DatabasePath);
        var path = Path.Combine(_directory.FullName, "backup.db");
        store.Backup(path);
        var plant = store.Add("Vanda");
        Assert.Throws<IOException>(() => store.Backup(path));
        Assert.Empty(new OrchidStore(path).List());
        store.Backup(path, overwrite: true);
        Assert.Equal(plant, Assert.Single(new OrchidStore(path).List()));
        var bytes = File.ReadAllBytes(path);
        File.Move(DatabasePath, DatabasePath + ".offline");
        Assert.Throws<SqliteException>(() => store.Backup(path, overwrite: true));
        Assert.Equal(bytes, File.ReadAllBytes(path));
        Assert.Equal(2, _directory.GetFiles().Length);
    }

    [Fact]
    public void BackupIsAnIndependentVersionedSnapshotIncludingCommittedWalChanges()
    {
        var store = new OrchidStore(DatabasePath);
        var path = Path.Combine(_directory.FullName, "backup.db");
        using var writer = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = DatabasePath, Pooling = false }.ToString());
        writer.Open();
        using var command = writer.CreateCommand();
        command.CommandText = "PRAGMA journal_mode=WAL;";
        Assert.Equal("wal", command.ExecuteScalar());
        var id = store.Add("Vanda").Id;
        store.SaveNotes(id, "Léa");
        store.SaveSeller(id, "Nursery");
        store.SavePurchasePrice(id, 1500);
        store.SaveAcquisitionDate(id, "2023-02-01");
        store.SaveClassification(id, Classification.Hybrid);
        store.SaveEvent(id, new(null, "Division", "2024", "Split"), "Vanda", "Vanda");
        store.Archive(id, "Sold", "2025", "Market");
        var plants = store.ListAll();
        var history = store.History(id);

        store.Backup(path);
        store.Rename(id, "Later");
        using var copy = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        copy.Open();
        using var version = copy.CreateCommand();
        version.CommandText = "PRAGMA user_version;";
        Assert.Equal(CurrentVersion, version.ExecuteScalar());
        var backup = new OrchidStore(path);
        Assert.Equal(plants, backup.ListAll());
        Assert.Equal(history, backup.History(id));
    }

    [Fact]
    public void DivisionUpgradeKeepsVersionSevenPlantsAndEvents()
    {
        ExecuteSql("""
            CREATE TABLE orchids (id INTEGER PRIMARY KEY, name TEXT NOT NULL, notes TEXT DEFAULT '',
                seller TEXT DEFAULT '', purchase_price_cents INTEGER, acquisition_date TEXT, classification INTEGER DEFAULT 0);
            CREATE TABLE events (id INTEGER PRIMARY KEY, orchid_id INTEGER REFERENCES orchids(id), kind TEXT,
                event_date TEXT, note TEXT, fertilizer TEXT);
            CREATE TABLE archives (id INTEGER PRIMARY KEY, orchid_id INTEGER, reason TEXT, event_date TEXT,
                note TEXT, recorded_on TEXT, restored_on TEXT);
            INSERT INTO orchids (id, name) VALUES (5, 'Vanda'), (17, 'Vanda');
            INSERT INTO events VALUES (9, 5, 'Division', '2023', 'Kept none', '');
            PRAGMA user_version = 7;
            """);
        var store = new OrchidStore(DatabasePath);
        Assert.Equal(CurrentVersion, ExecuteSql("PRAGMA user_version;"));
        var added = store.Add("Vanda");
        var reopened = new OrchidStore(DatabasePath);
        Assert.Equal([added, new(17, "Vanda"), new(5, "Vanda")], reopened.List());
        var original = new HistoryEntry(9, "Division", "2023", "Kept none");
        Assert.Equal(original, Assert.Single(reopened.History(5)));
        var edited = original with { Note = "Kept one" };
        Assert.Null(reopened.SaveEvent(17, edited, "Vanda"));
        Assert.Equal(9L, reopened.SaveEvent(5, edited, "Vanda"));
        var final = new OrchidStore(DatabasePath);
        Assert.Equal(edited, Assert.Single(final.History(5)));
        Assert.Equal(new DivisionOrigin(9, 5, "2023"), Assert.Single(final.List(), p => p.Origin is not null).Origin);
    }

    [Fact]
    public void DivisionUpgradeRollsBackOnIndexConflict()
    {
        ExecuteSql("""
            CREATE TABLE orchids (id INTEGER PRIMARY KEY, name TEXT);
            CREATE INDEX division_children ON orchids(name);
            INSERT INTO orchids VALUES (5, 'Vanda');
            PRAGMA user_version = 7;
            """);
        Assert.Throws<SqliteException>(() => new OrchidStore(DatabasePath));
        Assert.Equal(7L, ExecuteSql("PRAGMA user_version;"));
        Assert.Equal(2L, ExecuteSql("SELECT count(*) FROM pragma_table_info('orchids');"));
        Assert.Equal("Vanda", ExecuteSql("SELECT name FROM orchids WHERE id = 5;"));
    }

    [Fact]
    public void AddingHistoryPreservesVersionSixPlantsAndArchiveCycles()
    {
        ExecuteSql("""
            CREATE TABLE orchids (
                id INTEGER PRIMARY KEY, name TEXT NOT NULL, notes TEXT NOT NULL DEFAULT '',
                seller TEXT NOT NULL DEFAULT '', purchase_price_cents INTEGER, acquisition_date TEXT,
                classification INTEGER NOT NULL DEFAULT 0
            );
            CREATE TABLE archives (
                id INTEGER PRIMARY KEY, orchid_id INTEGER NOT NULL REFERENCES orchids(id),
                reason TEXT NOT NULL, event_date TEXT, note TEXT NOT NULL, recorded_on TEXT NOT NULL, restored_on TEXT
            );
            CREATE UNIQUE INDEX current_archive ON archives(orchid_id) WHERE restored_on IS NULL;
            INSERT INTO orchids VALUES (5, 'Vanda', 'Blue pot', 'Maria', 1250, '2022-03', 1),
                                       (17, 'Vanda', '', 'Léa', 0, '2024-02-29', 2);
            INSERT INTO archives VALUES (1, 5, 'Other', NULL, 'Missing', '2023-02-03', '2023-02-05'),
                                        (2, 5, 'Sold', '2024', 'Fair', '2024-06-11', NULL);
            PRAGMA user_version = 6;
            """);

        var store = new OrchidStore(DatabasePath);
        Assert.Equal(CurrentVersion, ExecuteSql("PRAGMA user_version;"));
        var added = store.Add("Vanda");
        Assert.Equal([added, new(17, "Vanda", "", "Léa", 0, "2024-02-29", Classification.Hybrid),
            new(5, "Vanda", "Blue pot", "Maria", 1250, "2022-03", Classification.Species, new("Sold", "2024", "Fair"))],
            new OrchidStore(DatabasePath).ListAll());
        Assert.Equal("2023-02-05", ExecuteSql("SELECT restored_on FROM archives WHERE id = 1;"));
        Assert.Equal(0L, ExecuteSql("SELECT count(*) FROM events;"));
    }

    [Fact]
    public void FailedHistoryUpgradeRollsBackArchiveAndVersion()
    {
        ExecuteSql("""
            CREATE TABLE orchids (id INTEGER PRIMARY KEY, name TEXT, notes TEXT, seller TEXT,
                                  purchase_price_cents INTEGER, acquisition_date TEXT, classification INTEGER);
            INSERT INTO orchids VALUES (5, 'Vanda', '', '', 1250, '2022', 2);
            CREATE TABLE events (original TEXT);
            PRAGMA user_version = 5;
            """);
        Assert.Throws<SqliteException>(() => new OrchidStore(DatabasePath));
        Assert.Equal(5L, ExecuteSql("PRAGMA user_version;"));
        Assert.Equal(0L, ExecuteSql("SELECT count(*) FROM sqlite_schema WHERE name = 'archives';"));
        Assert.Equal(1250L, ExecuteSql("SELECT purchase_price_cents FROM orchids WHERE id = 5;"));
    }

    [Fact]
    public void AddingArchiveKeepsVersionFivePlantsActive()
    {
        ExecuteSql("""
            CREATE TABLE orchids (
                id INTEGER PRIMARY KEY, name TEXT NOT NULL, notes TEXT NOT NULL DEFAULT '',
                seller TEXT NOT NULL DEFAULT '', purchase_price_cents INTEGER, acquisition_date TEXT,
                classification INTEGER NOT NULL DEFAULT 0 CHECK (classification IN (0, 1, 2))
            );
            INSERT INTO orchids VALUES (5, 'Vanda', 'Blue pot', 'Maria', 1250, '2022-03', 1),
                                       (17, 'Vanda', '', 'Léa', 0, '2024-02-29', 2);
            PRAGMA user_version = 5;
            """);

        var store = new OrchidStore(DatabasePath);
        Assert.Equal(CurrentVersion, ExecuteSql("PRAGMA user_version;"));
        var added = store.Add("Vanda");
        Assert.Equal([added, new(17, "Vanda", "", "Léa", 0, "2024-02-29", Classification.Hybrid),
            new(5, "Vanda", "Blue pot", "Maria", 1250, "2022-03", Classification.Species)],
            new OrchidStore(DatabasePath).List());
        Assert.Equal(0L, ExecuteSql("SELECT count(*) FROM archives;"));
    }

    [Fact]
    public void FailedArchiveUpgradeRollsBackClassificationAndVersion()
    {
        ExecuteSql("""
            CREATE TABLE orchids (id INTEGER PRIMARY KEY, name TEXT, notes TEXT, seller TEXT,
                                  purchase_price_cents INTEGER, acquisition_date TEXT);
            INSERT INTO orchids VALUES (5, 'Vanda', '', '', 1250, '2022');
            CREATE TABLE archives (original TEXT);
            PRAGMA user_version = 4;
            """);

        Assert.Throws<SqliteException>(() => new OrchidStore(DatabasePath));
        Assert.Equal(4L, ExecuteSql("PRAGMA user_version;"));
        Assert.Equal(0L, ExecuteSql("SELECT count(*) FROM pragma_table_info('orchids') WHERE name = 'classification';"));
        Assert.Equal("2022", ExecuteSql("SELECT acquisition_date FROM orchids WHERE id = 5;"));
    }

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

    [Theory]
    [InlineData("Sold", null, "")]
    [InlineData("Died", "2024-02-29", "Root rot\nLéa's greenhouse")]
    [InlineData("Given away", "2023-02", "Maria")]
    [InlineData("Other", "2023", "Missing")]
    public void ArchivingMovesOnlyOneDuplicateAcrossReopens(string reason, string? date, string note)
    {
        var store = new OrchidStore(DatabasePath);
        var older = store.Add("Vanda");
        var newer = store.Add("Vanda");
        store.SavePurchasePrice(older.Id, 1250);
        Assert.True(store.Archive(older.Id, reason, date, note));
        Assert.False(store.Archive(older.Id, "Other", null, "Duplicate"));
        Assert.False(store.Archive(-1, reason, date, note));

        var reopened = new OrchidStore(DatabasePath);
        Assert.Equal([newer], reopened.List());
        Assert.Equal([newer, older with { PurchasePriceCents = 1250, Archive = new(reason, date, note) }],
            reopened.ListAll());
    }

    [Theory]
    [InlineData("Sold", "2023-02-29")]
    [InlineData("Died", "9999")]
    [InlineData("", null)]
    public void InvalidArchiveKeepsPlantActive(string reason, string? date)
    {
        var store = new OrchidStore(DatabasePath);
        var plant = store.Add("Vanda");
        Assert.Throws<ArgumentException>(() => store.Archive(plant.Id, reason, date, ""));
        Assert.Equal([plant], new OrchidStore(DatabasePath).ListAll());
    }

    [Fact]
    public void RestoringOncePreservesPlantAndEarlierArchive()
    {
        var store = new OrchidStore(DatabasePath);
        var plant = store.Add("Vanda");
        store.Add("Vanda");
        store.SaveNotes(plant.Id, "Blue pot");
        store.SaveClassification(plant.Id, Classification.Hybrid);
        store.SaveSeller(plant.Id, "Léa");
        store.SavePurchasePrice(plant.Id, 1250);
        store.SaveAcquisitionDate(plant.Id, "2021");
        var original = store.List();
        Assert.True(store.Archive(plant.Id, "Sold", null, "Returned"));
        Assert.True(store.Restore(plant.Id));
        Assert.False(store.Restore(plant.Id));
        var reopened = new OrchidStore(DatabasePath);
        Assert.Equal(original, reopened.List());
        Assert.Equal(original, reopened.ListAll());
        Assert.True(reopened.Archive(plant.Id, "Other", "2024", ""));
        Assert.Equal("Returned", ExecuteSql("SELECT note FROM archives WHERE restored_on IS NOT NULL;"));
        Assert.Equal("Other", new OrchidStore(DatabasePath).ListAll()[1].Archive?.Reason);
    }

    [Fact]
    public void ReopeningShowsBloomOnlyOnSelectedDuplicate()
    {
        var store = new OrchidStore(DatabasePath);
        var plant = store.Add("Vanda");
        var other = store.Add("Vanda");
        const string note = "Léa's first bloom\nTwo flowers";
        var bloom = new HistoryEntry(null, "Bloom", "2024-02-29", note);
        var id = store.SaveEvent(plant.Id, bloom);
        var reopened = new OrchidStore(DatabasePath);
        Assert.NotNull(id);
        Assert.Equal(bloom with { EventId = id }, Assert.Single(reopened.History(plant.Id)));
        Assert.Empty(reopened.History(other.Id));
    }

    [Fact]
    public void CorrectingFertilizingReordersHistoryWithoutChangingOtherEntries()
    {
        var store = new OrchidStore(DatabasePath);
        var plant = store.Add("Vanda");
        var other = store.Add("Vanda");
        HistoryEntry Record(HistoryEntry draft) => draft with { EventId = store.SaveEvent(plant.Id, draft) };
        var bloom = Record(new(null, "Bloom", "2024-02-29", ""));
        var feeding = Record(new(null, "Fertilizing", "2023-10", "Half strength", "Léa's 20-20-20"));
        var note = Record(new(null, "General note", null, "New root"));
        var repot = Record(new(null, "Repotting", "2024", ""));
        var division = Record(new(null, "Division", "2024-02", ""));
        Assert.Equal([bloom, division, repot, feeding, note], new OrchidStore(DatabasePath).History(plant.Id));

        var corrected = feeding with { Date = "2024-03", Fertilizer = "10-10-10", Note = "" };
        Assert.Null(store.SaveEvent(other.Id, corrected));
        Assert.Null(store.SaveEvent(plant.Id, corrected with { EventId = -1 }));
        Assert.Null(store.SaveEvent(-1, note with { EventId = null }));
        Assert.Equal(feeding.EventId, store.SaveEvent(plant.Id, corrected));
        var reopened = new OrchidStore(DatabasePath);
        Assert.Equal([corrected, bloom, division, repot, note], reopened.History(plant.Id));
        Assert.Empty(reopened.History(other.Id));
    }

    [Theory]
    [InlineData("Bloom", "2023-02-29", "")]
    [InlineData("Division", "9999", "")]
    [InlineData("Repotting", "9999-12", "")]
    [InlineData("Fertilizing", "9999-12-31", "Feed")]
    [InlineData("Restored", null, "")]
    [InlineData("General note", null, "Feed")]
    public void InvalidEventCannotAddOrReplaceHistory(string kind, string? date, string fertilizer)
    {
        var store = new OrchidStore(DatabasePath);
        var plant = store.Add("Vanda");
        var id = store.SaveEvent(plant.Id, new(null, "Bloom", null, "First"));
        var draft = new HistoryEntry(null, kind, date, "New", fertilizer);
        Assert.Throws<ArgumentException>(() => store.SaveEvent(plant.Id, draft));
        Assert.Throws<ArgumentException>(() => store.SaveEvent(plant.Id, draft with { EventId = id }));
        Assert.Equal(new HistoryEntry(id, "Bloom", null, "First"), Assert.Single(store.History(plant.Id)));
    }

    [Fact]
    public void HistoryIncludesEachArchiveAndRestorationOnceAcrossSqliteBackupAndRecovery()
    {
        var store = new OrchidStore(DatabasePath);
        var plant = store.Add("Vanda");
        var other = store.Add("Vanda");
        var bloom = new HistoryEntry(null, "Bloom", "2022", "Léa");
        var id = store.SaveEvent(plant.Id, bloom);
        store.Archive(plant.Id, "Sold", null, "Returned");
        var archive = new HistoryEntry(null, "Archived: Sold", null, "Returned");
        Assert.Equal([bloom with { EventId = id }, archive], store.History(plant.Id));
        var today = DateOnly.FromDateTime(DateTime.Today).ToString("O", CultureInfo.InvariantCulture);
        store.Restore(plant.Id);
        store.Archive(plant.Id, "Other", "2024-01", "Missing");
        store.Restore(plant.Id);
        var restored = new HistoryEntry(null, "Restored", today, "");
        HistoryEntry[] expected = [restored, restored, new(null, "Archived: Other", "2024-01", "Missing"),
            bloom with { EventId = id }, archive];
        Assert.Equal(expected, new OrchidStore(DatabasePath).History(plant.Id));

        var backup = Path.Combine(_directory.FullName, "backup.db");
        var recovered = Path.Combine(_directory.FullName, "recovered.db");
        CopyDatabase(DatabasePath, backup);
        store.SaveEvent(plant.Id, new(null, "Repotting", null, "After backup"));
        CopyDatabase(backup, recovered);
        var reopened = new OrchidStore(recovered);
        Assert.Equal([other, plant], reopened.List());
        Assert.Equal(expected, reopened.History(plant.Id));
        Assert.Empty(reopened.History(other.Id));
    }

    private static void CopyDatabase(string from, string to)
    {
        using var source = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = from, Pooling = false }.ToString());
        using var destination = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = to, Pooling = false }.ToString());
        source.Open();
        source.BackupDatabase(destination);
    }

    [Fact]
    public void DivisionChildrenShareOneEventAcrossGenerationsAndRecovery()
    {
        var store = new OrchidStore(DatabasePath);
        var mother = store.Add("Vanda");
        var other = store.Add("Vanda");
        store.SavePurchasePrice(mother.Id, 1250);
        var bloom = store.SaveEvent(mother.Id, new(null, "Bloom", "2020", "First"));
        var division = new HistoryEntry(null, "Division", "2022", "Split");
        var id = store.SaveEvent(mother.Id, division, "Vanda", " Vanda Blue ");
        var plants = new OrchidStore(DatabasePath).List();
        Assert.Equal(4, plants.Count);
        Assert.Equal(4, plants.Select(p => p.Id).Distinct().Count());
        Assert.Equal(other, plants[2]);
        Assert.Equal(mother with { PurchasePriceCents = 1250 }, plants[3]);
        Assert.Empty(store.History(other.Id));
        var origin = new DivisionOrigin(id!.Value, mother.Id, "2022");
        Assert.Equal(new Orchid(plants[0].Id, "Vanda Blue", Origin: origin), plants[0]);
        Assert.Equal(new Orchid(plants[1].Id, "Vanda", Origin: origin), plants[1]);
        Assert.Empty(store.History(plants[1].Id));
        var corrected = division with { EventId = id, Date = "2022-05" };
        Assert.Equal(id, store.SaveEvent(mother.Id, corrected, "Later"));
        Assert.Null(store.SaveEvent(mother.Id, corrected with { Kind = "Bloom" }));
        var child = plants[0];
        var childBloom = store.SaveEvent(child.Id, new(null, "Bloom", "2023", "Blue"));
        var next = store.SaveEvent(child.Id, new(null, "Division", null, ""), "Third generation");
        store.Rename(mother.Id, "Mother");
        store.Archive(child.Id, "Sold", "2024", "");
        var backup = Path.Combine(_directory.FullName, "backup.db");
        var recovered = Path.Combine(_directory.FullName, "recovered.db");
        CopyDatabase(DatabasePath, backup);
        CopyDatabase(backup, recovered);
        var restored = new OrchidStore(recovered);
        var all = restored.ListAll();
        Assert.Equal(6, all.Count);
        Assert.Equal(new DivisionOrigin(next!.Value, child.Id, null), all[0].Origin);
        Assert.All(all.Skip(1).Take(3), p => Assert.Equal(origin with { Date = "2022-05" }, p.Origin));
        Assert.Equal("Mother", all[^1].Name);
        Assert.NotNull(all[2].Archive);
        Assert.Equal([corrected, new(bloom, "Bloom", "2020", "First")], restored.History(mother.Id));
        Assert.Contains(new HistoryEntry(childBloom, "Bloom", "2023", "Blue"), restored.History(child.Id));
        Assert.Empty(restored.History(plants[1].Id));
    }

    [Fact]
    public void DivisionChildrenRollbackIfSecondInsertFails()
    {
        var store = new OrchidStore(DatabasePath);
        var mother = store.Add("Vanda");
        ExecuteSql("""
            CREATE TRIGGER reject_child BEFORE INSERT ON orchids WHEN NEW.name = 'Second'
            BEGIN SELECT RAISE(ABORT, 'Failed'); END;
            """);
        var draft = new HistoryEntry(null, "Division", null, "");
        Assert.Throws<SqliteException>(() => store.SaveEvent(mother.Id, draft, "First", "Second"));
        Assert.Empty(store.History(mother.Id));
        Assert.Equal(mother, Assert.Single(store.List()));
        Assert.Throws<ArgumentException>(() => store.SaveEvent(mother.Id, draft with { Kind = "Bloom" }, "First"));
        Assert.Throws<ArgumentException>(() => store.SaveEvent(mother.Id, draft, "First", " "));
        Assert.Empty(store.History(mother.Id));

        var original = draft with { EventId = store.SaveEvent(mother.Id, draft) };
        Assert.Throws<SqliteException>(() => store.SaveEvent(mother.Id, original with { Date = "2022" }, "First", "Second"));
        var reopened = new OrchidStore(DatabasePath);
        Assert.Equal(original, Assert.Single(reopened.History(mother.Id)));
        Assert.Equal(mother, Assert.Single(reopened.List()));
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
