using Microsoft.Data.Sqlite;
using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;

namespace Orchideskit.Tests.Specs.Persistence;

public sealed class PhotoFileSaveSpecs
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CancellationOrLossOfAReviewedSourceLeavesNoPartialImportAndRetrySavesEachOnce(bool cancel)
    {
        using var diary = new PhotoFileData();
        var a = diary.Download("first.jpg", Camera());
        var b = diary.Download("second.png", Picture());
        var review = diary.Store.Inspect(5, 40, a, b);
        Assert.All(review, item => Assert.Null(item.Problem));
        (string Path, string? ProfileDate, string Caption)[] files = [(a, null, "Before"), (b, null, "After")];
        var events = ReadEvents(diary.Database);
        if (cancel)
        {
            var token = new CancellationToken(canceled: true);
            Assert.ThrowsAny<OperationCanceledException>(() => diary.Store.Import(5, 40, files, token));
            Assert.Equal(Picture(), File.ReadAllBytes(b));
        }
        else
        {
            File.Delete(b);
            AssertRetry(Assert.ThrowsAny<IOException>(() => diary.Store.Import(5, 40, files)));
            File.WriteAllBytes(b, Picture());
        }

        var reopened = new OrchidStore(diary.Database);
        Assert.Empty(diary.Rows());
        Assert.Empty(Files(diary.Root));
        Assert.Equal(events, ReadEvents(diary.Database));
        Assert.Equal(Camera(), File.ReadAllBytes(a));
        reopened.Import(5, 40, files);
        var latest = new OrchidStore(diary.Database);
        var rows = diary.Rows();
        Assert.Equal(["Before", "After"], rows.Select(row => row.Caption));
        diary.AssertCopies(latest, rows[0], Camera());
        diary.AssertCopies(latest, rows[1], Picture());
    }

    [Theory]
    [InlineData(false, 19)]
    [InlineData(true, 13)]
    public void SecondInsertFailureOrSqliteFullRollsBackRowsAndOriginalsWithoutLosingEditsOrPreviousBackup(
        bool full, int sqliteCode)
    {
        using var diary = new PhotoFileData();
        diary.Store.Backup(diary.Backup);
        var before = File.ReadAllBytes(diary.Backup);
        var old = diary.Download("old.jpg", Camera());
        var id = Assert.Single(diary.Store.Import(5, null, [(old, "2024", "Keep")]));
        Sql(diary.Database, "UPDATE photos SET quarter_turns = 1;");
        AssertPicture(diary.Store.Preview(id), 64, 96, "BRYG");
        var saved = Assert.Single(diary.Rows());
        var unrelated = Path.Combine(diary.Originals, "unrelated.jpg");
        File.Copy(old, unrelated);
        var a = diary.Download("first.png", Picture());
        var b = diary.Download("second.jpg", Camera(3));
        (string Path, string? ProfileDate, string Caption)[] files = [(a, null, "First"), (b, null, "Second")];
        // The second AUTOINCREMENT insert reaches SQLite's real SQLITE_FULL path without filling a host disk.
        Sql(diary.Database, full
            ? "UPDATE sqlite_sequence SET seq = 9223372036854775806 WHERE name = 'photos';"
            : """
                CREATE TRIGGER stop_second BEFORE INSERT ON photos WHEN NEW.caption = 'Second'
                BEGIN SELECT RAISE(ABORT, 'Second photo failed'); END;
                """);
        var failure = Assert.ThrowsAny<IOException>(() => diary.Store.Import(5, 40, files));
        AssertRetry(failure);
        Assert.Equal(sqliteCode, Assert.IsType<SqliteException>(failure.GetBaseException()).SqliteErrorCode);

        var reopened = new OrchidStore(diary.Database);
        Assert.Equal(saved, Assert.Single(diary.Rows()));
        Assert.Equal(Camera(), File.ReadAllBytes(reopened.Original(id)));
        AssertPicture(reopened.Preview(id), 64, 96, "BRYG");
        Assert.Equal(Camera(), File.ReadAllBytes(unrelated));
        Assert.Equal(2, Files(diary.Originals).Length);
        Assert.Single(Files(diary.Optimized));
        Assert.Equal(Picture(), File.ReadAllBytes(a));
        Assert.Equal(Camera(3), File.ReadAllBytes(b));
        Assert.ThrowsAny<IOException>(() => reopened.Backup(diary.Backup, overwrite: true));
        AssertEarlierBackup(diary, before);

        Sql(diary.Database, full
            ? "UPDATE sqlite_sequence SET seq = (SELECT max(id) FROM photos) WHERE name = 'photos';"
            : "DROP TRIGGER stop_second;");
        reopened.Import(5, 40, files);
        var latest = new OrchidStore(diary.Database);
        var rows = diary.Rows();
        Assert.Equal(["Keep", "First", "Second"], rows.Select(row => row.Caption));
        Assert.Equal(saved, rows[0]);
        diary.AssertCopies(latest, rows[1], Picture());
        Assert.Equal(Camera(3), File.ReadAllBytes(latest.Original(rows[2].Id)));
        AssertPicture(latest.Preview(rows[2].Id), 96, 64, "YBGR");
    }

    private static void AssertEarlierBackup(PhotoFileData diary, byte[] before)
    {
        Assert.Equal(before, File.ReadAllBytes(diary.Backup));
        var restored = Path.Combine(diary.Folder, "check.db");
        var copy = new OrchidStore(restored);
        copy.Recover(diary.Backup);
        Assert.Equal(diary.Store.ListAll(), copy.ListAll());
        Assert.Equal(ReadEvents(diary.Database), ReadEvents(restored));
        Assert.Equal(0L, Sql(restored, "SELECT count(*) FROM photos;"));
    }
}
