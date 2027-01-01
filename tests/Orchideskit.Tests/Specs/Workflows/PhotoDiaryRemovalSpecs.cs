using Orchideskit.Tests.Harness;
using Orchideskit.Tests.Specs.Persistence;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableBackupData;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;
using static Orchideskit.Tests.Specs.Workflows.EventPhotoCorrectionScenario;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class PhotoDiaryRemovalSpecs
{
    private static void SeedCopies(string db)
    {
        SeedAlbum(db);
        var store = new OrchidStore(db);
        var copy = Download(db, "accepted.png", Picture());
        store.Import(5, 40, [(copy, null, "Another copy on the event")]);
        store.Import(5, null, [(copy, "2023-04", "Another copy on the profile")]);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public Task CancelThenRemoveInBothAlbumsKeepsAcceptedCopiesDownloadsEventsAndExistingBackups(
        bool keyboard, bool archive) =>
        Run(db =>
        {
            SeedCopies(db);
            if (archive)
                Assert.True(new OrchidStore(db).Archive(5, "Sold", "2024", ""));
        }, async app =>
        {
            var db = app.DatabasePath;
            var saved = Rows(db);
            var events = ReadEvents(db);
            var path = Destination(db);
            await app.SaveFromMenuAsync(path);
            var backup = File.ReadAllBytes(path);
            if (archive)
                app.SwitchToArchive();
            await app.SelectOrchidAsync(5);
            var source = Entry(app);
            await app.EnterHistoryDiaryAsync(source, 2, preview: 0, keyboard);
            await app.AssertEventDiaryAsync(source);
            await app.ReviewDiaryEventRemovalAsync(3, keyboard);
            await app.CancelDiaryEventRemovalAsync(keyboard);
            await app.AssertEventDiaryAsync(source);
            Assert.Equal(saved, Rows(db));
            await app.ReviewDiaryEventRemovalAsync(3, keyboard);
            await app.SaveEventCorrectionAsync("Remove", keyboard);
            await app.ReturnToHistoryAsync(source, 1, preview: null, keyboard);
            Assert.Equal(saved.Where(row => row.Id != 3), Rows(db));

            await app.EnterProfileAlbumAsync(keyboard);
            app.SwitchDiaryAlbum(toEvents: true, keyboard);
            await app.AssertEventOrderAsync(keyboard, source);
            app.SwitchDiaryAlbum(toEvents: false, keyboard);
            await app.ReviewPhotoRemovalAsync(2, keyboard);
            await app.CancelPictureChangeAsync(2, replace: false, keyboard);
            Assert.Equal(saved.Where(row => row.Id != 3), Rows(db));
            await app.ReviewPhotoRemovalAsync(2, keyboard);
            await app.SavePictureChangeAsync(replace: false, keyboard);
            await app.AssertProfileAlbumAsync(1, 6, 1);
            await app.ReopenAsync();
            if (archive)
                app.SwitchToArchive();
            await app.SelectOrchidAsync(5);
            await app.OpenProfileAlbumAsync(1, [6, 1], keyboard);
            await app.ReturnToProfileAsync(keyboard);
            await app.EnterHistoryDiaryAsync(source, 1, preview: null, keyboard);
            await app.ReviewDiaryEventRemovalAsync(5, keyboard);
            await app.CancelDiaryEventRemovalAsync(keyboard);
            await app.ReturnToHistoryAsync(source, 1, preview: null, keyboard);
            AssertOnlyCopiesRemain(db, saved);
            Assert.Equal(events, ReadEvents(db));
            Assert.Equal(backup, File.ReadAllBytes(path));
            await app.OpenActivityAsync();
            await app.OpenRecentlyRemovedAsync();
            app.AssertNothingRemoved();
        });

    private static void AssertOnlyCopiesRemain(string db, PhotoFileData.Row[] saved)
    {
        Assert.Equal(saved.Where(row => row.Id is not (2 or 3)), Rows(db));
        AssertOriginals(db, Camera(), Camera(), Picture(), Picture());
        foreach (var removed in saved.Where(row => row.Id is 2 or 3))
        {
            Assert.False(File.Exists(Path.Combine(OriginalsFor(db), removed.Key)));
            Assert.False(File.Exists(Path.Combine(PreviewsFor(db), removed.Key + ".jpg")));
        }
        Assert.Equal(Picture(), File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(db)!, "Downloads", "pot.png")));
        Assert.Equal(Picture(), File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(db)!, "Downloads", "accepted.png")));
    }

    [Fact]
    public Task AFailedRemovalKeepsThePictureForRetryAndRemovingTheLastOneReturnsToAddPhotosOnThatEvent() =>
        Run(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var saved = Rows(db);
            var events = ReadEvents(db);
            await app.SelectOrchidAsync(5);
            var source = Entry(app);
            await app.EnterHistoryDiaryAsync(source, 1, preview: 0, keyboard: true);
            await app.AssertEventDiaryAsync(source);
            await app.ReviewDiaryEventRemovalAsync(3, keyboard: true);
            var files = ManagedFiles(db);
            Sql(db, """
                CREATE TRIGGER reject_delete AFTER DELETE ON photos
                    BEGIN SELECT RAISE(ABORT, 'Interrupted removal'); END;
                """);
            await app.RejectEventCorrectionAsync("Remove", "try again");
            Sql(db, "DROP TRIGGER reject_delete;");
            Assert.Equal(saved, Rows(db));
            Assert.Equal(files, ManagedFiles(db));
            await app.SaveEventCorrectionAsync("Remove", keyboard: true);
            await app.ReturnToHistoryAsync(source, 0, preview: null);
            Assert.Equal(saved.Where(row => row.Id != 3), Rows(db));
            await app.ReopenAsync();
            await app.SelectOrchidAsync(5);
            await app.AssertEventPicturesAsync(source, 0);
            Assert.Equal(events, ReadEvents(db));
            await app.OpenProfileAlbumAsync(1, [2, 1]);
            await app.ReturnToProfileAsync();
            await app.OpenActivityAsync();
            await app.OpenRecentlyRemovedAsync();
            app.AssertNothingRemoved();
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task AChangedOpeningPictureReturnsToTheSourceCountEvenWhenAnotherEventIsSelected(bool replace) =>
        Run(SeedHistory, async app =>
        {
            var db = app.DatabasePath;
            var store = app.OpenStore();
            var opening = Assert.Single(store.EventPictures(5), picture => picture.Id == 5);
            app.Search("Vanda");
            await app.SelectOrchidAsync(5);
            var source = Entry(app);
            var other = Entry(app, 401);
            await app.EnterHistoryDiaryAsync(source, 3, preview: 1, keyboard: true);
            await app.AssertEventDiaryAsync(source, numbered: true);
            app.SelectDiaryEvent(0, keyboard: true);
            await app.AssertEventDiaryAsync(other, numbered: true);
            await app.ReviewDiaryEventRemovalAsync(7, keyboard: true);

            // Simulate a correction since entry. The normal save of a different
            // picture refreshes History. Neither correction needs a new diary command.
            if (replace)
            {
                var file = Download(db, "replacement.jpg", Camera(6));
                var review = store.ReviewReplacement(5, 40, file);
                Assert.Equal((true, false), store.ChangePicture(5, opening, review));
                Assert.NotEqual(opening.Key, Assert.Single(Rows(db), row => row.Id == 5).Key);
            }
            else
                Assert.True(store.MovePicture(5, opening, 44));
            var changed = Rows(db);
            await app.SaveEventCorrectionAsync("Remove", keyboard: true);
            await app.ReturnToHistoryAsync(source, replace ? 3 : 2, preview: null);
            Assert.Equal("Vanda", app.SearchText);
            Assert.Equal(5L, app.SelectedOrchid?.Id);
            Assert.Equal(changed.Where(row => row.Id != 7), Rows(db));
            await app.AssertEventPicturesAsync(other, 0);
        });

    [Fact]
    public Task AFailedRefreshAfterRemovalReloadsTheRemainingPhotoWithoutRepeatingTheSave() =>
        Run(SeedCopies, async app =>
        {
            var db = app.DatabasePath;
            var saved = Rows(db);
            await app.SelectOrchidAsync(5);
            var source = Entry(app);
            await app.EnterHistoryDiaryAsync(source, 2, preview: 0, keyboard: false);
            await app.AssertEventDiaryAsync(source);
            await app.ReviewDiaryEventRemovalAsync(3, keyboard: false);
            await app.RemoveBeforeFailedDiaryRefreshAsync();
            Assert.Equal(saved.Where(row => row.Id != 3), Rows(db));
            await app.ReloadDiaryPicturesAsync();
            await app.AssertEventDiaryAsync(source);
            await app.ReviewDiaryEventRemovalAsync(5, keyboard: true);
            await app.CancelDiaryEventRemovalAsync(keyboard: true);
            await app.ReturnToHistoryAsync(source, 1, preview: null);
            Assert.Equal(saved.Where(row => row.Id != 3), Rows(db));
        });
}
