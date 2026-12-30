using Microsoft.Data.Sqlite;
using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableBackupData;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;

namespace Orchideskit.Tests.Specs.Persistence;

public sealed class PortableRecoveryInterruptionSpecs
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RestartOnEitherSideOfCommitKeepsOnlyTheRightOriginalsAndLeavesTheSiblingAndUndoIntact(
        bool committed)
    {
        using var live = new PhotoFileData();
        AddPictures(live);
        SeedWindow(live.Backup);
        var source = Destination(live.Database);
        var other = new OrchidStore(live.Backup);
        Assert.True(other.Rename(5, "Sibling"));
        var incoming = new RecoveryDiary(live.Backup);
        other.SavePortable(source);
        var sibling = LiveFiles(live.Backup);
        var zip = await File.ReadAllBytesAsync(source);
        var previous = new DiarySnapshot(live.Database);
        var unrelated = Path.Combine(live.Originals, incoming.SourceKeys[0]);
        await File.WriteAllBytesAsync(unrelated, Camera(3));
        var abandoned = Path.Combine(Path.GetDirectoryName(source)!, $".orchideskit-{Guid.NewGuid():N}.part");
        await File.WriteAllBytesAsync(abandoned, zip);
        var before = LiveFiles(live.Database);
        var oldDatabase = await File.ReadAllBytesAsync(live.Database);
        var (staged, safety) = await CaptureBeforeCommit(live, source, incoming.SourceKeys.Length);
        previous.AssertPackage(safety);

        RestoreFiles(live.Root, staged);
        if (!committed)
            await File.WriteAllBytesAsync(live.Database, oldDatabase);
        var reopened = new OrchidStore(live.Database);
        if (!committed)
        {
            Assert.Equal(before, LiveFiles(live.Database));
            reopened.Recover(source, replace: true);
        }

        incoming.AssertRecovered(live.Database);
        AssertNoDebris(live.Database, unrelated);
        Assert.Equal(Camera(3), await File.ReadAllBytesAsync(unrelated));
        Assert.Equal(sibling, LiveFiles(live.Backup));
        Assert.Equal(zip, await File.ReadAllBytesAsync(source));
        Assert.Equal(zip, await File.ReadAllBytesAsync(abandoned));
        previous.AssertPackage(safety);
    }

    // A real deferred SQLite reader lets the writer stage and update but holds COMMIT.
    // Capture the application's files and operation record without assuming a journal format.
    private static async Task<((string Name, byte[] Bytes)[] Files, string Safety)> CaptureBeforeCommit(
        PhotoFileData live, string source, int added)
    {
        var previous = Files(live.Originals);
        using var reader = Connection(live.Database);
        await reader.OpenAsync();
        using var transaction = reader.BeginTransaction(deferred: true);
        using var command = reader.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT count(*) FROM photos;";
        await command.ExecuteScalarAsync();
        var replacing = Task.Run(() => live.Store.Recover(source, replace: true));
        (string Name, byte[] Bytes)[] snapshot;
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            while (!replacing.IsCompleted && (!File.Exists(live.Database + "-journal") ||
                Files(live.Originals).Length < previous.Length + added))
                await Task.Delay(10, timeout.Token);

            if (replacing.IsCompleted)
                await replacing;
            Assert.False(replacing.IsCompleted, "All originals must exist before committing the replacement.");
            Assert.All(previous, file => Assert.True(File.Exists(file)));
            Assert.NotEmpty(Files(Path.Combine(live.Root, "Staging")));
            snapshot = Files(live.Root).Select(file => (file, File.ReadAllBytes(file))).ToArray();
        }
        finally
        {
            await transaction.RollbackAsync();
            await replacing;
        }
        return (snapshot, Assert.IsType<string>((await replacing).SafetyPath));
    }

    private static void RestoreFiles(string root, (string Name, byte[] Bytes)[] files)
    {
        Directory.Delete(root, recursive: true);
        foreach (var (name, bytes) in files)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(name)!);
            File.WriteAllBytes(name, bytes);
        }
    }

    [Theory]
    [InlineData("incomplete safety")]
    [InlineData("disk full during safety")]
    [InlineData("disk full after staging")]
    public void FailedVerificationOrASimulatedFullDiskRollsBackAndRetryReplacesOnce(string failure)
    {
        using var live = new PhotoFileData();
        AddPictures(live);
        var (source, incoming) = Incoming(live.Database);
        var archive = File.ReadAllBytes(source);
        var previous = new DiarySnapshot(live.Database);
        var earlier = Path.Combine(Directory.CreateDirectory(RecoveryFolder(live.Database)).FullName, "Earlier.zip");
        live.Store.SavePortable(earlier);
        var before = LiveFiles(live.Database);
        var originalCount = Files(live.Originals).Length;
        var reached = false;
        void CheckSafety(string path)
        {
            previous.AssertPackage(path);
            if (failure == "disk full after staging")
                return;
            reached = true;
            if (failure == "incomplete safety")
                RemoveOriginal(path);
            else
                throw DiskFull();
        }

        void CheckStaging()
        {
            Assert.Equal("disk full after staging", failure);
            Assert.Equal(originalCount + incoming.SourceKeys.Length, Files(live.Originals).Length);
            reached = true;
            throw DiskFull();
        }

        Assert.ThrowsAny<IOException>(() => live.Store.RecoverObserved(source, CheckSafety, CheckStaging));
        Assert.True(reached);
        var reopened = new OrchidStore(live.Database);
        Assert.Equal(before, LiveFiles(live.Database));
        Assert.Equal(archive, File.ReadAllBytes(source));
        Assert.True(File.Exists(earlier));
        Assert.All(Files(RecoveryFolder(live.Database)), path => previous.AssertPackage(path));
        var (_, safety) = reopened.Recover(source, replace: true);
        Assert.NotNull(safety);
        previous.AssertPackage(safety);
        incoming.AssertRecovered(live.Database);
        AssertNoDebris(live.Database);
        previous.AssertPackage(earlier);
    }

    private static IOException DiskFull() => new("No space left on device.", unchecked((int)0x80070070));

    [Fact]
    public void AnInsertFailureAfterSafetyRollsBackTheDatabaseAndTheStagedOriginalsTogether()
    {
        using var live = new PhotoFileData();
        AddPictures(live);
        var (source, incoming) = Incoming(live.Database);
        // Two incoming photos share event 40. The old collection has one per event.
        Sql(live.Database, "CREATE UNIQUE INDEX interrupt_second_photo ON photos(event_id);");
        var previous = new DiarySnapshot(live.Database);
        var before = LiveFiles(live.Database);

        var failure = Record.Exception(() => live.Store.Recover(source, replace: true));

        Assert.NotNull(failure);
        Assert.Equal(19, Assert.IsType<SqliteException>(failure.GetBaseException()).SqliteErrorCode);
        var reopened = new OrchidStore(live.Database);
        Assert.Equal(before, LiveFiles(live.Database));
        var safety = Assert.Single(Files(RecoveryFolder(live.Database)));
        previous.AssertPackage(safety);
        Sql(live.Database, "DROP INDEX interrupt_second_photo;");
        reopened.Recover(source, replace: true);
        incoming.AssertRecovered(live.Database);
        AssertNoDebris(live.Database);
        previous.AssertPackage(safety);
    }
}
