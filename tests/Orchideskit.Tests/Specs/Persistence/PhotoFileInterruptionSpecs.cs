using Microsoft.Data.Sqlite;
using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;

namespace Orchideskit.Tests.Specs.Persistence;

public sealed class PhotoFileInterruptionSpecs
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReopenReconcilesTheRealStagedFilesAgainstEitherSideOfTheCommitAndOnlyDiscardsAbandonedKeys(
        bool committed)
    {
        using var diary = new PhotoFileData();
        var old = diary.Download("first.jpg", Camera());
        var id = Assert.Single(diary.Store.Import(5, null, [(old, "2024", "Keep")]));
        Sql(diary.Database, "UPDATE photos SET quarter_turns = 1;");
        AssertPicture(diary.Store.Preview(id), 64, 96, "BRYG");
        var previous = Assert.Single(diary.Rows());
        var unrelated = CopyUnrelatedOriginal(diary, old);
        var before = await File.ReadAllBytesAsync(diary.Database);
        var a = diary.Download("a.jpg", Camera(3));
        var b = diary.Download("b.png", Picture());
        var staged = await CaptureBeforeCommit(diary, a, b);
        var accepted = diary.Rows();
        Assert.Equal(["Keep", "A", "B"], accepted.Select(row => row.Caption));
        RestoreFiles(diary, staged);
        if (!committed)
            await File.WriteAllBytesAsync(diary.Database, before);

        var reopened = new OrchidStore(diary.Database);
        Assert.Equal(committed ? accepted : [previous], diary.Rows());
        Assert.Equal(committed ? 4 : 2, Files(diary.Originals).Length);
        Assert.Equal(Camera(), await File.ReadAllBytesAsync(unrelated));
        Assert.Equal(Camera(3), await File.ReadAllBytesAsync(a));
        Assert.Equal(Picture(), await File.ReadAllBytesAsync(b));
        if (!committed)
            reopened.Import(5, 40, [(a, null, "A"), (b, null, "B")]);

        var latest = new OrchidStore(diary.Database);
        var rows = diary.Rows();
        Assert.Equal(["Keep", "A", "B"], rows.Select(row => row.Caption));
        Assert.Equal(previous, rows[0]);
        AssertPicture(latest.Preview(id), 64, 96, "BRYG");
        Assert.Equal(Camera(3), await File.ReadAllBytesAsync(latest.Original(rows[1].Id)));
        AssertPicture(latest.Preview(rows[1].Id), 96, 64, "YBGR");
        diary.AssertCopies(latest, rows[2], Picture());
        Assert.Equal(4, Files(diary.Originals).Length);
        Assert.Equal(3, Files(diary.Optimized).Length);
        Assert.Equal(7, Files(diary.Root).Length);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("zero bytes")]
    [InlineData("empty collection")]
    [InlineData("damaged")]
    public async Task WithoutAValidCollectionReopeningTwiceDoesNotAuthorizeRemovingStagedOriginals(string state)
    {
        using var diary = new PhotoFileData();
        var a = diary.Download("a.jpg", Camera(3));
        var b = diary.Download("b.png", Picture());
        var staged = await CaptureBeforeCommit(diary, a, b);
        RestoreFiles(diary, staged);
        DamageDatabase(diary, state);

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var error = Record.Exception(() => new OrchidStore(diary.Database));
            Assert.True(error is null or IOException or SqliteException, error?.Message);
            foreach (var file in staged)
                Assert.Equal(file.Bytes, await File.ReadAllBytesAsync(file.Path));
        }
    }

    [Fact]
    public async Task RecoveryWaitsForTheStagedImportAndTheSafetyCopyRestoresBothOriginals()
    {
        using var diary = new PhotoFileData();
        var replacement = new OrchidStore(diary.Backup).Add("Replacement");
        var a = diary.Download("a.jpg", Camera(3));
        var b = diary.Download("b.png", Picture());
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<string?>? recovery = null;
        var plants = diary.Store.ListAll();
        await CaptureBeforeCommit(diary, a, b, () =>
        {
            recovery = Task.Run(() =>
            {
                started.SetResult();
                return diary.Store.Recover(diary.Backup, replace: true).SafetyPath;
            });
            return started.Task;
        });
        Assert.NotNull(recovery);
        var safety = await recovery;
        Assert.NotNull(safety);
        var reopened = new OrchidStore(diary.Database);
        Assert.Equal([replacement], reopened.ListAll());
        Assert.Empty(diary.Rows());
        reopened.Recover(safety, replace: true);
        Assert.Equal(plants, reopened.ListAll());
        var restored = diary.Rows();
        Assert.Equal(["A", "B"], restored.Select(row => row.Caption));
        Assert.Equal(2, Files(diary.Originals).Length);
        Assert.Equal(Camera(3), await File.ReadAllBytesAsync(reopened.Original(restored[0].Id)));
        AssertPicture(reopened.Preview(restored[0].Id), 96, 64, "YBGR");
        diary.AssertCopies(reopened, restored[1], Picture());
    }

    private sealed record SavedFile(string Path, byte[] Bytes);

    private static string CopyUnrelatedOriginal(PhotoFileData diary, string source)
    {
        // An equally plausible generated name is not proof this operation owns the file.
        var other = new OrchidStore(Path.Combine(diary.Folder, "other.db"));
        var plant = other.Add("Other");
        var id = Assert.Single(other.Import(plant.Id, null, [(source, null, "Separate")]));
        var original = other.Original(id);
        var unrelated = Path.Combine(diary.Originals, Path.GetFileName(original));
        File.Copy(original, unrelated);
        return unrelated;
    }

    // A real SQLite reader allows inserts but prevents the writer from finishing COMMIT.
    // Preserve the application's own pending operation and staged files, without encoding
    // the journal format here or relying on a randomly timed process kill.
    private static async Task<SavedFile[]> CaptureBeforeCommit(PhotoFileData diary, string a, string b,
        Func<Task>? whileStaged = null)
    {
        var expected = Files(diary.Originals).Length + 2;
        using var reader = Connection(diary.Database);
        await reader.OpenAsync();
        using var transaction = reader.BeginTransaction(deferred: true);
        using var command = reader.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT count(*) FROM photos;";
        await command.ExecuteScalarAsync();
        var saving = Task.Run(() => diary.Store.Import(5, 40, [(a, null, "A"), (b, null, "B")]));
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            while (!saving.IsCompleted && (!File.Exists(diary.Database + "-journal") ||
                Files(diary.Originals).Length < expected))
                await Task.Delay(10, timeout.Token);

            if (saving.IsCompleted)
                await saving;
            Assert.False(saving.IsCompleted, "The import must stage originals before committing its rows.");
            var snapshot = Files(diary.Root).Select(file => new SavedFile(file, File.ReadAllBytes(file))).ToArray();
            Assert.Contains(snapshot, file => file.Bytes.SequenceEqual(Camera(3)));
            Assert.Contains(snapshot, file => file.Bytes.SequenceEqual(Picture()));
            if (whileStaged is not null)
                await whileStaged();
            return snapshot;
        }
        finally
        {
            await transaction.RollbackAsync();
            await saving;
        }
    }

    private static void RestoreFiles(PhotoFileData diary, SavedFile[] staged)
    {
        Directory.Delete(diary.Root, recursive: true);
        foreach (var file in staged)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file.Path)!);
            File.WriteAllBytes(file.Path, file.Bytes);
        }
    }

    private static void DamageDatabase(PhotoFileData diary, string state)
    {
        File.Delete(diary.Database);
        switch (state)
        {
            case "missing":
                break;
            case "zero bytes":
                File.WriteAllBytes(diary.Database, []);
                break;
            case "empty collection":
                _ = new OrchidStore(diary.Backup);
                File.Copy(diary.Backup, diary.Database);
                break;
            case "damaged":
                File.WriteAllText(diary.Database, "damaged database");
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(state));
        }
    }
}
