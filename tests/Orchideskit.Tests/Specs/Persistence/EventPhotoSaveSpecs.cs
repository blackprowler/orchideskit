using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Harness.EventPhotoDriver;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;

namespace Orchideskit.Tests.Specs.Persistence;

public sealed class EventPhotoSaveSpecs
{
    [Fact]
    public void DraftReviewSeesPendingFilesAndOtherEventsWithoutCreatingAnEventOrBorrowingProfileDates()
    {
        using var diary = new PhotoFileData();
        var store = diary.Store;
        var first = diary.Download("first.jpg", Camera());
        var saved = diary.Download("saved.png", Picture());
        store.Import(5, null, [(first, "2024", "Profile")]);
        store.Import(17, 42, [(first, null, "Another Vanda")]);
        store.Import(5, 41, [(saved, null, "Other Bloom")]);
        var before = new RecoveryDiary(diary.Database);
        var files = ManagedFiles(diary.Database);
        Sql(diary.Database, """
            CREATE TRIGGER reject_placeholder BEFORE INSERT ON events
            BEGIN SELECT RAISE(ABORT, 'Review must not insert an event'); END;
            """);

        var pending = Assert.Single(store.ReviewDraft(5, [first]));
        Assert.False(pending.Duplicate);
        Assert.Null(pending.Problem);
        Assert.Null(pending.CaptureDate);
        Assert.Equal(Selected(first, "").Digest, pending.Digest);
        var digest = Assert.IsType<string>(pending.Digest);
        File.Delete(first);
        var renamed = diary.Download("renamed.jpg", Camera());
        var otherEvent = diary.Download("copy.png", Picture());
        var different = diary.Download("another/first.jpg", Camera(6));
        var repeat = diary.Download("repeat.jpg", Camera(6));
        var broken = diary.Download("broken.png", [1, 2, 3]);
        string[] paths = [renamed, broken, otherEvent, different, repeat];
        var review = store.ReviewDraft(5, paths, digest);
        Assert.Equal(paths, review.Select(item => item.Path));
        Assert.Equal([true, false, true, false, true], review.Select(item => item.Duplicate));
        Assert.Equal(broken, Assert.Single(review, item => !string.IsNullOrWhiteSpace(item.Problem)).Path);
        Assert.Null(review[1].Digest);
        Assert.All(review, item => Assert.Null(item.CaptureDate));
        Assert.False(Assert.Single(store.ReviewDraft(5, [renamed])).Duplicate);
        Sql(diary.Database, "DROP TRIGGER reject_placeholder;");
        before.AssertPreservedForRepair(diary.Database);
        Assert.Equal(files, ManagedFiles(diary.Database));
    }

    [Theory]
    [InlineData("Bloom", "2022-05", "Bud", "")]
    [InlineData("Repotting", "2021", "", "")]
    [InlineData("Division", null, "", "")]
    [InlineData("General note", "2023-02-28", "Two new roots", "")]
    [InlineData("Fertilizing", "2024-06", "Half dose", "Grow")]
    [InlineData("Pest control", null, "Inspected leaves", "")]
    public void BothOriginalsBelongToTheOneNewEntryEvenWithIdenticalBloomsAndSameNamePlants(
        string kind, string? date, string note, string fertilizer)
    {
        using var diary = new PhotoFileData();
        var events = ReadEvents(diary.Database);
        var plants = diary.Store.ListAll();
        var draft = new HistoryEntry(null, kind, date, note, fertilizer);
        var a = Selected(diary.Download("a.jpg", Camera()), "");
        var b = Selected(diary.Download("b.png", Picture()), "Close-up");
        var (saved, children) = diary.Store.RecordWithPhotos(5, draft, [a, b]);
        var id = Assert.IsType<long>(saved);
        Assert.Empty(children);
        File.Delete(a.Path);
        File.Delete(b.Path);

        var reopened = new OrchidStore(diary.Database);
        Assert.Equal(plants, reopened.ListAll());
        var all = ReadEvents(diary.Database);
        Assert.Equal(events, all[..events.Length]);
        var created = Assert.Single(all[events.Length..]);
        Assert.Equal(5, created.OrchidId);
        Assert.Equal(draft with { EventId = id }, created.Entry);
        AssertSession(ReadSessions(diary.Database)[events.Length..], 5);
        Assert.Contains(created.Entry, reopened.History(5));
        Assert.DoesNotContain(created.Entry, reopened.History(17));
        var rows = diary.Rows();
        Assert.Equal(["", "Close-up"], rows.Select(row => row.Caption));
        Assert.All(rows, row =>
        {
            Assert.Equal(5, row.Orchid);
            Assert.Equal(id, row.Event);
            Assert.Null(row.Date);
            Assert.Null(row.Main);
        });
        diary.AssertCopies(reopened, rows[0], Camera());
        diary.AssertCopies(reopened, rows[1], Picture());
        AssertNoDebris(diary.Database);
    }

    [Fact]
    public void HistoryAppendsToTheNewEventInArchiveAndPortableRecoveryKeepsEachAcceptedCopy()
    {
        using var diary = new PhotoFileData();
        var store = diary.Store;
        var draft = new HistoryEntry(null, "Bloom", "2022-05", "Bud");
        var a = Selected(diary.Download("bud.jpg", Camera()), "First");
        var id = Assert.IsType<long>(store.RecordWithPhotos(5, draft, [a]).Id);
        Assert.True(store.Archive(5, "Sold", "2025", "Keep archived"));
        var events = ReadEvents(diary.Database);
        var plants = store.ListAll();
        Assert.True(Assert.Single(store.Inspect(5, id, a.Path)).Duplicate);
        store.Import(5, id, [(a.Path, null, "Accepted repeat")]);
        var later = Selected(diary.Download("later.png", Picture()), "Later");
        store.Import(5, id, [(later.Path, null, later.Caption)]);
        var reopened = new OrchidStore(diary.Database);
        Assert.Equal(events, ReadEvents(diary.Database));
        Assert.Equal(plants, reopened.ListAll());
        Assert.DoesNotContain(reopened.List(), plant => plant.Id == 5);
        var rows = diary.Rows();
        Assert.Equal(["First", "Accepted repeat", "Later"], rows.Select(row => row.Caption));
        Assert.All(rows, row => Assert.Equal((5L, (long?)id), (row.Orchid, row.Event)));
        Assert.Distinct(rows.Select(row => row.Key));
        Assert.Equal([a.Digest, a.Digest, later.Digest], rows.Select(row => row.Digest));
        var expected = new RecoveryDiary(diary.Database);
        var backup = PortableBackupData.Destination(diary.Database);
        reopened.SavePortable(backup);
        new OrchidStore(diary.Backup).Recover(backup);
        expected.AssertRecovered(diary.Backup);
    }

    [Theory]
    [InlineData(null, "2024-02-30")]
    [InlineData(40L, "2024")]
    public void InvalidDateOrExistingEntryCannotTurnANewDraftIntoAnEdit(long? eventId, string date)
    {
        using var diary = new PhotoFileData();
        var events = ReadEvents(diary.Database);
        var input = Selected(diary.Download("flower.jpg", Camera()), "Flower");
        var draft = new HistoryEntry(eventId, "Bloom", date, "New");
        Assert.ThrowsAny<ArgumentException>(() => diary.Store.RecordWithPhotos(5, draft, [input]));
        _ = new OrchidStore(diary.Database);
        Assert.Equal(events, ReadEvents(diary.Database));
        Assert.Empty(diary.Rows());
        Assert.Empty(Files(diary.Root));
        Assert.Equal(Camera(), File.ReadAllBytes(input.Path));
    }
}
