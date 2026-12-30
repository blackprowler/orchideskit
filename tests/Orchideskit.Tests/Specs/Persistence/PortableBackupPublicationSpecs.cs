using System.Formats.Tar;
using System.IO.Compression;
using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableBackupData;

namespace Orchideskit.Tests.Specs.Persistence;

public sealed class PortableBackupPublicationSpecs
{
    [Theory]
    [InlineData("interrupted")]
    [InlineData("disk full")]
    [InlineData("late journal")]
    [InlineData("lost original")]
    public void FailureBeforePublicationKeepsAUsablePreviousBackupAndRetryPublishesOnlyTheCompleteZip(string failure)
    {
        using var diary = new PhotoFileData();
        AddPictures(diary);
        var destination = Destination(diary.Database);
        var previous = PreviousBackup(destination);
        var snapshot = new DiarySnapshot(diary.Database);
        var photo = diary.Rows()[0];
        File.Delete(diary.Store.Preview(photo.Id));
        File.Copy(diary.Store.Original(photo.Id), Path.Combine(diary.Originals, "unrelated"));
        var live = LiveFiles(diary.Database);
        var reached = false;
        void Interrupt(string stage)
        {
            Assert.NotEqual(destination, stage);
            Assert.Equal(Path.GetDirectoryName(destination), Path.GetDirectoryName(stage));
            Assert.Equal(previous, File.ReadAllBytes(destination));
            snapshot.AssertPackage(stage);
            reached = true;
            BreakPublication(stage, destination, failure);
        }

        Assert.ThrowsAny<IOException>(() => diary.Store.SavePortable(destination, overwrite: true, staged: Interrupt));

        Assert.True(reached);
        if (failure == "late journal")
        {
            Assert.Equal("Busy", File.ReadAllText(destination + "-journal"));
            File.Delete(destination + "-journal");
        }
        var reopened = new OrchidStore(diary.Database);
        Assert.Equal(live, LiveFiles(diary.Database));
        Assert.Equal(destination, Assert.Single(Files(Path.GetDirectoryName(destination)!)));
        Assert.Equal(previous, File.ReadAllBytes(destination));
        var restored = new OrchidStore(diary.Backup).Recover(destination);
        Assert.Equal("Previous collection", Assert.Single(restored.Plants).Name);

        reopened.SavePortable(destination, overwrite: true);
        snapshot.AssertPackage(destination);
        Assert.Equal(destination, Assert.Single(Files(Path.GetDirectoryName(destination)!)));
        Assert.Equal(7, diary.Rows().Length);
        Assert.Equal(Camera(6), File.ReadAllBytes(reopened.Original(photo.Id)));
        Assert.True(File.Exists(reopened.Preview(photo.Id)));
        Assert.Equal(7, Files(diary.Optimized).Length);
    }

    private static void BreakPublication(string stage, string destination, string failure)
    {
        switch (failure)
        {
            case "interrupted":
                using (var file = File.OpenWrite(stage))
                    file.SetLength(file.Length / 2);
                return;
            case "disk full":
                // Deterministic ERROR_DISK_FULL at the staging boundary, without filling a host volume.
                throw new IOException("No space left on device.", unchecked((int)0x80070070));
            case "late journal":
                File.WriteAllText(destination + "-journal", "Busy");
                return;
            case "lost original":
                using (var zip = ZipFile.Open(stage, ZipArchiveMode.Update))
                    zip.Entries.First(e => e.FullName.StartsWith("originals/", StringComparison.Ordinal)).Delete();
                return;
            default:
                throw new ArgumentOutOfRangeException(nameof(failure));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WithoutConfirmationNeitherAnExistingFileNorALateArrivalCanBeOverwritten(bool late)
    {
        using var diary = new PhotoFileData();
        AddPictures(diary);
        var destination = Destination(diary.Database);
        if (!late)
            File.WriteAllText(destination, "Keep");
        var before = LiveFiles(diary.Database);

        Assert.ThrowsAny<IOException>(() => diary.Store.SavePortable(destination, staged: _ =>
        {
            if (late)
            {
                Assert.False(File.Exists(destination));
                File.WriteAllText(destination, "Keep");
            }
        }));

        Assert.Equal("Keep", File.ReadAllText(destination));
        Assert.Equal(before, LiveFiles(diary.Database));
        Assert.Equal(destination, Assert.Single(Files(Path.GetDirectoryName(destination)!)));
    }

    [Theory]
    [InlineData("originals", true)]
    [InlineData("optimized", false)]
    [InlineData("staging", true)]
    [InlineData("alias", false)]
    [InlineData("another collection", true)]
    [InlineData("database", true)]
    [InlineData("sidecar", false)]
    [InlineData("parent traversal", true)]
    public void NeitherModeMayPublishInsideManagedFilesOrOverAnActiveCollection(string location, bool includePhotos)
    {
        using var diary = new PhotoFileData();
        AddPictures(diary);
        var destination = location switch
        {
            "originals" => diary.Store.Original(diary.Rows()[0].Id),
            "optimized" => diary.Store.Preview(diary.Rows()[0].Id),
            "staging" => Path.Combine(diary.Root, "Staging", "copy.zip"),
            "alias" => Path.Combine(AliasOfOriginals(diary), "copy.zip"),
            "another collection" => Path.Combine(diary.Backup + ".files", "Photos", "Originals", "copy.zip"),
            "database" => diary.Database,
            "sidecar" => diary.Database + "-journal",
            "parent traversal" => Path.Combine(diary.Originals, "..", "Originals", "copy.zip"),
            _ => throw new ArgumentOutOfRangeException(nameof(location))
        };
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        var before = LiveFiles(diary.Database);
        var existing = File.Exists(destination);

        Assert.ThrowsAny<IOException>(() => diary.Store.SavePortable(destination, includePhotos, overwrite: existing));

        Assert.Equal(before, LiveFiles(diary.Database));
        Assert.Equal(existing, File.Exists(destination));
        Assert.Empty(Files(diary.Backup + ".files"));
    }

    private static string AliasOfOriginals(PhotoFileData diary)
    {
        if (OperatingSystem.IsWindows())
            return Path.Combine(diary.Folder, "COLLECTION.DB.FILES", "Photos", "Originals");
        var alias = Path.Combine(diary.Folder, "elsewhere");
        Directory.CreateSymbolicLink(alias, diary.Originals);
        return alias;
    }

    [Fact]
    public void AnOriginalLinkedAfterTheSnapshotCannotBeCapturedUntilItIsIndependentAgain()
    {
        using var diary = new PhotoFileData();
        AddPictures(diary);
        var destination = Destination(diary.Database);
        var snapshot = new DiarySnapshot(diary.Database);
        var original = diary.Store.Original(Assert.Single(diary.Rows(), p => p.Event == 41).Id);
        var alias = Path.Combine(diary.Folder, "outside");
        var before = LiveFiles(diary.Database);

        var error = Assert.ThrowsAny<IOException>(() => diary.Store.ObserveSnapshot(destination,
            () => Link(diary.Folder, original)));

        AssertRetry(error);
        Assert.Equal(Camera(6), File.ReadAllBytes(alias));
        Assert.Equal(before, LiveFiles(diary.Database));
        Assert.Empty(Files(Path.GetDirectoryName(destination)!));
        File.Delete(alias);
        diary.Store.SavePortable(destination);
        snapshot.AssertPackage(destination);
    }

    [Fact]
    public void NeitherPublicationNorCleanupCanMoveOrDeleteALinkedStagingFile()
    {
        using var diary = new PhotoFileData();
        AddPictures(diary);
        var destination = Destination(diary.Database);
        var previous = PreviousBackup(destination);
        var snapshot = new DiarySnapshot(diary.Database);
        var alias = Path.Combine(diary.Folder, "outside");
        string? linkedStage = null;

        var error = Assert.ThrowsAny<IOException>(() => diary.Store.SavePortable(destination, overwrite: true,
            staged: stage =>
            {
                linkedStage = stage;
                Link(diary.Folder, stage);
            }));

        AssertRetry(error);
        Assert.NotNull(linkedStage);
        Assert.Equal(previous, File.ReadAllBytes(destination));
        snapshot.AssertPackage(linkedStage);
        Assert.Equal(File.ReadAllBytes(linkedStage), File.ReadAllBytes(alias));
        File.Delete(alias);
        diary.Store.SavePortable(destination, overwrite: true);
        snapshot.AssertPackage(destination);
    }

    [Theory]
    [InlineData("database")]
    [InlineData("original")]
    [InlineData("destination")]
    [InlineData("late destination")]
    public void AnExtraNameBlocksUseAndPublicationUntilItIsRemoved(string linked)
    {
        using var diary = new PhotoFileData();
        AddPictures(diary);
        var destination = Destination(diary.Database);
        var previous = PreviousBackup(destination);
        var snapshot = new DiarySnapshot(diary.Database);
        var source = linked switch
        {
            "database" => diary.Database,
            "original" => diary.Store.Original(diary.Rows()[0].Id),
            _ => destination
        };
        var before = LiveFiles(diary.Database);
        var bytes = File.ReadAllBytes(source);
        var alias = Path.Combine(diary.Folder, "outside");
        if (linked != "late destination")
            Link(diary.Folder, source);

        var error = Assert.ThrowsAny<IOException>(() => diary.Store.SavePortable(destination, overwrite: true,
            staged: _ =>
            {
                if (linked == "late destination")
                    Link(diary.Folder, source);
            }));

        AssertRetry(error);
        Assert.Equal(bytes, File.ReadAllBytes(alias));
        Assert.Equal(bytes, File.ReadAllBytes(source));
        Assert.Equal(previous, File.ReadAllBytes(destination));
        Assert.Equal(before, LiveFiles(diary.Database));
        File.Delete(alias);
        new OrchidStore(diary.Database).SavePortable(destination, overwrite: true);
        snapshot.AssertPackage(destination);
    }

    // Use the same portable, real hard-link fixture as PhotoHardLinkSpecs.
    private static void Link(string folder, string source)
    {
        using var archive = new MemoryStream();
        using (var writer = new TarWriter(archive, leaveOpen: true))
            writer.WriteEntry(new PaxTarEntry(TarEntryType.HardLink, "outside")
            {
                LinkName = Path.GetRelativePath(folder, source).Replace('\\', '/')
            });
        archive.Position = 0;
        TarFile.ExtractToDirectory(archive, folder, overwriteFiles: false);
        Assert.Null(new FileInfo(Path.Combine(folder, "outside")).LinkTarget);
    }
}
