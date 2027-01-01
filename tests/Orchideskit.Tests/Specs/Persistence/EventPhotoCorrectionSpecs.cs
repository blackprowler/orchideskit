using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventPhotoCorrectionData;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableBackupData;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;

namespace Orchideskit.Tests.Specs.Persistence;

public sealed class EventPhotoCorrectionSpecs
{
    [Theory]
    [InlineData(41L, "2022-05")]
    [InlineData(43L, null)]
    [InlineData(44L, "2021")]
    public void MovingAnEditedPhotoOnAnArchivedPlantChangesOnlyItsEventAndFollowsLaterCorrections(
        long destination, string? date)
    {
        using var diary = new PhotoFileData();
        var target = SeedTarget(diary);
        Assert.True(diary.Store.Archive(5, "Sold", "2025", "Keep archived"));
        var before = diary.Rows();
        var events = ReadEvents(diary.Database);
        var plants = diary.Store.ListAll();
        var files = ManagedFiles(diary.Database);

        Assert.True(diary.Store.MovePicture(5, target, destination));
        var reopened = new OrchidStore(diary.Database);
        Assert.Equal(events, ReadEvents(diary.Database));
        Assert.Equal(plants, reopened.ListAll());
        var expected = before.Select(row => row.Id == target.Id ? row with { Event = destination } : row).ToArray();
        Assert.Equal(expected, diary.Rows());
        Assert.Equal(expected.Where(row => row.Event == destination).Select(row => row.Id),
            reopened.EventPictures(5).Where(photo => photo.EventId == destination).Select(photo => photo.Id));
        var moved = Assert.Single(reopened.EventPictures(5), photo => photo.Id == target.Id);
        Assert.Equal(target with { EventId = destination }, moved);
        var entry = Assert.Single(reopened.History(5), item => item.EventId == moved.EventId);
        Assert.Equal(date, entry.Date);
        Assert.Equal(files, ManagedFiles(diary.Database));
        AssertEdits(diary);

        var corrected = entry with { Kind = "Repotting", Date = "2023-08-03" };
        Assert.Equal(destination, reopened.SaveEvent(5, corrected));
        var latest = new OrchidStore(diary.Database);
        Assert.Equal(moved, Assert.Single(latest.EventPictures(5), photo => photo.Id == target.Id));
        Assert.Equal(corrected, Assert.Single(latest.History(5), item => item.EventId == moved.EventId));
        Assert.Equal(expected, diary.Rows());
        AssertEdits(diary);
        Assert.Equal(files, ManagedFiles(diary.Database));
        Assert.Equal(plants, latest.ListAll());
    }

    [Theory]
    [InlineData(40L)]
    [InlineData(41L)]
    [InlineData(42L)]
    [InlineData(999L)]
    public void CurrentRemovedForeignAndMissingEventsCannotReceiveThePhoto(long destination)
    {
        using var diary = new PhotoFileData();
        var target = SeedTarget(diary);
        diary.Store.ChangeActivityRemoval(41, restore: false);
        var before = new RecoveryDiary(diary.Database);
        var files = ManagedFiles(diary.Database);

        Assert.False(diary.Store.MovePicture(5, target, destination));
        before.AssertPreservedForRepair(diary.Database);
        Assert.Equal(files, ManagedFiles(diary.Database));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OneCorrectionKeepsTheLatestCaptionAndOtherCopiesAndInvalidatesTheOldPreview(bool replace)
    {
        using var diary = new PhotoFileData();
        var target = SeedTarget(diary);
        Assert.True(diary.Store.Archive(5, "Sold", null, "Still archived"));
        var incoming = ReviewChange(diary, replace);
        var late = diary.Store.PreparePreview(target.Id);
        Assert.True(diary.Store.SaveCaptions(5, 40, (target.Id, target.Key, "Saved meanwhile")));
        var before = diary.Rows();
        var events = ReadEvents(diary.Database);
        var plants = diary.Store.ListAll();
        var backup = Destination(diary.Database);
        diary.Store.SavePortable(backup);
        var earlier = File.ReadAllBytes(backup);

        Assert.Equal((true, false), diary.Store.ChangePicture(5, target, incoming));
        Assert.Null(late());
        AssertChange(diary, before, replace);
        var reopened = new OrchidStore(diary.Database);
        Assert.Equal(events, ReadEvents(diary.Database));
        Assert.Equal(plants, reopened.ListAll());
        Assert.Equal(diary.Rows().Where(row => row.Event == 40).Select(row => row.Id),
            reopened.EventPictures(5).Where(photo => photo.EventId == 40).Select(photo => photo.Id));
        Assert.Equal(earlier, File.ReadAllBytes(backup));
        AssertChange(diary, before, replace);
    }

    [Fact]
    public void ReplacingWithAnAcceptedRepeatFromTheOtherBloomKeepsIndependentOriginals()
    {
        using var diary = new PhotoFileData();
        var target = SeedTarget(diary);
        var copy = diary.Download("renamed.png", Picture());
        var before = diary.Rows();
        var store = diary.Store;
        var review = Assert.Single(store.Inspect(5, 40, copy));
        Assert.True(review.Duplicate);
        var incoming = store.ReviewReplacement(5, 40, copy);
        Assert.Equal((true, false), store.ChangePicture(5, target, incoming));
        var replaced = diary.Rows();
        Assert.Distinct(replaced.Select(row => row.Key));
        Assert.Equal(before[1] with { Key = replaced[1].Key, Digest = before[0].Digest }, replaced[1]);
        Assert.Equal(before.Where(row => row.Id != target.Id), replaced.Where(row => row.Id != target.Id));
        var current = Assert.Single(store.EventPictures(5), picture => picture.Id == target.Id);
        Assert.Equal((true, false), store.ChangePicture(5, current, null));
        var reopened = new OrchidStore(diary.Database);
        Assert.Equal(before.Where(row => row.Id != target.Id), diary.Rows());
        diary.AssertCopies(reopened, before[0], Picture());
        diary.AssertCopies(reopened, before[3], Picture());
        Assert.Equal(Picture(), File.ReadAllBytes(copy));
        AssertNoDebris(diary.Database);
    }

    [Fact]
    public void RemovingTheLastPictureKeepsTheEventOutOfRecentlyRemovedAndAvailableForAnotherPhoto()
    {
        using var diary = new PhotoFileData();
        var source = diary.Download("roots.png", Picture());
        diary.Store.Import(5, 40, [(source, null, "Before trimming")]);
        var events = ReadEvents(diary.Database);
        var photo = Assert.Single(diary.Store.EventPictures(5));

        Assert.Equal((true, false), diary.Store.ChangePicture(5, photo, null));
        var reopened = new OrchidStore(diary.Database);
        Assert.Equal(events, ReadEvents(diary.Database));
        Assert.Empty(diary.Rows());
        Assert.Empty(reopened.EventPictures(5));
        Assert.Empty(PhotoFileData.Files(diary.Root));
        Assert.Equal(Picture(), File.ReadAllBytes(source));
        reopened.Import(5, 40, [(source, null, "After trimming")]);
        var added = Assert.Single(reopened.EventPictures(5));
        Assert.Equal(40, added.EventId);
        Assert.NotEqual(photo.Key, added.Key);
        Assert.Equal(events, ReadEvents(diary.Database));
        AssertNoDebris(diary.Database);
    }

    [Fact]
    public void RecoveryOfAHiddenEventRestoresOnlySurvivorsWithTheirOwnEditsAndImportOrder()
    {
        using var live = new PhotoFileData();
        var backup = Destination(live.Database);
        RecoveryDiary expected;
        using (var source = new PhotoFileData())
        {
            var survivor = SeedTarget(source);
            var store = source.Store;
            var duplicate = Assert.Single(store.EventPictures(5), photo => photo.Caption == "Second copy");
            Assert.True(store.MovePicture(5, duplicate, 41));
            var moved = Assert.Single(store.EventPictures(5), photo => photo.Id == duplicate.Id);
            Assert.Equal((true, false), store.ChangePicture(5, moved, null));
            Assert.True(store.MovePicture(5, survivor, 41));
            Assert.True(store.Archive(5, "Sold", "2025", "Keep archived"));
            store.ChangeActivityRemoval(41, restore: false);
            Assert.Empty(store.EventPictures(5));
            Assert.Equal([1L, 2L, 4L], source.Rows().Where(row => row.Event == 41).Select(row => row.Id));
            Assert.DoesNotContain(source.Rows(), row => row.Id == duplicate.Id);
            AssertNoDebris(source.Database);
            expected = new RecoveryDiary(source.Database);
            store.SavePortable(backup);
            new DiarySnapshot(source.Database).AssertPackage(backup);
        }

        live.Store.Recover(backup, replace: true);
        expected.AssertRecovered(live.Database);
        var reopened = new OrchidStore(live.Database);
        Assert.Empty(reopened.EventPictures(5));
        Assert.DoesNotContain(reopened.History(5), entry => entry.EventId == 41);
        var records = ReadEvents(live.Database);
        var before = live.Rows();
        reopened.ChangeActivityRemoval(41, restore: true);
        var restored = new OrchidStore(live.Database);
        Assert.Equal(expected.Plants, restored.ListAll());
        Assert.Equal(records.Select(row => row.Entry.EventId == 41 ? row with { RemovedAt = null } : row),
            ReadEvents(live.Database));
        Assert.Equal(before, live.Rows());
        var photos = restored.EventPictures(5);
        Assert.All(photos, photo => Assert.Equal(41, photo.EventId));
        Assert.Equal([1L, 2L, 4L], photos.Select(photo => photo.Id));
        Assert.Equal(["Before", "First flower", "After"], photos.Select(photo => photo.Caption));
        AssertEdits(live);
        AssertNoDebris(live.Database);
    }
}
