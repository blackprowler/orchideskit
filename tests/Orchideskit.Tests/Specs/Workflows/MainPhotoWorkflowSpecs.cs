using Orchideskit.Tests.Harness;
using Orchideskit.Tests.Specs.Persistence;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableBackupData;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class MainPhotoWorkflowSpecs
{
    [Fact]
    public Task SwitchingBetweenSameNamePlantsWhileTheFirstMainIsLoadingNeverShowsTheOtherSquare() =>
        MainPhotoSkia.RunAsync(SwitchWhileLoadingAsync);

    private static Task SwitchWhileLoadingAsync() =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var records = Rows(db);
            await app.OpenPhotoProfileByKeyboardAsync(17);
            await app.AssertMainPixelsAsync(96, 64, "RGBY");
            foreach (var row in records.Where(row => row.Main.HasValue))
                File.Delete(Path.Combine(PreviewsFor(db), row.Key + ".jpg"));
            await app.HoldPreviewPublicationAsync(async () =>
            {
                await app.OpenPhotoProfileByKeyboardAsync(5);
                await app.AssertWaitingForMainAsync();
                await app.OpenPhotoProfileByKeyboardAsync(17);
                await app.AssertWaitingForMainAsync();
            });
            await app.AssertMainPixelsAsync(96, 64, "RGBY");
            await app.OpenPhotoProfileByKeyboardAsync(5);
            await app.AssertMainPixelsAsync(32, 48, "BRYG");
            Assert.Equal(records, Rows(db));
        }, entryPoint: typeof(SkiaPhotoReview));

    [Fact]
    public Task TheSquareFollowsTheFirstAcceptedPictureThenTheChoiceAcrossImportsSwitchesAndRestart() =>
        MainPhotoSkia.RunAsync(ChooseAndReopenAsync);

    private static Task ChooseAndReopenAsync() =>
        CollectionAppDriver.RunWithSetupAsync(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            var other = Download(db, "other.jpg", Camera(3));
            app.OpenStore().Import(17, null, [(other, null, "White basket")]);
            var broken = Download(db, "unreadable.png", [1, 2]);
            var first = Download(db, "first.jpg", Camera(6));
            var second = Download(db, "second.png", Picture(width: 320, height: 180));
            await app.OpenPhotoProfileByKeyboardAsync(5);
            await app.ReviewPhotosByKeyboardAsync([broken, first, second]);
            app.AssertUnreadablePhoto(0);
            app.SetPhotoDraft(1, "2022", "Chipped pot");
            app.SetPhotoDraft(2, "2023", "Whole plant");
            await app.AddReviewedPhotosAsync(2, keyboard: true);
            var rows = Rows(db);
            var a = rows[1].Id;
            var b = rows[2].Id;
            await app.AssertMainPixelsAsync(64, 96, "BRYG");
            await app.OpenProfileAlbumAsync(a, [b, a], keyboard: true);
            await app.ChooseMainAsync(b, keyboard: true);
            await app.AssertProfileAlbumAsync(b, b, a);
            await app.ReturnToProfileAsync(keyboard: true);
            await app.AssertMainPixelsAsync(320, 180, "RGBY");
            await app.ReviewPhotosByKeyboardAsync([Download(db, "later.jpg", Camera())]);
            await app.AddReviewedPhotosAsync(1, keyboard: true);
            await app.AssertMainPixelsAsync(320, 180, "RGBY");
            await app.OpenPhotoProfileByKeyboardAsync(17);
            await app.AssertMainPixelsAsync(96, 64, "YBGR");
            await app.OpenPhotoProfileByKeyboardAsync(5);
            await app.AssertMainPixelsAsync(320, 180, "RGBY");

            await app.ReopenAsync();
            await app.OpenPhotoProfileByKeyboardAsync(5);
            await app.AssertMainPixelsAsync(320, 180, "RGBY");
            var later = Rows(db)[^1];
            await app.OpenProfileAlbumAsync(b, [later.Id, b, a], keyboard: true);
            await app.ChooseMainAsync(a, keyboard: true);
            await app.ReturnToProfileAsync(keyboard: true);
            await app.AssertMainPixelsAsync(64, 96, "BRYG");
            Assert.Equal(rows.Append(later), Rows(db));
            Assert.Null(later.Main);
        }, entryPoint: typeof(SkiaPhotoReview));

    [Theory]
    [InlineData(720, 600, false, false)]
    [InlineData(720, 600, false, true)]
    [InlineData(720, 600, true, false)]
    [InlineData(720, 600, true, true)]
    [InlineData(1280, 800, false, false)]
    [InlineData(1280, 800, false, true)]
    [InlineData(1280, 800, true, false)]
    [InlineData(1280, 800, true, true)]
    public Task TheSquareAndSeparateAlbumKeepIdentityAndReturnFocusSearchAndReadingPositionAtLargerText(
        int width, int height, bool dark, bool keyboard) =>
        CollectionAppDriver.RunWithSetupAsync(db =>
        {
            SeedAlbum(db);
            var notes = string.Concat(Enumerable.Repeat("Look for fresh roots near the stake.\n", 45));
            Assert.True(new OrchidStore(db).SaveNotes(5, notes));
        }, async app =>
        {
            var before = LiveFiles(app.DatabasePath);
            await app.VisitPhotoProfileAsync(dark, keyboard);
            await app.AssertMainLayoutAsync();
            await app.VisitMainAlbumAsync(keyboard, 1, [2, 1]);
            Assert.Equal(before, LiveFiles(app.DatabasePath));
        }, new(width, height));

    [Fact]
    public Task CancellingKeepsAprilThenRemovalSelectsMarchWrapsToMayAndEndsAtTheSproutDespiteEventPhotos() =>
        MainPhotoSkia.RunAsync(RemoveThroughEmptyAlbumAsync);

    private static Task RemoveThroughEmptyAlbumAsync() =>
        CollectionAppDriver.RunWithSetupAsync(db =>
        {
            SeedAlbum(db);
            Sql(db, "UPDATE photos SET profile_date = '2023-05' WHERE id = 2;");
            var march = Download(db, "march.jpg", Camera(3));
            new OrchidStore(db).Import(5, null, [(march, "2023-03", "March")]);
            Sql(db, "UPDATE photos SET profile_date = '2023-04' WHERE id = 1;");
        }, async app =>
        {
            var db = app.DatabasePath;
            var saved = Rows(db);
            var events = ReadEvents(db);
            var files = ManagedFiles(db);
            await app.OpenPhotoProfileByKeyboardAsync(5);
            await app.OpenProfileAlbumAsync(1, [2, 1, 5], keyboard: true);
            await app.ReviewPhotoRemovalAsync(1, keyboard: true);
            await app.CancelPictureChangeAsync(1, replace: false, keyboard: true);
            await app.AssertProfileAlbumAsync(1, 2, 1, 5);
            Assert.Equal(saved, Rows(db));
            Assert.Equal(files, ManagedFiles(db));

            await app.ReviewPhotoRemovalAsync(1, keyboard: true);
            await app.SavePictureChangeAsync(replace: false, keyboard: true);
            await app.AssertProfileAlbumAsync(5, 2, 5);
            await app.ReopenAsync();
            await app.OpenPhotoProfileByKeyboardAsync(5);
            await app.AssertMainPixelsAsync(96, 64, "YBGR");
            await app.OpenProfileAlbumAsync(5, [2, 5], keyboard: true);
            await app.ReviewPhotoRemovalAsync(5, keyboard: true);
            await app.SavePictureChangeAsync(replace: false, keyboard: true);
            await app.ReturnToProfileAsync(keyboard: true);
            await app.AssertMainPixelsAsync(96, 64, "RGBY");
            await app.OpenProfileAlbumAsync(2, [2], keyboard: true);
            await app.ReviewPhotoRemovalAsync(2, keyboard: true);
            await app.SavePictureChangeAsync(replace: false, keyboard: true);
            await app.AssertProfileSproutAsync();
            await app.ReopenAsync();
            await app.OpenPhotoProfileByKeyboardAsync(5);
            await app.AssertProfileSproutAsync();
            Assert.Equal([saved[2], saved[3]], Rows(db));
            Assert.Equal(events, ReadEvents(db));
            AssertOriginals(db, Picture(), Camera());
            await app.OpenActivityAsync(byKeyboard: true);
            await app.OpenRecentlyRemovedAsync(byKeyboard: true);
            app.AssertNothingRemoved();
        }, entryPoint: typeof(SkiaPhotoReview));

    [Theory]
    [InlineData("2023-05")]
    [InlineData(null)]
    public Task TheSuccessorAmongTiesUsesImportOrderAndSurvivesFullRecovery(string? date) =>
        CollectionAppDriver.RunWithSetupAsync(db =>
        {
            SeedPair(db);
            var a = Download(db, "first.png", Picture());
            var b = Download(db, "second.jpg", Camera());
            var c = Download(db, "third.jpg", Camera(3));
            new OrchidStore(db).Import(5, null, [(a, date, ""), (b, date, ""), (c, date, "")]);
        }, async app =>
        {
            var db = app.DatabasePath;
            await app.SelectOrchidAsync(5);
            await app.OpenProfileAlbumAsync(1, [1, 2, 3]);
            await app.ChooseMainAsync(2);
            await app.ReviewPhotoRemovalAsync(2);
            await app.SavePictureChangeAsync(replace: false);
            await app.AssertProfileAlbumAsync(3, 1, 3);
            await app.ReturnToProfileAsync();
            var path = Destination(db);
            await app.SaveFromMenuAsync(path);
            await app.OpenProfileAlbumAsync(3, [1, 3]);
            await app.ChooseMainAsync(1);
            await app.ReturnToProfileAsync();
            Assert.NotNull(await app.RecoverReviewedAsync(path, RecoveryReview.WithPhotos));
            await app.SelectOrchidAsync(5);
            await app.OpenProfileAlbumAsync(3, [1, 3]);
            Assert.Equal(3L, Assert.Single(Rows(db), row => row.Main == 5).Id);
        });

    [Fact]
    public Task RemovingAnEditedNonMainKeepsItsAcceptedDuplicateAndEarlierBackupThroughArchiveRecoveryAndRestore() =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var source = Path.Combine(app.DataDirectory, "Downloads", "camera.jpg");
            await app.SelectOrchidAsync(5);
            await app.ReviewPhotosAsync(source);
            app.AssertDuplicateChoices(0);
            app.IncludeDuplicate(0);
            app.SetPhotoDraft(0, "2021", "Blue pot");
            await app.AddReviewedPhotosAsync(1);
            await app.OpenProfileAlbumAsync(1, [2, 1, 5]);
            await app.ChooseMainAsync(5);
            var before = Rows(db);
            var previous = new DiarySnapshot(db);
            var earlier = Path.Combine(app.DataDirectory, "Earlier.zip");
            app.OpenStore().SavePortable(earlier);
            var saved = await File.ReadAllBytesAsync(earlier);
            await app.ReviewPhotoRemovalAsync(1);
            await app.SavePictureChangeAsync(replace: false);
            await app.AssertProfileAlbumAsync(5, 2, 5);
            Assert.Equal(before[1..], Rows(db));
            Assert.Equal(Camera(), await File.ReadAllBytesAsync(source));
            AssertNoDebris(db);
            await app.ReturnToProfileAsync();
            await app.ArchiveSelectedAsync("Sold", "2024");
            app.SwitchToArchive();
            await app.SelectOrchidAsync(5);
            await app.OpenProfileAlbumAsync(5, [2, 5]);
            await app.ReturnToProfileAsync();
            var archived = new RecoveryDiary(db);
            var path = Destination(db);
            await app.SaveFromMenuAsync(path);
            await app.ReopenAsync(database =>
            {
                Directory.Delete(Path.Combine(app.DataDirectory, "Downloads"), recursive: true);
                File.Delete(database);
                Directory.Delete(database + ".files", recursive: true);
                new OrchidStore(database).Add("Other collection");
            });
            Assert.NotNull(await app.RecoverReviewedAsync(path, RecoveryReview.WithPhotos));
            archived.AssertRecovered(db);
            AssertNoDebris(db);
            app.SwitchToArchive();
            await app.SelectOrchidAsync(5);
            await app.OpenProfileAlbumAsync(5, [2, 5]);
            await app.ReturnToProfileAsync();
            await app.RestoreSelectedAsync();
            await app.ReopenAsync();
            await app.SelectOrchidAsync(5);
            await app.OpenProfileAlbumAsync(5, [2, 5]);
            Assert.Equal(saved, await File.ReadAllBytesAsync(earlier));
            previous.AssertPackage(earlier);
        });
}
