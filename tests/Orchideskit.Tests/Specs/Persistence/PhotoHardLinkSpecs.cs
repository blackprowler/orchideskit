using System.Formats.Tar;
using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;

namespace Orchideskit.Tests.Specs.Persistence;

public sealed class PhotoHardLinkSpecs
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NeitherNameCanOpenOneDatabaseWithTwoDifferentPhotoRoots(bool useAlias)
    {
        using var diary = new PhotoFileData();
        ImportCameraPhoto(diary);
        var saved = Assert.Single(diary.Rows());
        var before = File.ReadAllBytes(diary.Database);
        var alias = HardLink(diary, diary.Database, "second.db");

        Assert.ThrowsAny<IOException>(() => new OrchidStore(useAlias ? alias : diary.Database));
        Assert.False(Directory.Exists(alias + ".files"));
        Assert.Equal(before, File.ReadAllBytes(alias));
        Assert.Equal(before, File.ReadAllBytes(diary.Database));

        File.Delete(alias);
        var reopened = new OrchidStore(diary.Database);
        Assert.Equal(saved, Assert.Single(diary.Rows()));
        diary.AssertCopies(reopened, saved, Camera());
    }

    [Fact]
    public void ImportRechecksTheDatabaseIfAnotherNameAppearsAfterOpening()
    {
        using var diary = new PhotoFileData();
        var source = diary.Download("phone.jpg", Camera());
        var before = File.ReadAllBytes(diary.Database);
        var alias = HardLink(diary, diary.Database, "second.db");

        AssertRetry(Assert.ThrowsAny<IOException>(() => diary.Store.Import(5, 40, [(source, null, "Bud")])));
        Assert.Equal(before, File.ReadAllBytes(alias));
        Assert.Equal(before, File.ReadAllBytes(diary.Database));
        Assert.Empty(Files(diary.Root));

        File.Delete(alias);
        diary.Store.Import(5, 40, [(source, null, "Bud")]);
        diary.AssertCopies(diary.Store, Assert.Single(diary.Rows()), Camera());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AManagedFileWithAnotherNameCannotBeOpenedEvenWhenItsBytesMatch(bool preview)
    {
        using var diary = new PhotoFileData();
        var id = ImportCameraPhoto(diary);
        var saved = Assert.Single(diary.Rows());
        var original = diary.Store.Original(id);
        var cached = diary.Store.Preview(id);
        var pixels = File.ReadAllBytes(cached);
        var alias = HardLink(diary, preview ? cached : original, "outside.jpg");

        AssertRetry(Assert.ThrowsAny<IOException>(() => preview ? diary.Store.Preview(id) : diary.Store.Original(id)));
        Assert.Equal(preview ? pixels : Camera(), File.ReadAllBytes(alias));
        Assert.Equal(Camera(), File.ReadAllBytes(original));
        Assert.Equal(pixels, File.ReadAllBytes(cached));
        Assert.Equal(saved, Assert.Single(diary.Rows()));

        File.Delete(alias);
        diary.AssertCopies(diary.Store, saved, Camera());
    }

    [Fact]
    public void QueuedPreviewCannotRebuildFromAnOriginalLinkedAfterPreparation()
    {
        using var diary = new PhotoFileData();
        var id = ImportCameraPhoto(diary);
        File.Delete(diary.Store.Preview(id));
        var rebuild = diary.Store.PreparePreview(id);
        var alias = HardLink(diary, diary.Store.Original(id), "outside.jpg");

        AssertRetry(Assert.ThrowsAny<IOException>(() => rebuild()));
        Assert.Empty(Files(diary.Optimized));
        Assert.Equal(Camera(), File.ReadAllBytes(alias));

        File.Delete(alias);
        diary.AssertCopies(diary.Store, Assert.Single(diary.Rows()), Camera());
    }

    [Fact]
    public void ReviewRejectsAnOutsideNameForAManagedOriginalButRecognizesAnIndependentDuplicate()
    {
        using var diary = new PhotoFileData();
        var source = diary.Download("phone.jpg", Camera());
        var id = Assert.Single(diary.Store.Import(5, null, [(source, null, "Keep")]));
        var alias = HardLink(diary, diary.Store.Original(id), "outside.jpg");

        var review = diary.Store.Inspect(5, null, alias, source);
        Assert.Equal([alias, source], review.Select(item => item.Path));
        Assert.False(string.IsNullOrWhiteSpace(review[0].Problem));
        Assert.False(review[0].Duplicate);
        Assert.Null(review[0].CaptureDate);
        Assert.Null(review[1].Problem);
        Assert.True(review[1].Duplicate);
        Assert.Equal(Camera(), File.ReadAllBytes(alias));

        File.Delete(alias);
        File.Copy(source, alias);
        var retry = Assert.Single(diary.Store.Inspect(5, null, alias));
        Assert.Null(retry.Problem);
        Assert.True(retry.Duplicate);
        Assert.Equal(id, Assert.Single(diary.Rows()).Id);
    }

    [Fact]
    public void ASourceLinkedAfterReviewRejectsTheWholeSelectionUntilUnlinked()
    {
        using var diary = new PhotoFileData();
        var first = diary.Download("first.png", Picture());
        var second = diary.Download("second.jpg", Camera());
        (string Path, string? ProfileDate, string Caption)[] files = [(first, null, "First"), (second, null, "Second")];
        Assert.All(diary.Store.Inspect(5, 40, first, second), item => Assert.Null(item.Problem));
        var alias = HardLink(diary, second, "outside.jpg");

        AssertRetry(Assert.ThrowsAny<IOException>(() => diary.Store.Import(5, 40, files)));
        Assert.Empty(diary.Rows());
        Assert.Empty(Files(diary.Root));
        Assert.Equal(Picture(), File.ReadAllBytes(first));
        Assert.Equal(Camera(), File.ReadAllBytes(second));
        Assert.Equal(Camera(), File.ReadAllBytes(alias));

        File.Delete(alias);
        var reopened = new OrchidStore(diary.Database);
        reopened.Import(5, 40, files);
        var rows = diary.Rows();
        Assert.Equal(["First", "Second"], rows.Select(row => row.Caption));
        diary.AssertCopies(reopened, rows[0], Picture());
        diary.AssertCopies(reopened, rows[1], Camera());
    }

    [Fact]
    public void APhotoFreeBackupCannotOverwriteAnOutsideNameForAnotherCollectionsOriginal()
    {
        using var diary = new PhotoFileData();
        diary.Store.Backup(diary.Backup);
        var other = new OrchidStore(diary.Backup);
        var original = diary.Store.Original(ImportCameraPhoto(diary));
        var alias = HardLink(diary, original, "destination.db");

        Assert.ThrowsAny<IOException>(() => other.Backup(alias, overwrite: true));
        Assert.Equal(Camera(), File.ReadAllBytes(alias));
        Assert.Equal(Camera(), File.ReadAllBytes(original));

        File.Delete(alias);
        other.Backup(alias, overwrite: true);
        Assert.Equal(other.ListAll(), new OrchidStore(alias).ListAll());
        diary.AssertCopies(diary.Store, Assert.Single(diary.Rows()), Camera());
    }

    [Fact]
    public void RecoveryRejectsALinkedBackupBeforeCreatingASafetyCopyOrReplacingTheDiary()
    {
        using var diary = new PhotoFileData();
        var previous = new OrchidStore(diary.Backup).Add("Earlier");
        var before = File.ReadAllBytes(diary.Backup);
        var live = diary.Store.ListAll();
        var alias = HardLink(diary, diary.Backup, "restore.db");
        var files = Files(diary.Folder).Order(StringComparer.Ordinal).ToArray();

        Assert.ThrowsAny<IOException>(() => diary.Store.Recover(alias, replace: true));
        Assert.Equal(live, diary.Store.ListAll());
        Assert.Equal(before, File.ReadAllBytes(alias));
        Assert.Equal(before, File.ReadAllBytes(diary.Backup));
        Assert.Equal(files, Files(diary.Folder).Order(StringComparer.Ordinal));

        File.Delete(alias);
        var (plants, safety) = diary.Store.Recover(diary.Backup, replace: true);
        Assert.Equal(previous, Assert.Single(plants));
        Assert.NotNull(safety);
        Assert.Equal(live, new OrchidStore(PortableBackupDriver.ExtractDatabase(safety)).ListAll());
    }

    private static long ImportCameraPhoto(PhotoFileData diary)
    {
        var source = diary.Download("phone.jpg", Camera());
        return Assert.Single(diary.Store.Import(5, null, [(source, null, "Keep")]));
    }

    // Let .NET create a real hard link from one in-memory entry inside this fixture.
    private static string HardLink(PhotoFileData diary, string existing, string name)
    {
        using var archive = new MemoryStream();
        using (var writer = new TarWriter(archive, leaveOpen: true))
            writer.WriteEntry(new PaxTarEntry(TarEntryType.HardLink, name)
            {
                LinkName = Path.GetRelativePath(diary.Folder, existing).Replace('\\', '/')
            });
        archive.Position = 0;
        TarFile.ExtractToDirectory(archive, diary.Folder, overwriteFiles: false);
        var alias = Path.Combine(diary.Folder, name);
        Assert.Null(new FileInfo(alias).LinkTarget);
        Assert.Equal(File.ReadAllBytes(existing), File.ReadAllBytes(alias));
        return alias;
    }
}
