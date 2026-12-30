using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoStorageData;

namespace Orchideskit.Tests.Specs.Persistence;

public sealed class PhotoStorageBackupSpecs : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("orchideskit-photo-backup-");
    private string Database => Path.Combine(_directory.FullName, "collection.db");
    private string Backup => Path.Combine(_directory.FullName, "backup.db");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LegacyAndCurrentPhotoFreeBackupsRecoverWithoutChangingTheSourceAndSafetyCopyUndoesReplacement(bool legacy)
    {
        var source = Path.Combine(_directory.FullName, "source.db");
        CreateVersionTwelve(source);
        var events = ReadEvents(source);
        if (legacy)
            File.Copy(source, Backup);
        else
            new OrchidStore(source).Backup(Backup);
        var original = File.ReadAllBytes(Backup);
        var live = new OrchidStore(Database);
        Sql(Database, "INSERT INTO orchids (id, name) VALUES (17, 'Previous');");
        Assert.True(live.Archive(17, "Other", "2024", "Keep for undo"));
        Assert.NotNull(live.SaveEvent(17, new(null, "Bloom", null, "Before recovery")));
        var previousPlants = live.ListAll();
        var previousEvents = ReadEvents(Database);

        Assert.Throws<IOException>(() => live.Recover(Backup));
        Assert.Equal(previousPlants, live.ListAll());
        var (plants, safety) = live.Recover(Backup, replace: true);
        Assert.NotNull(safety);
        Assert.Equal(original, File.ReadAllBytes(Backup));
        Assert.Equal(legacy ? 12L : 13L, Sql(Backup, "PRAGMA user_version;"));
        Assert.Equal(live.ListAll(), plants);
        AssertPreserved(Database, events);
        var saved = Harness.PortableBackupDriver.ExtractDatabase(safety);
        AssertEmptyAlbums(saved);
        Assert.Equal(previousEvents, ReadEvents(saved));

        var undo = File.ReadAllBytes(safety);
        new OrchidStore(Database).Recover(safety, replace: true);
        Assert.Equal(previousPlants, new OrchidStore(Database).ListAll());
        Assert.Equal(previousEvents, ReadEvents(Database));
        AssertEmptyAlbums(Database);
        Assert.Equal(undo, File.ReadAllBytes(safety));
        Assert.Equal(original, File.ReadAllBytes(Backup));
    }

    [Fact]
    public void ANewerVersionCannotOpenOrReplacePlantsEvenWithTheSameTablesAsAValidBackup()
    {
        var source = new OrchidStore(Backup);
        var plant = source.Add("Saved");
        var newer = Backup + ".newer";
        source.Backup(newer);
        Sql(newer, "PRAGMA user_version = 14;");
        var original = File.ReadAllBytes(newer);
        Assert.Throws<IOException>(() => new OrchidStore(newer));
        Assert.Equal(original, File.ReadAllBytes(newer));

        var live = new OrchidStore(Database);
        live.Add("Keep");
        AssertRejectedBeforeReplacement(live, newer);
        live.Recover(Backup, replace: true);
        Assert.Equal(plant, Assert.Single(live.ListAll()));
        AssertEmptyAlbums(Database);
    }

    [Theory]
    [InlineData("DROP TABLE photos;")]
    [InlineData("ALTER TABLE photos ADD COLUMN unexpected TEXT;")]
    [InlineData("ALTER TABLE photos RENAME COLUMN file_key TO missing_key;")]
    [InlineData("CREATE TABLE unrelated (id INTEGER PRIMARY KEY);")]
    [InlineData("CREATE VIEW unexpected AS SELECT * FROM photos;")]
    [InlineData("CREATE TRIGGER unexpected AFTER INSERT ON photos BEGIN DELETE FROM photos; END;")]
    public void AnEmptyAlbumDoesNotExcuseAnInvalidBackupSchema(string change)
    {
        var saved = new OrchidStore(Backup);
        saved.Add("Saved");
        AssertPhotoStorage(Backup);
        Sql(Backup, change);
        var live = new OrchidStore(Database);
        live.Add("Keep");
        AssertRejectedBeforeReplacement(live, Backup);
    }

    [Fact]
    public void ABareDatabaseWithPhotoRowsCannotPassAsAPhotoFreeBackup()
    {
        var saved = new OrchidStore(Backup);
        saved.Add("Saved");
        AddPhotoWithoutOriginal(Backup);
        var live = new OrchidStore(Database);
        live.Add("Keep");
        AssertRejectedBeforeReplacement(live, Backup);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MissingLiveOriginalCannotProduceACompleteBackupOrAllowReplacementWithoutVerifiedUndo(bool recover)
    {
        new OrchidStore(Backup).Add("Saved");
        var original = File.ReadAllBytes(Backup);
        var live = new OrchidStore(Database);
        var keep = live.Add("Keep");
        AddPhotoWithoutOriginal(Database);
        var before = File.ReadAllBytes(Database);

        if (recover)
            Assert.Throws<IOException>(() => live.Recover(Backup, replace: true));
        else
            Assert.Throws<IOException>(() => live.Backup(Backup, overwrite: true));
        Assert.Equal(original, File.ReadAllBytes(Backup));
        Assert.Equal(before, File.ReadAllBytes(Database));
        Assert.Equal(keep, Assert.Single(new OrchidStore(Database).ListAll()));
        Assert.Equal("Keep me", Sql(Database, "SELECT caption FROM photos WHERE main_for = 1;"));
    }

    private static void AddPhotoWithoutOriginal(string path)
    {
        AssertPhotoStorage(path);
        AssertEmptyAlbums(path);
        Sql(path, """
            INSERT INTO photos (orchid_id, main_for, caption, file_key, sha256)
            VALUES (1, 1, 'Keep me', randomblob(16), randomblob(32));
            """);
    }

    private void AssertRejectedBeforeReplacement(OrchidStore live, string source)
    {
        var original = File.ReadAllBytes(source);
        var before = File.ReadAllBytes(Database);
        Assert.Throws<IOException>(() => live.Recover(source, replace: true));
        Assert.Equal(original, File.ReadAllBytes(source));
        Assert.Equal(before, File.ReadAllBytes(Database));
        Assert.False(Directory.Exists(Path.Combine(_directory.FullName, "Recovery backups")));
    }

    public void Dispose() => _directory.Delete(recursive: true);
}
