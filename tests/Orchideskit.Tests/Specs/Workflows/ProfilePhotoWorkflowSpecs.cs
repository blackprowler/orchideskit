using Orchideskit.Tests.Harness;
using SkiaSharp;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableBackupData;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class ProfilePhotoWorkflowSpecs
{
    [Fact]
    public Task OnlyTheChosenVandaShowsThePhotoOfflineAndRebuildsItsPreviewWithoutCreatingHistory() =>
        CollectionAppDriver.RunWithSetupAsync(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            var before = app.VisibleOrchids.ToArray();
            var source = Download(db, "Léa.jpg", Camera(6));
            await app.SelectOrchidAsync(5);
            await app.ReviewPhotosAsync(source);
            app.SetPhotoDraft(0, caption: "Chipped pot in May");
            await app.AddReviewedPhotosAsync(1);
            await app.AssertAlbumAsync(("29 February 2024", "Chipped pot in May"));
            await app.ReturnToProfileAsync();
            Assert.Empty(app.TimelineEntries);
            Assert.Equal(Camera(6), await File.ReadAllBytesAsync(source));
            AssertOriginals(db, Camera(6));
            var photo = Assert.Single(Rows(db));
            Assert.Equal(5L, photo.Orchid);
            Assert.Equal(5L, photo.Main);
            Assert.Null(photo.Event);

            var preview = Assert.Single(Files(PreviewsFor(db)));
            await app.ReopenAsync(_ =>
            {
                File.Delete(source);
                File.Delete(preview);
            });
            Assert.Equal(before, app.VisibleOrchids);
            await app.SelectOrchidAsync(5);
            await app.AssertAlbumAsync(("29 February 2024", "Chipped pot in May"));
            await app.ReturnToProfileAsync();
            AssertPicture(preview, 64, 96, "BRYG");
            Assert.Empty(app.TimelineEntries);
            await app.SelectOrchidAsync(17);
            app.AssertEmptyProfileAlbum();
            Assert.DoesNotContain("Chipped pot in May", app.VisibleProfileText);
            Assert.Empty(app.TimelineEntries);
            Assert.Empty(ReadEvents(db));
            AssertOriginals(db, Camera(6));
        });

    [Fact]
    public Task AcceptOverrideEnterOrLeaveUnknownPerFileAndKeepTheFirstAcceptedPhotoMainDespiteDateOrder() =>
        CollectionAppDriver.RunWithSetupAsync(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            var broken = Download(db, "broken.jpg", [1, 2]);
            var first = Download(db, "first.jpg", Camera());
            var second = Download(db, "second.jpg", Camera(capture: "2021:06:01 00:01:02"));
            var third = Download(db, "third.jpg", BrokenExifPointer());
            var fourth = Download(db, "fourth.webp", Picture(SKEncodedImageFormat.Webp));
            File.SetLastWriteTimeUtc(fourth, new DateTime(2019, 2, 1, 12, 0, 0, DateTimeKind.Utc));
            await app.SelectOrchidAsync(5);
            await app.ReviewPhotosAsync(broken, first, second, third, fourth);
            app.AssertUnreadablePhoto(0);
            app.AssertPhotoDraft(1, "2024-02-29", "");
            app.AssertPhotoDraft(2, "2021-06-01", "");
            app.AssertPhotoDraft(3, "", "");
            app.AssertPhotoDraft(4, "", "");
            app.SetPhotoDraft(1, caption: "First");
            app.SetPhotoDraft(2, "2024-05", "Second");
            app.SetPhotoDraft(3, "2024-05", "Third");
            await app.AddReviewedPhotosAsync(4);
            await app.ReopenAsync();
            await app.SelectOrchidAsync(5);
            await app.AssertAlbumAsync(("May 2024", "Second"), ("May 2024", "Third"),
                ("29 February 2024", "First"), ("Date unknown", ""));
            var rows = Rows(db);
            Assert.Equal(["2024-02-29", "2024-05", "2024-05", null], rows.Select(row => row.Date));
            Assert.Equal(["First", "Second", "Third", ""], rows.Select(row => row.Caption));
            Assert.Equal([5L, null, null, null], rows.Select(row => row.Main));
            AssertOriginals(db, Camera(), Camera(capture: "2021:06:01 00:01:02"),
                BrokenExifPointer(), Picture(SKEncodedImageFormat.Webp));
        });

    [Fact]
    public Task AddingAnotherPhotoAfterRecordingABloomLeavesBothPicturesOnTheProfile() =>
        CollectionAppDriver.RunWithSetupAsync(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            await app.SelectOrchidAsync(5);
            await app.ReviewPhotosAsync(Download(db, "roots.png", Picture()));
            await app.AddReviewedPhotosAsync(1);
            var first = Assert.Single(Rows(db));
            await app.RecordBloomAfterPhotosAsync("2022-05", "Two flowers");
            var bloom = Assert.Single(app.TimelineEntries);
            var events = ReadEvents(db);
            await app.ReviewPhotosAsync(Download(db, "leaves.jpg", Camera()));
            await app.AddReviewedPhotosAsync(1);
            await app.ReopenAsync();
            await app.SelectOrchidAsync(5);
            await app.AssertAlbumAsync(("29 February 2024", ""), ("Date unknown", ""));
            await app.ReturnToProfileAsync();
            Assert.Equal(bloom, Assert.Single(app.TimelineEntries));
            Assert.Equal("2022-05", bloom.Date);
            Assert.Equal(events, ReadEvents(db));
            var photos = Rows(db);
            Assert.Equal(first, photos[0]);
            Assert.All(photos, photo =>
            {
                Assert.Null(photo.Event);
                Assert.Equal(5L, photo.Orchid);
            });
            AssertOriginals(db, Picture(), Camera());
        });

    [Fact]
    public Task CancelThePickerThenAnUnreadableSelectionAndRetryWithoutLosingAnOpenNameDraft() =>
        CollectionAppDriver.RunWithSetupAsync(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            var broken = Download(db, "torn.png", [1, 2, 3]);
            var valid = Download(db, "orchid.png", Picture());
            var before = LiveFiles(db);
            await app.SelectOrchidAsync(5);
            app.DraftOrchidName("Unsaved Phalaenopsis");
            await app.CancelPhotoPickerAsync();
            Assert.Equal(before, LiveFiles(db));
            await app.ReviewPhotosAsync(broken);
            app.AssertUnreadablePhoto(0);
            app.AssertNoPhotoToSave();
            await app.CancelPhotosAsync();
            Assert.Equal("Unsaved Phalaenopsis", app.AddDraft);
            Assert.Equal(before, LiveFiles(db));
            await app.ReviewPhotosAsync(valid);
            await app.AddReviewedPhotosAsync(1);
            AssertOriginals(db, Picture());
            Assert.Equal(new byte[] { 1, 2, 3 }, await File.ReadAllBytesAsync(broken));
            Assert.Equal(Picture(), await File.ReadAllBytesAsync(valid));
        });

    [Fact]
    public Task CancelMixedReviewThenSaveEachReadableFileOnceWithoutTreatingMatchingNamesAsDuplicates() =>
        CollectionAppDriver.RunWithSetupAsync(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            var a = Download(db, "spring/bloom.jpg", Camera());
            var bad = Download(db, "lost.webp", [7]);
            var b = Download(db, "summer/bloom.jpg", Camera(3));
            var before = LiveFiles(db);
            await app.SelectOrchidAsync(5);
            await app.ReviewPhotosAsync(a, bad, b);
            app.AssertUnreadablePhoto(1);
            app.AssertDuplicateChoices();
            app.SetPhotoDraft(0, caption: "Discard this");
            await app.CancelPhotosAsync(escape: true);
            Assert.Equal(before, LiveFiles(db));

            await app.ReviewPhotosAsync(a, bad, b);
            app.AssertPhotoDraft(0, "2024-02-29", "");
            app.AssertDuplicateChoices();
            app.SetPhotoDraft(2, caption: "Later");
            await app.AddReviewedPhotosAsync(2);
            await app.ReopenAsync();
            await app.SelectOrchidAsync(5);
            await app.AssertAlbumAsync(("29 February 2024", ""), ("29 February 2024", "Later"));
            AssertOriginals(db, Camera(), Camera(3));
            Assert.Equal(Camera(), await File.ReadAllBytesAsync(a));
            Assert.Equal(Camera(3), await File.ReadAllBytesAsync(b));
            Assert.Equal(new byte[] { 7 }, await File.ReadAllBytesAsync(bad));
        });

    [Fact]
    public Task SkipARenamedRepeatThenOptInAcrossImportsAndEditOnlyTheAcceptedCopy() =>
        CollectionAppDriver.RunWithSetupAsync(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            var first = Download(db, "first.jpg", Camera());
            var repeat = Download(db, "renamed.jpg", Camera());
            await app.SelectOrchidAsync(5);
            await app.ReviewPhotosAsync(first, repeat);
            app.AssertDuplicateChoices(1);
            app.SetPhotoDraft(0, caption: "First");
            await app.AddReviewedPhotosAsync(1);
            var original = Assert.Single(Rows(db));
            await app.ReopenAsync();
            await app.SelectOrchidAsync(5);
            await app.ReviewPhotosAsync(repeat, first);
            app.AssertDuplicateChoices(0, 1);
            app.AssertNoPhotoToSave();
            app.IncludeDuplicate(0);
            app.SetPhotoDraft(0, caption: "Another");
            await app.AddReviewedPhotosAsync(1);
            await app.AssertAlbumAsync(("29 February 2024", "First"), ("29 February 2024", "Another"));
            await app.EditPhotoAsync(1);
            app.SetPhotoDraft(0, caption: "Léa’s flowers");
            await app.SavePhotoChangesAsync();
            await app.ReturnToProfileAsync();
            await app.ReopenAsync();
            await app.SelectOrchidAsync(5);
            await app.AssertAlbumAsync(("29 February 2024", "First"), ("29 February 2024", "Léa’s flowers"));
            Assert.Equal(original, Rows(db)[0]);
            AssertOriginals(db, Camera(), Camera());
        });

    [Fact]
    public Task ARepeatInEventPhotosAndAnotherVandaDoesNotWarnOnThisEmptyProfile() =>
        CollectionAppDriver.RunWithSetupAsync(db =>
        {
            SeedPair(db);
            var store = new OrchidStore(db);
            var bloom = Assert.IsType<long>(store.SaveEvent(5, new(null, "Bloom", null, "Undated")));
            var file = Download(db, "original.jpg", Camera());
            store.Import(5, bloom, [(file, null, "On Bloom")]);
            store.Import(17, null, [(file, "2018", "On the other Vanda")]);
        }, async app =>
        {
            var db = app.DatabasePath;
            var earlier = Rows(db);
            var events = ReadEvents(db);
            await app.SelectOrchidAsync(5);
            await app.ReviewPhotosAsync(Download(db, "again.jpg", Camera()));
            app.AssertDuplicateChoices();
            await app.AddReviewedPhotosAsync(1);
            await app.ReopenAsync();
            await app.SelectOrchidAsync(5);
            await app.AssertAlbumAsync(("29 February 2024", ""));
            await app.ReturnToProfileAsync();
            Assert.Null(Assert.Single(app.TimelineEntries).Date);
            Assert.Equal(events, ReadEvents(db));
            Assert.Equal(earlier, Rows(db)[..2]);
            Assert.Equal(5L, Rows(db)[2].Main);
            AssertOriginals(db, Camera(), Camera(), Camera());
        });
}
