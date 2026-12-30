using Orchideskit.Tests.Harness;
using SkiaSharp;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;

namespace Orchideskit.Tests.Specs.Persistence;

public sealed class PhotoFilePreviewSpecs
{
    [Theory]
    [InlineData((byte)1, "RGBY")]
    [InlineData((byte)2, "GRYB")]
    [InlineData((byte)3, "YBGR")]
    [InlineData((byte)4, "BYRG")]
    [InlineData((byte)5, "RBGY")]
    [InlineData((byte)6, "BRYG")]
    [InlineData((byte)7, "YGBR")]
    [InlineData((byte)8, "GYRB")]
    public void NormalAndMirroredCameraOrientationsAreAppliedOnceWithoutEnlargingSmallImages(byte orientation, string expected)
    {
        using var diary = new PhotoFileData();
        var bytes = Camera(orientation);
        var path = diary.Download("phone.jpg", bytes);
        var id = Assert.Single(diary.Store.Import(5, null, [(path, null, "")]));
        var preview = Assert.Single(Files(diary.Optimized));
        AssertPicture(preview, orientation < 5 ? 96 : 64, orientation < 5 ? 64 : 96, expected);
        Assert.Equal(bytes, File.ReadAllBytes(diary.Store.Original(id)));
    }

    [Fact]
    public void LargePhonePictureShrinksProportionallyWhileOriginalStaysFullSize()
    {
        using var diary = new PhotoFileData();
        var bytes = Picture(SKEncodedImageFormat.Jpeg, 4032, 3024);
        var path = diary.Download("phone.jpg", bytes);
        var id = Assert.Single(diary.Store.Import(5, null, [(path, "2024", "")]));
        var preview = diary.Store.Preview(id);
        using var image = SKBitmap.Decode(preview);
        Assert.NotNull(image);
        // The long-edge target is provisional until the two native measurements.
        Assert.InRange(image.Width, 2, 4031);
        Assert.InRange(Math.Abs(image.Width * 3 - image.Height * 4), 0, 2);
        AssertPicture(preview, image.Width, image.Height);
        var original = diary.Store.Original(id);
        Assert.Equal(bytes, File.ReadAllBytes(original));
        AssertPicture(original, 4032, 3024);
    }

    [Fact]
    public void OfflineReadsReuseThePreviewAndRebuildItFromTheOrientedCropThenClockwiseRotation()
    {
        using var diary = new PhotoFileData();
        var bytes = Camera(6);
        var path = diary.Download("bloom.jpg", bytes);
        var id = Assert.Single(diary.Store.Import(5, 41, [(path, null, "Side")]));
        File.Delete(path);
        var cached = Assert.Single(Files(diary.Optimized));
        File.SetLastWriteTimeUtc(cached, new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var stamp = File.GetLastWriteTimeUtc(cached);
        var reopened = new OrchidStore(diary.Database);
        Assert.Equal(cached, reopened.Preview(id));
        Assert.Equal(stamp, File.GetLastWriteTimeUtc(cached));
        AssertPicture(cached, 64, 96, "BRYG");

        Sql(diary.Database, """
            UPDATE photos SET crop_x = 0, crop_y = 0, crop_width = 64, crop_height = 48, quarter_turns = 1;
            """);
        var edited = reopened.Preview(id);
        AssertPicture(edited, 48, 64, "BBRR");
        File.Delete(edited);
        var latest = new OrchidStore(diary.Database);
        AssertPicture(latest.Preview(id), 48, 64, "BBRR");
        Assert.Equal(bytes, File.ReadAllBytes(latest.Original(id)));
        Assert.Equal(id, Assert.Single(diary.Rows()).Id);
        Assert.Single(Files(diary.Optimized));
        Assert.Equal(48L, Sql(diary.Database, "SELECT crop_height FROM photos WHERE quarter_turns = 1;"));
    }

    [Fact]
    public void PreviewWriteFailureKeepsCommittedOriginalAndRetryOnlyRebuildsTheDisplayCopy()
    {
        using var diary = new PhotoFileData();
        var bytes = Picture();
        var path = diary.Download("bloom.png", bytes);
        Directory.CreateDirectory(diary.Originals);
        File.WriteAllText(diary.Optimized, "Blocked");
        var id = Assert.Single(diary.Store.Import(5, null, [(path, "2023", "Roots")]));
        File.Delete(path);
        var reopened = new OrchidStore(diary.Database);
        var saved = Assert.Single(diary.Rows());
        Assert.Equal(bytes, File.ReadAllBytes(reopened.Original(id)));
        AssertRetry(Assert.ThrowsAny<IOException>(() => reopened.Preview(id)));
        Assert.Equal("Blocked", File.ReadAllText(diary.Optimized));
        File.Delete(diary.Optimized);
        AssertPicture(reopened.Preview(id));
        Assert.Equal(saved, Assert.Single(diary.Rows()));
        Assert.Single(Files(diary.Originals));
        Assert.Single(Files(diary.Optimized));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PreparedRecordWithNoOriginalCannotReuseFilesNamedAfterItsPhotoId(bool original)
    {
        using var diary = new PhotoFileData();
        Sql(diary.Database, """
            INSERT INTO photos (id, orchid_id, event_id, caption, file_key, sha256)
            VALUES (17, 5, 40, 'Missing', randomblob(16), randomblob(32));
            """);
        Directory.CreateDirectory(diary.Originals);
        Directory.CreateDirectory(diary.Optimized);
        var unrelated = Path.Combine(diary.Originals, "17.png");
        var stale = Path.Combine(diary.Optimized, "17.png");
        File.WriteAllBytes(unrelated, Picture());
        File.Copy(unrelated, stale);
        var reopened = new OrchidStore(diary.Database);

        var error = Assert.ThrowsAny<IOException>(() => original ? reopened.Original(17) : reopened.Preview(17));
        Assert.Contains("original", error.Message, StringComparison.OrdinalIgnoreCase);
        AssertRetry(error);
        Assert.Equal(Picture(), File.ReadAllBytes(unrelated));
        Assert.Equal(Picture(), File.ReadAllBytes(stale));
        Assert.Equal("Missing", Assert.Single(diary.Rows()).Caption);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MissingOrSubstitutedOriginalNeverReturnsTheCachedPreviewAsTheOriginal(bool substitute)
    {
        using var diary = new PhotoFileData();
        var path = diary.Download("phone.jpg", Camera());
        var id = Assert.Single(diary.Store.Import(5, null, [(path, null, "")]));
        var cache = diary.Store.Preview(id);
        var original = diary.Store.Original(id);
        File.Delete(path);
        if (substitute)
            File.WriteAllBytes(original, Picture());
        else
            File.Delete(original);
        var reopened = new OrchidStore(diary.Database);
        AssertPicture(cache);
        var error = Assert.ThrowsAny<IOException>(() => reopened.Original(id));
        Assert.Contains("original", error.Message, StringComparison.OrdinalIgnoreCase);
        AssertRetry(error);
        Assert.Equal(id, Assert.Single(diary.Rows()).Id);
        Assert.Equal(substitute, File.Exists(original));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void QueuedPreviewCannotPublishOrReturnStalePixelsAfterAnEditOrReuseOfTheId(bool replace)
    {
        using var diary = new PhotoFileData();
        var a = diary.Download("first.jpg", Camera(1));
        var b = diary.Download("second.jpg", Camera(3));
        var first = Assert.Single(diary.Store.Import(5, 40, [(a, null, "Old")]));
        diary.Store.Import(5, 40, [(b, null, "New")]);
        File.Delete(diary.Store.Preview(first));
        var pending = diary.Store.PreparePreview(first);
        if (replace)
        {
            // A different collection can have the same photo ID and different bytes.
            Sql(diary.Database, "DELETE FROM photos WHERE caption = 'Old'; UPDATE photos SET id = 1;");
        }
        else
            Sql(diary.Database, "UPDATE photos SET quarter_turns = 1 WHERE caption = 'Old';");

        var reopened = new OrchidStore(diary.Database);
        var current = reopened.Preview(first);
        var before = Files(diary.Optimized).Order(StringComparer.Ordinal).ToArray();
        Assert.Null(pending());
        Assert.Equal(before, Files(diary.Optimized).Order(StringComparer.Ordinal));
        AssertPicture(current, replace ? 96 : 64, replace ? 64 : 96, replace ? "YBGR" : "BRYG");
    }
}
