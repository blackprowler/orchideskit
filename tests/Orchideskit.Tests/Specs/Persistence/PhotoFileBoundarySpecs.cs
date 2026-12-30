using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;

namespace Orchideskit.Tests.Specs.Persistence;

public sealed class PhotoFileBoundarySpecs
{
    [Theory]
    [InlineData("")]
    [InlineData("Photos/Originals")]
    [InlineData("Photos/Optimized")]
    [InlineData("Staging")]
    [InlineData("Photos/../Photos/Originals")]
    public void EvenAPhotoFreeBackupCannotOverwriteAnythingInsideManagedFiles(string subfolder)
    {
        using var diary = new PhotoFileData();
        var saved = new OrchidStore(diary.Backup).Add("Earlier");
        var folder = Path.Combine(diary.Root, subfolder);
        Directory.CreateDirectory(folder);
        var destination = Path.Combine(folder, "previous.db");
        File.Copy(diary.Backup, destination);
        var before = File.ReadAllBytes(destination);

        Assert.ThrowsAny<IOException>(() => diary.Store.Backup(destination, overwrite: true));
        Assert.Equal(before, File.ReadAllBytes(destination));
        Assert.Equal(saved.Name, Sql(destination, "SELECT name FROM orchids;"));
        Assert.Single(Files(diary.Root));
    }

    [Fact]
    public void DirectoryAliasesCannotHideAManagedBackupDestination()
    {
        using var diary = new PhotoFileData();
        Directory.CreateDirectory(diary.Originals);
        var alias = Path.Combine(diary.Folder, "COLLECTION.DB.FILES", "Photos", "Originals");
        if (!OperatingSystem.IsWindows())
        {
            alias = Path.Combine(diary.Folder, "Elsewhere");
            Directory.CreateSymbolicLink(alias, diary.Originals);
        }
        var destination = Path.Combine(alias, "copy.db");
        Assert.True(Directory.Exists(alias));
        Assert.ThrowsAny<IOException>(() => diary.Store.Backup(destination));
        Assert.Empty(Files(diary.Root));
    }

    [Fact]
    public void ASeparateDatabaseCannotPublishOverAnotherCollectionsManagedFiles()
    {
        using var diary = new PhotoFileData();
        Directory.CreateDirectory(diary.Optimized);
        var path = Path.Combine(diary.Optimized, "old.db");
        File.WriteAllText(path, "Keep");
        var other = new OrchidStore(Path.Combine(diary.Folder, "other.db"));
        other.Add("Other");
        Assert.ThrowsAny<IOException>(() => other.Backup(path, overwrite: true));
        Assert.Equal("Keep", File.ReadAllText(path));
        Assert.Single(Files(diary.Root));
    }

    [Fact]
    public void TwoDatabasesInOneFolderKeepIndependentFilesEvenWithMatchingPlantAndPhotoIds()
    {
        using var diary = new PhotoFileData();
        var otherPath = Path.Combine(diary.Folder, "Léa’s backup.db");
        diary.Store.Backup(otherPath);
        var a = diary.Download("first.jpg", Camera(1));
        var b = diary.Download("second.jpg", Camera(3));
        var first = Assert.Single(diary.Store.Import(5, null, [(a, null, "First")]));
        var other = new OrchidStore(otherPath);
        var second = Assert.Single(other.Import(5, null, [(b, null, "Second")]));
        Assert.Equal(first, second);
        var root = Path.Combine(otherPath + ".files", "Photos");
        Assert.Equal(Path.Combine(root, "Originals"), Path.GetDirectoryName(other.Original(second)));
        Assert.Equal(Path.Combine(root, "Optimized"), Path.GetDirectoryName(other.Preview(second)));
        Assert.Equal(File.ReadAllBytes(b), File.ReadAllBytes(other.Original(second)));
        AssertPicture(other.Preview(second), 96, 64, "YBGR");
        File.Delete(other.Original(second));
        File.Delete(other.Preview(second));
        diary.AssertCopies(new OrchidStore(diary.Database), Assert.Single(diary.Rows()), File.ReadAllBytes(a));
    }

    [Fact]
    public void RedirectedOrBlockedOriginalsCannotEscapeTheCollectionAndRetryOnlyWritesInsideTheRealFolder()
    {
        using var diary = new PhotoFileData();
        var path = diary.Download("source.png", Picture());
        var outside = Directory.CreateDirectory(Path.Combine(diary.Folder, "Recovery backups"));
        var safety = Path.Combine(outside.FullName, "Keep.db");
        diary.Store.Backup(safety);
        var before = File.ReadAllBytes(safety);
        Directory.CreateDirectory(Path.Combine(diary.Root, "Photos"));
        if (OperatingSystem.IsWindows())
            File.WriteAllText(diary.Originals, "Blocked");
        else
            Directory.CreateSymbolicLink(diary.Originals, outside.FullName);

        Assert.ThrowsAny<IOException>(() => diary.Store.Import(5, 40, [(path, null, "Bloom")]));
        Assert.Empty(diary.Rows());
        Assert.Equal(before, File.ReadAllBytes(safety));
        Assert.Single(outside.GetFiles());
        if (OperatingSystem.IsWindows())
        {
            Assert.Equal("Blocked", File.ReadAllText(diary.Originals));
            File.Delete(diary.Originals);
        }
        else
            Directory.Delete(diary.Originals);
        var reopened = new OrchidStore(diary.Database);
        reopened.Import(5, 40, [(path, null, "Bloom")]);
        diary.AssertCopies(reopened, Assert.Single(diary.Rows()), File.ReadAllBytes(path));
        Assert.Single(outside.GetFiles());
    }
}
