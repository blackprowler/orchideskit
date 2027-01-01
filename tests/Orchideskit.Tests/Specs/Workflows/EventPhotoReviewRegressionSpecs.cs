using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class EventPhotoReviewRegressionSpecs
{
    [Fact]
    public Task AHiddenTrailingSpaceStillRequiresDistinctBloomNumbersWithoutChangingEitherNote() =>
        CollectionAppDriver.RunWithSetupAsync(db =>
        {
            SeedPair(db);
            Sql(db, """
                INSERT INTO events (id, orchid_id, kind, event_date, note, fertilizer) VALUES
                    (37, 5, 'Bloom', '2023-04', 'First spike', ''),
                    (371, 5, 'Bloom', '2023-04', 'First spike ', '');
                """);
        }, async app =>
        {
            var db = app.DatabasePath;
            var saved = ReadEvents(db);
            Assert.Equal(["First spike", "First spike "], saved.Select(row => row.Entry.Note));
            var first = saved[0].Entry;
            var second = saved[1].Entry;
            var bud = Download(db, "bud.jpg", Camera());
            var flower = Download(db, "flower.png", Picture());

            await app.SelectOrchidAsync(5);
            app.AssertDistinctPhotoTargets(first, second);
            await app.ReviewHistoryPhotosAsync(first, [bud], keyboard: true);
            await app.FinishEventReviewAsync(1, keyboard: true);
            await app.AssertEventPicturesAsync(first, 1, returnToAction: true);
            await app.AssertEventPicturesAsync(second, 0);
            await app.ReviewHistoryPhotosAsync(second, [flower]);
            await app.FinishEventReviewAsync(1);
            await app.AssertEventPicturesAsync(second, 1, returnToAction: true);
            app.AssertDistinctPhotoTargets(first, second);

            await app.ReopenAsync();
            Assert.Equal(saved, ReadEvents(db));
            Assert.Equal([first.EventId, second.EventId], Rows(db).Select(row => row.Event));
            AssertOriginals(db, Camera(), Picture());
        });

    [Fact]
    public Task AChangedPhotoWithAnOversizedNameCanBeRemovedAndChosenAgainAtMinimumSize() =>
        CollectionAppDriver.RunWithSetupAsync(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            var keep = Download(db, "roots.jpg", Camera());
            // Windows forbids line feeds in a filename. A long legal component wraps instead.
            var padding = OperatingSystem.IsWindows() ? new string('W', 180) : new string('\n', 40);
            var changed = Download(db, $"crown-{padding}.jpg", Camera(3));
            var draft = new HistoryEntry(null, "Repotting", "2023-04", "New medium");
            await app.SelectOrchidAsync(5);
            try
            {
                app.BeginPhotographedEvent(draft);
                await app.ReviewDraftPhotosAsync(keep, changed);
                app.CaptionEventFile(keep, "Healthy roots");
                await app.FinishEventReviewAsync(2);
                await app.AssertEventAssignmentsAsync(draft, 2);

                File.WriteAllBytes(changed, Camera(6));
                await app.RejectChangedPhotoAtMinimumSizeAsync(1, "crown");
                Assert.Empty(ReadEvents(db));
                Assert.Empty(Rows(db));
                app.RemoveDraftPicture(1, keyboard: true);
                await app.AssertEventAssignmentsAsync(draft, 1);
                await app.ReviewDraftPhotosAsync(changed);
                await app.FinishEventReviewAsync(1);
                await app.AssertEventAssignmentsAsync(draft, 2);
                await app.SaveEventDraftAsync();
            }
            finally
            {
                await app.DismissOpenPhotographedEventAsync();
            }

            var saved = Assert.Single(ReadEvents(db));
            Assert.Equal(draft, saved.Entry with { EventId = null });
            var photos = Rows(db);
            Assert.Equal(["Healthy roots", ""], photos.Select(row => row.Caption));
            Assert.All(photos, photo => Assert.Equal((5L, saved.Entry.EventId), (photo.Orchid, photo.Event)));
            AssertOriginals(db, Camera(), Camera(6));
        }, new(720, 600));
}
