using Microsoft.Data.Sqlite;
using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Harness.EventPhotoDriver;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;

namespace Orchideskit.Tests.Specs.Persistence;

public sealed class EventPhotoFailureSpecs
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AChangedOrUnavailableSecondSourceLeavesNothingSavedAndTheRetryCommitsOnce(bool changed)
    {
        using var diary = new PhotoFileData();
        var before = ReadEvents(diary.Database);
        var draft = new HistoryEntry(null, "Repotting", "2024-02", "Fresh bark");
        var first = Selected(diary.Download("before.png", Picture()), "Before");
        var second = Selected(diary.Download("after.jpg", Camera()), "After");
        var replacement = Camera(capture: "2023:05:04 03:02:01");
        if (changed)
        {
            var time = File.GetLastWriteTimeUtc(second.Path);
            Assert.Equal(new FileInfo(second.Path).Length, replacement.LongLength);
            File.WriteAllBytes(second.Path, replacement);
            File.SetLastWriteTimeUtc(second.Path, time);
        }
        else
            File.Delete(second.Path);

        var error = Assert.ThrowsAny<IOException>(() => diary.Store.RecordWithPhotos(5, draft, [first, second]));
        var reopened = new OrchidStore(diary.Database);
        Assert.Equal(before, ReadEvents(diary.Database));
        Assert.Empty(diary.Rows());
        Assert.Empty(Files(diary.Root));
        Assert.Equal(Picture(), File.ReadAllBytes(first.Path));
        if (changed)
        {
            Assert.Contains("after.jpg", error.Message, StringComparison.Ordinal);
            Assert.Equal(replacement, File.ReadAllBytes(second.Path));
            second = Selected(second.Path, second.Caption);
        }
        else
            File.WriteAllBytes(second.Path, Camera());

        var id = Assert.IsType<long>(reopened.RecordWithPhotos(5, draft, [first, second]).Id);
        var latest = new OrchidStore(diary.Database);
        Assert.Equal(draft with { EventId = id }, Assert.Single(ReadEvents(diary.Database)[before.Length..]).Entry);
        var rows = diary.Rows();
        Assert.Equal(["Before", "After"], rows.Select(row => row.Caption));
        Assert.All(rows, row => Assert.Equal(id, row.Event));
        diary.AssertCopies(latest, rows[0], Picture());
        diary.AssertCopies(latest, rows[1], changed ? replacement : Camera());
        AssertNoDebris(diary.Database);
    }

    [Theory]
    [InlineData(false, 19)]
    [InlineData(true, 13)]
    public void SecondPhotoFailureRollsBackTheDivisionChildrenAndOriginalsBeforeOneRetry(bool full, int code)
    {
        using var diary = new PhotoFileData();
        var old = diary.Download("profile.jpg", Camera());
        diary.Store.Import(5, null, [(old, "2024", "Keep")]);
        var unrelated = Path.Combine(diary.Originals, "unrelated.jpg");
        File.Copy(old, unrelated);
        var before = new RecoveryDiary(diary.Database);
        var files = ManagedFiles(diary.Database);
        var events = ReadEvents(diary.Database);
        var draft = new HistoryEntry(null, "Division", "2024", "Split in two");
        var a = Selected(diary.Download("a.png", Picture()), "Before");
        var b = Selected(diary.Download("b.jpg", Camera()), "After");
        // Leave exactly one AUTOINCREMENT ID for a real SQLITE_FULL on the next insert.
        Sql(diary.Database, full
            ? "UPDATE sqlite_sequence SET seq = 9223372036854775806 WHERE name = 'photos';"
            : """
                CREATE TRIGGER reject_second BEFORE INSERT ON photos
                WHEN (SELECT count(*) FROM photos WHERE event_id = NEW.event_id) = 1
                BEGIN SELECT RAISE(ABORT, 'Second photo failed'); END;
                """);
        var failure = Record.Exception(() => diary.Store.RecordWithPhotos(5, draft, [a, b], "Alba", "White"));
        Assert.NotNull(failure);
        Assert.True(failure is IOException or SqliteException, failure.ToString());
        Assert.Equal(code, Assert.IsType<SqliteException>(failure.GetBaseException()).SqliteErrorCode);
        Sql(diary.Database, full
            ? "UPDATE sqlite_sequence SET seq = (SELECT max(id) FROM photos) WHERE name = 'photos';"
            : "DROP TRIGGER reject_second;");
        before.AssertPreservedForRepair(diary.Database);
        Assert.Equal(files, ManagedFiles(diary.Database));
        Assert.Equal(Picture(), File.ReadAllBytes(a.Path));
        Assert.Equal(Camera(), File.ReadAllBytes(b.Path));

        var reopened = new OrchidStore(diary.Database);
        var (saved, children) = reopened.RecordWithPhotos(5, draft, [a, b], "Alba", "White");
        var id = Assert.IsType<long>(saved);
        var latest = new OrchidStore(diary.Database);
        Assert.Equal(draft with { EventId = id }, Assert.Single(ReadEvents(diary.Database)[events.Length..]).Entry);
        Assert.Equal(["Alba", "White"], children.Select(child => child.Name));
        Assert.All(children, child => Assert.Equal(new DivisionOrigin(id, 5, "2024"), child.Origin));
        Assert.Equal(children.OrderBy(child => child.Id), latest.ListAll().Except(before.Plants).OrderBy(child => child.Id));
        var rows = diary.Rows();
        Assert.Equal(["Keep", "Before", "After"], rows.Select(row => row.Caption));
        Assert.All(rows[1..], row => Assert.Equal((5L, (long?)id), (row.Orchid, row.Event)));
        diary.AssertCopies(latest, rows[1], Picture());
        diary.AssertCopies(latest, rows[2], Camera());
        Assert.Equal(Camera(), File.ReadAllBytes(unrelated));
        AssertNoDebris(diary.Database, unrelated);
    }
}
