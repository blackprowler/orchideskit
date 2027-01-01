using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventPhotoCorrectionData;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;

namespace Orchideskit.Tests.Specs.Persistence;

public sealed class EventPhotoCorrectionInterruptionSpecs
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task RestartKeepsOneCompleteVersionAndOnlyARolledBackChangeNeedsRetry(bool replace, bool committed)
    {
        using var diary = new PhotoFileData();
        var target = SeedTarget(diary);
        var incoming = ReviewChange(diary, replace);
        var unrelated = Path.Combine(diary.Originals, Guid.NewGuid().ToString("N"));
        File.Copy(diary.Store.Original(target.Id), unrelated);
        var records = ReadEvents(diary.Database);
        var before = diary.Rows();
        var files = ManagedFiles(diary.Database);
        var database = await File.ReadAllBytesAsync(diary.Database);
        var interrupted = await CaptureChange(diary, replace, () => diary.Store.ChangePicture(5, target, incoming));
        var saved = diary.Rows();
        Assert.Contains(interrupted, item => item.Path == Path.Combine(diary.Originals, target.Key) &&
            item.Bytes.SequenceEqual(Camera()));
        Assert.Contains(interrupted, item => item.Path == Path.Combine(diary.Optimized, target.Key + ".jpg"));
        if (replace)
            Assert.Contains(interrupted, item => item.Path == Path.Combine(diary.Originals, saved[1].Key) &&
                item.Bytes.SequenceEqual(Camera(3)));

        // Replay the real pending operation against each possible SQLite outcome.
        foreach (var path in Files(diary.Root).Except(interrupted.Select(item => item.Path), StringComparer.Ordinal))
            File.Delete(path);
        foreach (var (path, bytes) in interrupted)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllBytesAsync(path, bytes);
        }
        if (!committed)
            await File.WriteAllBytesAsync(diary.Database, database);

        var reopened = new OrchidStore(diary.Database);
        Assert.Equal(committed ? saved : before, diary.Rows());
        if (!committed)
        {
            Assert.Equal(files, ManagedFiles(diary.Database));
            AssertEdits(diary);
            Assert.Equal((true, false), reopened.ChangePicture(5, target, incoming));
        }
        AssertChange(diary, before, replace, unrelated);
        var stable = ManagedFiles(diary.Database);
        _ = new OrchidStore(diary.Database);
        Assert.Equal(records, ReadEvents(diary.Database));
        Assert.Equal(stable, ManagedFiles(diary.Database));
        Assert.Equal(Camera(), await File.ReadAllBytesAsync(unrelated));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task BlockedCleanupReportsASavedChangeThenReclaimsOnlyVerifiedFilesOnReopening(
        bool replace, bool preview)
    {
        using var diary = new PhotoFileData();
        var target = SeedTarget(diary);
        var incoming = ReviewChange(diary, replace);
        var before = diary.Rows();
        var blocked = preview ? Path.Combine(diary.Optimized, target.Key + ".jpg") : diary.Store.Original(target.Id);
        var bytes = await File.ReadAllBytesAsync(blocked);
        string? link = null;
        await CaptureChange(diary, replace, () => diary.Store.ChangePicture(5, target, incoming),
            () => link = AddLink(diary.Folder, blocked));
        Assert.NotNull(link);
        var saved = diary.Rows();
        Assert.NotEqual(before, saved);
        Assert.Equal(bytes, await File.ReadAllBytesAsync(link));
        Assert.Equal(bytes, await File.ReadAllBytesAsync(blocked));
        Assert.Single(Directory.GetFiles(Path.Combine(diary.Root, "Staging"), "*.change"));

        File.Delete(link);
        _ = new OrchidStore(diary.Database);
        Assert.Equal(saved, diary.Rows());
        AssertChange(diary, before, replace);
        var clean = ManagedFiles(diary.Database);
        _ = new OrchidStore(diary.Database);
        Assert.Equal(saved, diary.Rows());
        Assert.Equal(clean, ManagedFiles(diary.Database));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CleanupNeverDeletesDifferentBytesAtTheSupersededOriginalPath(bool replace)
    {
        using var diary = new PhotoFileData();
        var target = SeedTarget(diary);
        var incoming = ReviewChange(diary, replace);
        var original = diary.Store.Original(target.Id);
        string? link = null;
        await CaptureChange(diary, replace, () => diary.Store.ChangePicture(5, target, incoming),
            () => link = AddLink(diary.Folder, original));
        Assert.NotNull(link);
        var saved = diary.Rows();
        Assert.DoesNotContain(saved, row => row.Key == target.Key);
        File.Delete(link);
        await File.WriteAllBytesAsync(original, Camera(6));

        for (var attempt = 0; attempt < 2; attempt++)
        {
            _ = new OrchidStore(diary.Database);
            Assert.Equal(saved, diary.Rows());
            Assert.Equal(Camera(6), await File.ReadAllBytesAsync(original));
        }
    }

    // A real SQLite reader delays COMMIT until the previous files and the journal are observable.
    private static async Task<(string Path, byte[] Bytes)[]> CaptureChange(PhotoFileData diary, bool replace,
        Func<(bool Saved, bool CleanupPending)> change, Action? blockCleanup = null)
    {
        var expected = Files(diary.Originals).Length + (replace ? 1 : 0);
        using var reader = Connection(diary.Database);
        await reader.OpenAsync();
        using var transaction = reader.BeginTransaction(deferred: true);
        using var query = reader.CreateCommand();
        query.Transaction = transaction;
        query.CommandText = "SELECT count(*) FROM photos;";
        await query.ExecuteScalarAsync();
        var saving = Task.Run(change);
        (string Path, byte[] Bytes)[]? snapshot = null;
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            while (!saving.IsCompleted && snapshot is null)
            {
                if (File.Exists(diary.Database + "-journal") && Files(diary.Originals).Length == expected)
                    snapshot = ReadPendingFiles(diary);
                if (snapshot is null)
                    await Task.Delay(10, timeout.Token);
            }
            Assert.NotNull(snapshot);
            blockCleanup?.Invoke();
        }
        finally
        {
            await transaction.RollbackAsync();
            await saving;
        }
        Assert.Equal((true, blockCleanup is not null), await saving);
        return snapshot;
    }

    private static (string Path, byte[] Bytes)[]? ReadPendingFiles(PhotoFileData diary)
    {
        if (Directory.GetFiles(Path.Combine(diary.Root, "Staging"), "*.change").Length == 0)
            return null;
        try
        {
            return Files(diary.Root).Select(path => (path, File.ReadAllBytes(path))).ToArray();
        }
        catch (IOException)
        {
            // The journal is opened exclusively while the writer flushes it.
            return null;
        }
    }
}
