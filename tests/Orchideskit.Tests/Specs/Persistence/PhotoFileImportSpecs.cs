using System.Globalization;
using Orchideskit.Tests.Harness;
using SkiaSharp;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;

namespace Orchideskit.Tests.Specs.Persistence;

public sealed class PhotoFileImportSpecs
{
    [Theory]
    [InlineData(SKEncodedImageFormat.Jpeg, "bloom.jpg")]
    [InlineData(SKEncodedImageFormat.Png, "bloom.png")]
    [InlineData(SKEncodedImageFormat.Webp, "bloom.webp")]
    [InlineData(SKEncodedImageFormat.Png, "bloom.jpg")]
    [InlineData(SKEncodedImageFormat.Webp, "bloom.txt")]
    public void ReadableContentSurvivesDeletingTheDownloadAndReopeningOffline(SKEncodedImageFormat format, string name)
    {
        using var diary = new PhotoFileData();
        var bytes = Picture(format);
        var path = diary.Download(name, bytes);
        var choice = Assert.Single(diary.Store.Inspect(5, null, path));
        Assert.Equal(path, choice.Path);
        Assert.Null(choice.Problem);
        Assert.Null(choice.CaptureDate);
        Assert.False(choice.Duplicate);

        var id = Assert.Single(diary.Store.Import(5, null, [(path, "2024-05", "Léa’s first bloom")]));
        Assert.Equal(bytes, File.ReadAllBytes(path));
        File.Delete(path);
        var reopened = new OrchidStore(diary.Database);
        var row = Assert.Single(diary.Rows());
        Assert.Equal(id, row.Id);
        Assert.Equal(5L, row.Orchid);
        Assert.Equal(5L, row.Main);
        Assert.Null(row.Event);
        Assert.Equal("2024-05", row.Date);
        Assert.Equal("Léa’s first bloom", row.Caption);
        Assert.DoesNotContain("bloom", Path.GetFileName(Assert.Single(Files(diary.Originals))), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("bloom", Path.GetFileName(Assert.Single(Files(diary.Optimized))), StringComparison.OrdinalIgnoreCase);
        diary.AssertCopies(reopened, row, bytes);
        Assert.Equal("Blue", Sql(diary.Database, "SELECT notes FROM orchids WHERE id = 5;"));
    }

    [Fact]
    public void SameNameFilesRemainDistinctInReviewOrderWithSeparateOriginalsAndPreviews()
    {
        using var diary = new PhotoFileData();
        var first = Picture();
        var second = Camera();
        var a = diary.Download(Path.Combine("Phone", "Vanda.jpg"), first);
        var b = diary.Download(Path.Combine("Mail", "Vanda.jpg"), second);
        var review = diary.Store.Inspect(5, null, a, b);
        Assert.Equal([a, b], review.Select(item => item.Path));
        Assert.All(review, item => Assert.False(item.Duplicate));
        Assert.Equal("2024-02-29", review[1].CaptureDate);
        var ids = diary.Store.Import(5, null, [(a, null, ""), (b, "2023", "Bud")]);
        Directory.Delete(Path.Combine(diary.Folder, "Downloads"), recursive: true);

        var reopened = new OrchidStore(diary.Database);
        var rows = diary.Rows();
        Assert.Equal(ids, rows.Select(row => row.Id));
        Assert.Equal(["", "Bud"], rows.Select(row => row.Caption));
        Assert.Equal([null, "2023"], rows.Select(row => row.Date));
        Assert.Equal([5L, null], rows.Select(row => row.Main));
        Assert.Distinct(rows.Select(row => row.Key));
        Assert.Distinct(ids.Select(reopened.Original));
        Assert.Distinct(ids.Select(reopened.Preview));
        diary.AssertCopies(reopened, rows[0], first);
        diary.AssertCopies(reopened, rows[1], second);
    }

    [Fact]
    public void EventAttachmentsUseExactOwnerAndEventWithoutCopyingExifOrChangingPartialAndUnknownDates()
    {
        using var diary = new PhotoFileData();
        var before = ReadEvents(diary.Database);
        var bytes = Camera();
        var path = diary.Download("Bloom.jpg", bytes);
        long[] events = [41, 40, 42, 43, 44];
        foreach (var id in events)
            diary.Store.Import(id == 42 ? 17 : 5, id, [(path, null, "Petal")]);

        File.Delete(path);
        var reopened = new OrchidStore(diary.Database);
        Assert.Equal(before, ReadEvents(diary.Database));
        var rows = diary.Rows();
        Assert.Equal(events.Select(id => (long?)id), rows.Select(row => row.Event));
        Assert.Equal([5L, 5L, 17L, 5L, 5L], rows.Select(row => row.Orchid));
        Assert.All(rows, row =>
        {
            Assert.Null(row.Main);
            Assert.Null(row.Date);
            Assert.Equal("Petal", row.Caption);
            diary.AssertCopies(reopened, row, bytes);
        });
        Assert.Null(Sql(diary.Database, "PRAGMA foreign_key_check;"));
    }

    [Theory]
    [InlineData(5L, 42L, null)]
    [InlineData(5L, 999L, null)]
    [InlineData(999L, null, null)]
    [InlineData(5L, 40L, "2024-02-29")]
    [InlineData(5L, null, "2023-02-29")]
    [InlineData(5L, null, "9999")]
    public void InvalidOwnerEventOrDateCannotPublishAFileOrChangeHistory(long orchid, long? entry, string? date)
    {
        using var diary = new PhotoFileData();
        var before = ReadEvents(diary.Database);
        var path = diary.Download("bloom.jpg", Camera());
        Assert.ThrowsAny<ArgumentException>(() => diary.Store.Import(orchid, entry, [(path, date, "Bud")]));
        _ = new OrchidStore(diary.Database);
        Assert.Empty(diary.Rows());
        Assert.Empty(Files(diary.Root));
        Assert.Equal(before, ReadEvents(diary.Database));
        Assert.Equal(Camera(), File.ReadAllBytes(path));
    }

    [Fact]
    public void DuplicateReviewComparesOriginalBytesAcrossEventsButSeparatesAlbumsAndSameNameOrchids()
    {
        using var diary = new PhotoFileData();
        var original = Camera();
        var a = diary.Download("bloom.jpg", original);
        var b = diary.Download("renamed.png", original);
        var differentMetadata = diary.Download("later.jpg", Camera(1, "2024:03:01 00:01:02"));
        var selection = diary.Store.Inspect(5, 40, a, b, differentMetadata);
        Assert.Equal([false, true, false], selection.Select(item => item.Duplicate));
        var id = Assert.Single(diary.Store.Import(5, 40, [(a, null, "Before")]));
        Sql(diary.Database, "UPDATE photos SET quarter_turns = 1;");
        File.Delete(a);
        var reopened = new OrchidStore(diary.Database);
        Assert.True(Assert.Single(reopened.Inspect(5, 41, b)).Duplicate);
        Assert.False(Assert.Single(reopened.Inspect(5, 41, differentMetadata)).Duplicate);
        Assert.False(Assert.Single(reopened.Inspect(5, null, b)).Duplicate);
        Assert.False(Assert.Single(reopened.Inspect(17, 42, b)).Duplicate);
        var copy = Assert.Single(reopened.Import(5, 41, [(b, null, "After")]));
        Assert.NotEqual(id, copy);
        var rows = diary.Rows();
        Assert.Equal(["Before", "After"], rows.Select(row => row.Caption));
        Assert.Distinct(rows.Select(row => row.Key));
        Assert.NotEqual(reopened.Original(id), reopened.Original(copy));
        Assert.NotEqual(reopened.Preview(id), reopened.Preview(copy));
        File.Delete(reopened.Original(id));
        Assert.Equal(original, File.ReadAllBytes(reopened.Original(copy)));
        AssertPicture(reopened.Preview(copy));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReviewNamesUnreadableOrExcessiveImagesAndKeepsReadableFilesWithoutInventingDates(bool brokenPointer)
    {
        using var diary = new PhotoFileData();
        var malformed = brokenPointer ? BrokenExifPointer() : Camera(1, "2024:13:52 25:68:88");
        var a = diary.Download("bad-date.jpg", malformed);
        var b = diary.Download("broken.png", "this is not an image"u8.ToArray());
        var c = diary.Download("short.jpg", Camera()[..^100]);
        var d = diary.Download("too-large.jpg", ExcessiveDimensions());
        var e = diary.Download("plain.webp", Picture(SKEncodedImageFormat.Webp));
        File.SetLastWriteTimeUtc(e, new DateTime(2021, 2, 1, 0, 0, 0, DateTimeKind.Utc));
        var review = diary.Store.Inspect(5, null, a, b, c, d, e);
        Assert.Equal([a, b, c, d, e], review.Select(item => item.Path));
        Assert.Null(review[0].Problem);
        Assert.Null(review[4].Problem);
        Assert.All(review[1..4], item => Assert.False(string.IsNullOrWhiteSpace(item.Problem)));
        Assert.All(review, item => Assert.Null(item.CaptureDate));
        Assert.Empty(diary.Rows());
        Assert.Empty(Files(diary.Root));

        diary.Store.Import(5, null, [(a, null, "No date"), (e, null, "")]);
        var reopened = new OrchidStore(diary.Database);
        var rows = diary.Rows();
        Assert.Equal(["No date", ""], rows.Select(row => row.Caption));
        Assert.All(rows, row => Assert.Null(row.Date));
        diary.AssertCopies(reopened, rows[0], malformed);
        diary.AssertCopies(reopened, rows[1], File.ReadAllBytes(e));
    }

    [Fact]
    public void LargeSelectionRetainsEveryAcceptedCopyInOrderAcrossRestart()
    {
        using var diary = new PhotoFileData();
        var bytes = Picture();
        var files = Enumerable.Range(1, 100).Select(number =>
        {
            var name = string.Create(CultureInfo.InvariantCulture, $"Bloom-{number}.png");
            return (Path: diary.Download(name, bytes), ProfileDate: (string?)null, Caption: name);
        }).ToArray();
        var selected = diary.Store.Inspect(5, null, [.. files.Select(item => item.Path)]);
        Assert.Equal(files.Select(item => item.Path), selected.Select(item => item.Path));
        Assert.False(selected[0].Duplicate);
        Assert.All(selected[1..], item => Assert.True(item.Duplicate));
        var ids = diary.Store.Import(5, null, files);
        var reopened = new OrchidStore(diary.Database);
        var rows = diary.Rows();
        Assert.Equal(ids, rows.Select(row => row.Id));
        Assert.Equal(files.Select(item => item.Caption), rows.Select(row => row.Caption));
        Assert.Distinct(rows.Select(row => row.Key));
        Assert.Distinct(ids.Select(reopened.Original));
        Assert.All(rows, row => diary.AssertCopies(reopened, row, bytes));
    }
}
