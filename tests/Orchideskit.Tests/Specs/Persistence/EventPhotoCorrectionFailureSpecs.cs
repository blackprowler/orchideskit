using Microsoft.Data.Sqlite;
using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventPhotoCorrectionData;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;

namespace Orchideskit.Tests.Specs.Persistence;

public sealed class EventPhotoCorrectionFailureSpecs
{
    public static TheoryData<string, string> Mismatches
    {
        get
        {
            var cases = new TheoryData<string, string>();
            foreach (var action in new[] { "move", "replace", "remove" })
            {
                cases.Add(action, "wrong orchid");
                cases.Add(action, "wrong event");
                cases.Add(action, "profile");
                cases.Add(action, "missing photo");
                cases.Add(action, "stale key");
                cases.Add(action, "removed source");
            }
            return cases;
        }
    }

    [Theory]
    [MemberData(nameof(Mismatches))]
    public void AStaleOrMismatchedSourceRejectsTheCorrectionWithoutChangingAnyCopy(string action, string problem)
    {
        using var diary = new PhotoFileData();
        var target = SeedTarget(diary);
        var replacement = ReviewChange(diary, action == "replace");
        var rows = diary.Rows();
        var profile = Assert.Single(rows, row => row.Main == 5);
        var selected = problem switch
        {
            "wrong event" => target with { EventId = 41 },
            "profile" => target with { Id = profile.Id, Key = profile.Key },
            "missing photo" => target with { Id = 999 },
            "stale key" => target with { Key = rows[2].Key },
            _ => target
        };
        var (owner, destination) = problem == "wrong orchid" ? (17L, 42L) : (5L, 43L);
        if (problem == "removed source")
            diary.Store.ChangeActivityRemoval(40, restore: false);
        var before = new RecoveryDiary(diary.Database);
        var files = ManagedFiles(diary.Database);

        if (action == "move")
            Assert.False(diary.Store.MovePicture(owner, selected, destination));
        else
            Assert.Equal((false, false), diary.Store.ChangePicture(owner, selected, replacement));
        Assert.Equal(files, ManagedFiles(diary.Database));
        before.AssertPreservedForRepair(diary.Database);
        Assert.Equal(files, ManagedFiles(diary.Database));
    }

    [Theory]
    [InlineData("move")]
    [InlineData("replace")]
    [InlineData("remove")]
    public void AnAbortedWriteLeavesTheEditedOriginalAndBothEventsIntactForOneRetry(string action)
    {
        using var diary = new PhotoFileData();
        var target = SeedTarget(diary);
        var incoming = ReviewChange(diary, action == "replace");
        var before = new RecoveryDiary(diary.Database);
        var records = ReadEvents(diary.Database);
        var rows = diary.Rows();
        var files = ManagedFiles(diary.Database);
        Sql(diary.Database, """
            CREATE TRIGGER reject_update AFTER UPDATE ON photos
            BEGIN SELECT RAISE(ABORT, 'Interrupted update'); END;
            CREATE TRIGGER reject_delete AFTER DELETE ON photos
            BEGIN SELECT RAISE(ABORT, 'Interrupted removal'); END;
            """);

        void Save(OrchidStore store)
        {
            if (action == "move")
                Assert.True(store.MovePicture(5, target, 41));
            else
                Assert.Equal((true, false), store.ChangePicture(5, target, incoming));
        }

        var error = Record.Exception(() => Save(diary.Store));
        Assert.NotNull(error);
        Assert.True(error is IOException or SqliteException, error.ToString());
        Assert.Equal(19, Assert.IsType<SqliteException>(error.GetBaseException()).SqliteErrorCode);
        Sql(diary.Database, "DROP TRIGGER reject_update; DROP TRIGGER reject_delete;");
        before.AssertPreservedForRepair(diary.Database);
        Assert.Equal(files, ManagedFiles(diary.Database));
        AssertEdits(diary);

        Save(new OrchidStore(diary.Database));
        Assert.Equal(records, ReadEvents(diary.Database));
        if (action == "move")
        {
            Assert.Equal(rows.Select(row => row.Id == target.Id ? row with { Event = 41 } : row), diary.Rows());
            Assert.Equal(files, ManagedFiles(diary.Database));
        }
        else
            AssertChange(diary, rows, action == "replace");
    }

    [Theory]
    [InlineData(false, "missing")]
    [InlineData(false, "changed")]
    [InlineData(false, "linked")]
    [InlineData(true, "missing")]
    [InlineData(true, "changed")]
    [InlineData(true, "linked")]
    public void AnUnavailableChangedOrLinkedOriginalBlocksOnlyTheChangeUntilRepaired(bool replace, string problem)
    {
        using var diary = new PhotoFileData();
        var target = SeedTarget(diary);
        var incoming = ReviewChange(diary, replace);
        var rows = diary.Rows();
        var before = new RecoveryDiary(diary.Database);
        var original = Path.Combine(diary.Originals, target.Key);
        string? link = null;
        if (problem == "linked")
            link = AddLink(diary.Folder, original);
        else if (problem == "missing")
            File.Delete(original);
        else
            File.WriteAllBytes(original, Camera(6));
        var damaged = ManagedFiles(diary.Database);

        Assert.ThrowsAny<IOException>(() => diary.Store.ChangePicture(5, target, incoming));
        Assert.Equal(rows, diary.Rows());
        Assert.Equal(damaged, ManagedFiles(diary.Database));
        if (link is not null)
        {
            Assert.Equal(Camera(), File.ReadAllBytes(link));
            File.Delete(link);
        }
        else
            File.WriteAllBytes(original, Camera());
        before.AssertPreservedForRepair(diary.Database);
        AssertEdits(diary);
        Assert.Equal((true, false), diary.Store.ChangePicture(5, target, incoming));
        AssertChange(diary, rows, replace);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AMissingProfileOriginalDoesNotBlockCorrectingAnIndependentEventCopy(bool replace)
    {
        using var diary = new PhotoFileData();
        var target = SeedTarget(diary);
        var incoming = ReviewChange(diary, replace);
        var rows = diary.Rows();
        var profile = Assert.Single(rows, row => row.Main == 5);
        var missing = diary.Store.Original(profile.Id);
        File.Delete(missing);

        Assert.Equal((true, false), diary.Store.ChangePicture(5, target, incoming));
        _ = new OrchidStore(diary.Database);
        Assert.False(File.Exists(missing));
        Assert.Equal(profile, Assert.Single(diary.Rows(), row => row.Main == 5));
        File.WriteAllBytes(missing, Camera());
        AssertChange(diary, rows, replace);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AChangedOrMissingDownloadPreservesTheOldPictureUntilFreshReviewAndRetry(bool missing)
    {
        using var diary = new PhotoFileData();
        var target = SeedTarget(diary);
        var path = diary.Download("replacement.jpg", Camera(6));
        var reviewed = diary.Store.ReviewReplacement(5, 40, path);
        var before = new RecoveryDiary(diary.Database);
        var rows = diary.Rows();
        var files = ManagedFiles(diary.Database);
        if (missing)
            File.Delete(path);
        else
        {
            var time = File.GetLastWriteTimeUtc(path);
            Assert.Equal(new FileInfo(path).Length, Camera(3).LongLength);
            File.WriteAllBytes(path, Camera(3));
            File.SetLastWriteTimeUtc(path, time);
        }

        var error = Assert.ThrowsAny<IOException>(() => diary.Store.ChangePicture(5, target, reviewed));
        if (missing)
            File.WriteAllBytes(path, Camera(3));
        else
        {
            Assert.Contains("replacement.jpg", error.Message, StringComparison.Ordinal);
            Assert.Equal(Camera(3), File.ReadAllBytes(path));
        }
        before.AssertPreservedForRepair(diary.Database);
        Assert.Equal(files, ManagedFiles(diary.Database));
        AssertEdits(diary);
        var reopened = new OrchidStore(diary.Database);
        var fresh = reopened.ReviewReplacement(5, 40, path);
        Assert.Equal((true, false), reopened.ChangePicture(5, target, fresh));
        AssertChange(diary, rows, replace: true);
    }
}
