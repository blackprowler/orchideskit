using Microsoft.Data.Sqlite;
using Xunit;

namespace Orchideskit.Tests.Specs.Persistence;

public sealed class BackupRecoveryEdgeCaseSpecs : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("orchideskit-backup-");
    private string DatabasePath => Path.Combine(_directory.FullName, "collection.db");

    [Fact]
    public void RecoverRejectsMissingZeroByteAndNonSqliteFilesWithoutTouchingCollection()
    {
        var store = new OrchidStore(DatabasePath);
        var original = store.Add("Vanda Original");

        var missing = Path.Combine(_directory.FullName, "missing.db");
        var empty = Path.Combine(_directory.FullName, "empty.db");
        var binary = Path.Combine(_directory.FullName, "garbage.db");
        File.WriteAllBytes(empty, []);
        File.WriteAllBytes(binary, [0x00, 0xFF, 0x13, 0x37, 0xDE, 0xAD, 0xBE, 0xEF]);

        foreach (var candidate in new[] { missing, empty, binary })
            Assert.Throws<IOException>(() => store.Recover(candidate, replace: true));

        Assert.Equal([original], new OrchidStore(DatabasePath).ListAll());
        Assert.Empty(_directory.GetDirectories());
    }

    [Fact]
    public void RecoverReplacesEntireCollectionEvenWhenPlantIdsRepeatWithDifferentHistory()
    {
        var live = new OrchidStore(DatabasePath);
        var liveFirst = live.Add("Live Plant A");
        var liveSecond = live.Add("Live Plant B");
        live.SaveNotes(liveFirst.Id, "Live note");
        live.SaveEvent(liveFirst.Id, new(null, "Bloom", "2024", "Live bloom"));

        var backupSourcePath = Path.Combine(_directory.FullName, "other.db");
        var other = new OrchidStore(backupSourcePath);
        var backupFirst = other.Add("Backup Plant X");
        var backupSecond = other.Add("Backup Plant Y");
        Assert.Equal(liveFirst.Id, backupFirst.Id);
        Assert.Equal(liveSecond.Id, backupSecond.Id);
        other.SaveNotes(backupFirst.Id, "Backup note");
        other.SaveEvent(backupSecond.Id, new(null, "Repotting", "2023-05", "Fresh moss"));
        other.Archive(backupFirst.Id, "Given away", "2024-01", "Friend");

        var backupFile = Path.Combine(_directory.FullName, "backup.db");
        other.Backup(backupFile);

        var (plants, safetyPath) = live.Recover(backupFile, replace: true);
        Assert.NotNull(safetyPath);
        Assert.True(File.Exists(safetyPath));
        Assert.Equal(other.ListAll(), plants);

        var reopened = new OrchidStore(DatabasePath);
        Assert.Equal(other.ListAll(), reopened.ListAll());
        Assert.Equal(other.History(backupFirst.Id), reopened.History(backupFirst.Id));
        Assert.Equal(other.History(backupSecond.Id), reopened.History(backupSecond.Id));

        // Undo using the generated safety backup restores the original live collection cleanly.
        var (undone, _) = reopened.Recover(safetyPath, replace: true);
        Assert.Equal([liveSecond, liveFirst with { Notes = "Live note" }], undone);
        Assert.Equal("Live bloom", Assert.Single(reopened.History(liveFirst.Id)).Note);
    }

    [Theory]
    [InlineData("INSERT INTO events (id, orchid_id, kind, event_date, note, fertilizer, recorded_at) VALUES (1, 1, 'Bloom', '2024', '', '', NULL); UPDATE orchids SET division_id = 1 WHERE id = 2;")]
    [InlineData("INSERT INTO events (id, orchid_id, kind, event_date, note, fertilizer, recorded_at) VALUES (1, 2, 'Division', '2024', '', '', NULL); UPDATE orchids SET division_id = 1 WHERE id = 1;")]
    [InlineData("PRAGMA foreign_keys = OFF; INSERT INTO events (id, orchid_id, kind, event_date, note, fertilizer, recorded_at) VALUES (1, 999, 'Bloom', '2024', '', '', NULL);")]
    public void RecoverRejectsBrokenDivisionTargetsSelfCyclesAndOrphanEvents(string tamperSql)
    {
        var badPath = Path.Combine(_directory.FullName, "bad.db");
        var badStore = new OrchidStore(badPath);
        badStore.Add("Mother");
        badStore.Add("Child");
        ExecuteSql(badPath, tamperSql);

        var live = new OrchidStore(DatabasePath);
        var original = live.Add("Safe Plant");

        Assert.Throws<IOException>(() => live.Recover(badPath, replace: true));
        Assert.Equal([original], new OrchidStore(DatabasePath).ListAll());
    }

    [Theory]
    [InlineData("-wal")]
    [InlineData("-shm")]
    [InlineData("-journal")]
    public void BackupRejectsDestinationWithExistingSqliteJournalSidecar(string suffix)
    {
        var store = new OrchidStore(DatabasePath);
        store.Add("Vanda");
        var destination = Path.Combine(_directory.FullName, "other-collection.db");
        File.WriteAllText(destination + suffix, "active journal");

        Assert.Throws<IOException>(() => store.Backup(destination, overwrite: true));
        Assert.False(File.Exists(destination));
    }

    [Fact]
    public void BackupRefusesToOverwriteActiveCollectionFileEvenWithOverwriteFlag()
    {
        var store = new OrchidStore(DatabasePath);
        var plant = store.Add("Vanda");

        Assert.Throws<IOException>(() => store.Backup(DatabasePath, overwrite: true));
        Assert.Equal([plant], new OrchidStore(DatabasePath).ListAll());
    }

    private static void ExecuteSql(string databasePath, string sql)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Pooling = false
        }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    public void Dispose() => _directory.Delete(recursive: true);
}
