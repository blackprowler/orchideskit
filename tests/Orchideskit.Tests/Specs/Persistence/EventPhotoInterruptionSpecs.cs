using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Harness.EventPhotoDriver;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;

namespace Orchideskit.Tests.Specs.Persistence;

public sealed class EventPhotoInterruptionSpecs
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RestartResolvesAnInterruptedNewEventAndBothOriginalsAgainstTheSameCommit(bool committed)
    {
        using var diary = new PhotoFileData();
        var old = diary.Download("profile.jpg", Camera());
        diary.Store.Import(5, null, [(old, "2024", "Keep")]);
        var previous = Assert.Single(diary.Rows());
        var unrelated = Path.Combine(diary.Originals, "unrelated.jpg");
        File.Copy(old, unrelated);
        var files = ManagedFiles(diary.Database);
        var events = ReadEvents(diary.Database);
        var before = await File.ReadAllBytesAsync(diary.Database);
        var draft = new HistoryEntry(null, "Bloom", null, "Another flower");
        var a = Selected(diary.Download("a.jpg", Camera()), "First");
        var b = Selected(diary.Download("b.png", Picture()), "Second");
        var staged = await CaptureBeforeCommit(diary, () => diary.Store.RecordWithPhotos(5, draft, [a, b]));
        var saved = new RecoveryDiary(diary.Database);

        // Replay the real pending files with either possible SQLite outcome, before normal cleanup.
        foreach (var path in Files(diary.Root).Except(staged.Select(file => file.Path), StringComparer.Ordinal))
            File.Delete(path);
        foreach (var (path, bytes) in staged)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllBytesAsync(path, bytes);
        }
        if (!committed)
            await File.WriteAllBytesAsync(diary.Database, before);

        var reopened = new OrchidStore(diary.Database);
        if (committed)
            saved.AssertPreservedForRepair(diary.Database);
        else
        {
            Assert.Equal(events, ReadEvents(diary.Database));
            Assert.Equal(previous, Assert.Single(diary.Rows()));
            // A journal made after inserting the new event would not match the pre-save collection.
            Assert.Equal(files, ManagedFiles(diary.Database));
            Assert.NotNull(reopened.RecordWithPhotos(5, draft, [a, b]).Id);
        }
        var latest = new OrchidStore(diary.Database);
        var current = ReadEvents(diary.Database);
        Assert.Equal(events, current[..events.Length]);
        var created = Assert.Single(current[events.Length..]);
        Assert.Equal(5, created.OrchidId);
        Assert.Equal(draft, created.Entry with { EventId = null });
        var rows = diary.Rows();
        Assert.Equal(["Keep", "First", "Second"], rows.Select(row => row.Caption));
        Assert.Equal(previous, rows[0]);
        Assert.All(rows[1..], row => Assert.Equal(created.Entry.EventId, row.Event));
        diary.AssertCopies(latest, rows[1], Camera());
        diary.AssertCopies(latest, rows[2], Picture());
        Assert.Equal(Camera(), await File.ReadAllBytesAsync(unrelated));
        Assert.Equal(Camera(), await File.ReadAllBytesAsync(a.Path));
        Assert.Equal(Picture(), await File.ReadAllBytesAsync(b.Path));
        AssertNoDebris(diary.Database, unrelated);
    }

    // A real SQLite reader holds COMMIT so the snapshot includes the app's own journal and originals.
    private static async Task<(string Path, byte[] Bytes)[]> CaptureBeforeCommit(PhotoFileData diary, Action save)
    {
        var expected = Files(diary.Originals).Length + 2;
        using var reader = Connection(diary.Database);
        await reader.OpenAsync();
        using var transaction = reader.BeginTransaction(deferred: true);
        using var query = reader.CreateCommand();
        query.Transaction = transaction;
        query.CommandText = "SELECT count(*) FROM events;";
        await query.ExecuteScalarAsync();
        var saving = Task.Run(save);
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            while (!saving.IsCompleted && (!File.Exists(diary.Database + "-journal") ||
                Files(diary.Originals).Length < expected))
                await Task.Delay(10, timeout.Token);

            Assert.False(saving.IsCompleted, "Both originals must be in place before the event commits.");
            var files = Files(diary.Root);
            Assert.NotEmpty(files.Except(Files(diary.Originals), StringComparer.Ordinal)
                .Except(Files(diary.Optimized), StringComparer.Ordinal));
            return files.Select(path => (path, File.ReadAllBytes(path))).ToArray();
        }
        finally
        {
            await transaction.RollbackAsync();
            await saving;
        }
    }
}
