using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PhotoStorageData;
using static Orchideskit.Tests.Specs.Persistence.PortableBackupData;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;

namespace Orchideskit.Tests.Specs.Persistence;

public sealed class PortableRecoverySpecs
{
    [Fact]
    public void OnAnotherComputerThePackageAloneRestoresExactPhotosAndRebuildsTheEditedPreviewsOffline()
    {
        using var machine = new PhotoFileData();
        var (source, expected) = Incoming(machine.Backup);
        var zip = File.ReadAllBytes(source);
        var empty = new OrchidStore(machine.Backup);
        Assert.False(Directory.Exists(machine.Backup + ".files"));

        var (plants, safety) = empty.Recover(source);

        Assert.Null(safety);
        Assert.Equal(expected.Plants, plants);
        Assert.Equal(zip, File.ReadAllBytes(source));
        File.Delete(source);
        expected.AssertRecovered(machine.Backup);
        Directory.Delete(PreviewsFor(machine.Backup), recursive: true);
        var offline = new OrchidStore(machine.Backup);
        AssertPicture(offline.Preview(1));
        AssertPicture(offline.Preview(2), 48, 64, "BBRR");
        AssertPicture(offline.Preview(3));
        AssertPicture(offline.Preview(5), 64, 96, "GYRB");
        AssertPicture(offline.Preview(19), 96, 64, "YBGR");
        expected.AssertRecovered(machine.Backup);
        AssertNoDebris(machine.Backup);
        Assert.Empty(Files(RecoveryFolder(machine.Backup)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReplacingEitherWayRequiresConsentThenTheVerifiedFullSafetyCopyRestoresBothAlbums(bool includePhotos)
    {
        using var live = new PhotoFileData();
        AddPictures(live);
        var previous = new RecoveryDiary(live.Database);
        var undo = new DiarySnapshot(live.Database);
        var oldPreview = live.Store.PreparePreview(1);
        var (source, expected) = Incoming(live.Database, includePhotos);
        var original = File.ReadAllBytes(source);
        var before = LiveFiles(live.Database);

        Assert.ThrowsAny<IOException>(() => live.Store.Recover(source));
        Assert.Equal(before, LiveFiles(live.Database));
        Assert.Empty(Files(RecoveryFolder(live.Database)));
        var (plants, safety) = live.Store.Recover(source, replace: true);

        Assert.NotNull(safety);
        Assert.Equal(RecoveryFolder(live.Database), Path.GetDirectoryName(safety));
        undo.AssertPackage(safety);
        Assert.Equal(expected.Plants, plants);
        Assert.Null(oldPreview());
        expected.AssertRecovered(live.Database, includePhotos);
        Assert.Empty(RecoveryDiary.Keys(live.Database).Intersect(previous.SourceKeys));
        AssertNoDebris(live.Database);
        var firstRecovery = new DiarySnapshot(live.Database);
        var copy = File.ReadAllBytes(safety);

        var (_, redo) = new OrchidStore(live.Database).Recover(safety, replace: true);

        Assert.NotNull(redo);
        Assert.NotEqual(safety, redo);
        firstRecovery.AssertPackage(redo);
        previous.AssertRecovered(live.Database);
        AssertNoDebris(live.Database);
        Assert.Equal(copy, File.ReadAllBytes(safety));
        Assert.Equal(original, File.ReadAllBytes(source));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void APhotoFreeDatabaseReplacesMatchingIdsWithoutAdoptingOldPicturesAndTheSourceStaysUnchanged(bool legacy)
    {
        using var live = new PhotoFileData();
        AddPictures(live);
        var previous = new RecoveryDiary(live.Database);
        var pending = live.Store.PreparePreview(1);
        CreateVersionTwelve(live.Backup);
        if (!legacy)
            _ = new OrchidStore(live.Backup);
        var events = ReadEvents(live.Backup);
        var source = File.ReadAllBytes(live.Backup);

        var (_, safety) = live.Store.Recover(live.Backup, replace: true);

        Assert.NotNull(safety);
        AssertPreserved(live.Database, events);
        Assert.Null(pending());
        Assert.ThrowsAny<IOException>(() => live.Store.Original(1));
        AssertNoDebris(live.Database);
        Assert.Equal(source, File.ReadAllBytes(live.Backup));
        new OrchidStore(live.Database).Recover(safety, replace: true);
        previous.AssertRecovered(live.Database);
        AssertNoDebris(live.Database);
    }

    [Fact]
    public void RecoveringTheSameDiaryTwiceDoesNotReuseKeysOrPublishAStalePreviewForAMatchingId()
    {
        using var live = new PhotoFileData();
        AddPictures(live);
        var source = Destination(live.Database);
        live.Store.SavePortable(source);
        var expected = new RecoveryDiary(live.Database);
        var stale = live.Store.PreparePreview(1);

        live.Store.Recover(source, replace: true);
        Assert.Null(stale());
        expected.AssertRecovered(live.Database);
        var first = new RecoveryDiary(live.Database);
        var queued = live.Store.PreparePreview(1);
        live.Store.Recover(source, replace: true);

        Assert.Null(queued());
        first.AssertRecovered(live.Database);
        expected.AssertRecovered(live.Database);
        AssertNoDebris(live.Database);
        Assert.Equal(2, Files(RecoveryFolder(live.Database)).Length);
    }

    [Fact]
    public void AnUnavailablePreviewAfterCommitCanBeRebuiltWithoutRecoveringTheCollectionTwice()
    {
        using var live = new PhotoFileData();
        AddPictures(live);
        var (source, expected) = Incoming(live.Database);
        var (_, safety) = live.Store.Recover(source, replace: true);
        Assert.NotNull(safety);
        var saved = live.Rows();
        var original = live.Store.Original(2);
        if (Directory.Exists(live.Optimized))
            Directory.Delete(live.Optimized, recursive: true);
        File.WriteAllText(live.Optimized, "Blocked");

        AssertRetry(Assert.ThrowsAny<IOException>(() => live.Store.Preview(2)));
        Assert.Equal(saved, live.Rows());
        Assert.Equal(Camera(6), File.ReadAllBytes(original));
        Assert.Equal("Blocked", File.ReadAllText(live.Optimized));
        File.Delete(live.Optimized);
        var reopened = new OrchidStore(live.Database);
        AssertPicture(reopened.Preview(2), 48, 64, "BBRR");
        Assert.Equal(saved, live.Rows());
        Assert.Equal(safety, Assert.Single(Files(RecoveryFolder(live.Database))));
        expected.AssertRecovered(live.Database);
        AssertNoDebris(live.Database);
    }

    [Fact]
    public void ArchiveOnlyCollectionsWithEmptyAlbumsStillGetAFullPortableUndo()
    {
        using var live = new PhotoFileData();
        Assert.True(live.Store.Archive(5, "Other", null, "First"));
        Assert.True(live.Store.Archive(17, "Sold", "2024", "Second"));
        Assert.Empty(live.Store.List());
        var before = new DiarySnapshot(live.Database);
        var (source, expected) = Incoming(live.Database);

        Assert.ThrowsAny<IOException>(() => live.Store.Recover(source));
        var (_, safety) = live.Store.Recover(source, replace: true);

        Assert.NotNull(safety);
        before.AssertPackage(safety);
        expected.AssertRecovered(live.Database);
    }
}
