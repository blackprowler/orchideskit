using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Workflows.EventPhotoCorrectionScenario;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class EventViewerThumbnailRegressionSpecs
{
    private static void SeedBlooms(string db)
    {
        SeedPair(db);
        Sql(db, """
            INSERT INTO events (id, orchid_id, kind, event_date, note, fertilizer) VALUES
                (40, 5, 'Bloom', '2022-05', 'First flower', ''),
                (41, 5, 'Bloom', '2022-05', 'First flower', '');
            """);
        var store = new OrchidStore(db);
        var first = Download(db, "first.jpg", Camera());
        var moving = Download(db, "moving.jpg", Camera(6));
        var other = Download(db, "other.jpg", Camera(3));
        store.Import(5, 40, [(first, null, "First bud"), (moving, null, "Lip detail")]);
        store.Import(5, 41, [(other, null, "Other bud")]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task MovingAPhotoWhileThumbnailsLoadNeverShowsItInTheOldBloomAndReloadFindsItInTheNewOne(
        bool rebuildMovedPhoto) =>
        MainPhotoSkia.RunAsync(MoveDuringLoadAsync, rebuildMovedPhoto);

    private static Task MoveDuringLoadAsync(bool rebuildMovedPhoto) =>
        CollectionAppDriver.RunWithSetupAsync(SeedBlooms, async app =>
        {
            var db = app.DatabasePath;
            var saved = Rows(db);
            // Block publication of the first preview, leaving the second queued, or
            // let the first finish and hold publication of the moving photo itself.
            var missing = app.OpenStore().Preview(rebuildMovedPhoto ? 2 : 1);
            File.Delete(missing);
            using var writer = Connection(db);
            await writer.OpenAsync();
            using var transaction = writer.BeginTransaction(deferred: false);
            await app.OpenPhotoProfileByKeyboardAsync(5);
            var source = Entry(app);
            var destination = Entry(app, 41);
            await app.WatchPendingBloomTileAsync(source, rebuildMovedPhoto, () =>
            {
                Assert.False(File.Exists(missing));
                using var move = writer.CreateCommand();
                move.Transaction = transaction;
                move.CommandText = "UPDATE photos SET event_id = 41 WHERE orchid_id = 5 AND event_id = 40 AND id = 2;";
                Assert.Equal(1, move.ExecuteNonQuery());
                transaction.Commit();
            });

            await app.ReloadDiaryPicturesAsync();
            await app.AssertEventDiaryAsync(source, numbered: true);
            app.AssertSingleEventPicture();
            app.AssertEventPictureLabel(1, 1, "First bud");
            app.AssertDiaryEventPixels(96, 64, "RGBY");
            await app.ReturnToHistoryAsync(source, 1, preview: null);
            app.AssertEventPixels(source, 0, "RGBY");
            await app.EnterHistoryDiaryAsync(destination, 2, preview: 0, keyboard: true);
            await app.AssertEventDiaryAsync(destination, numbered: true);
            app.AssertEventPictureLabel(1, 2, "Lip detail");
            await app.OpenEventGalleryAsync(2, 0, "Lip detail", keyboard: true);
            app.AssertEventTilePixels(0, "BRYG");
            app.AssertEventTilePixels(1, "YBGR");
            saved[1] = saved[1] with { Event = 41 };
            Assert.Equal(saved, Rows(db));
        }, new(1280, 800), typeof(SkiaPhotoReview));
}
