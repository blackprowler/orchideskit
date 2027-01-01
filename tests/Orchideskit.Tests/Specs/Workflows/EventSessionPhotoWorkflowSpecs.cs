using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;
using static Orchideskit.Tests.Specs.Workflows.EventSessionPhotoScenario;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class EventSessionPhotoWorkflowSpecs
{
    [Theory]
    [InlineData(720, 600, false, true)]
    [InlineData(720, 600, true, false)]
    [InlineData(1280, 800, false, false)]
    [InlineData(1280, 800, true, true)]
    public Task TwoNamesakesKeepTheirOwnSelectionsAndTheMiddleRecipientHasNoPictures(
        int width, int height, bool dark, bool keyboard) =>
        RunSession(SeedTrio, async app =>
        {
            var db = app.DatabasePath;
            var plants = app.VisibleOrchids.ToArray();
            var bud = Download(db, "bud.jpg", Camera());
            var lip = Download(db, "lip.png", Picture());
            var petal = Download(db, "petal.jpg", Camera(3));
            var spike = Download(db, "spike.jpg", Camera(6));
            app.UseSessionTheme(dark);
            app.BeginPhotoSession(Bloom, plants, keyboard);
            Assert.All(plants, plant => app.AssertRecipientPhotos(plant));

            await app.ReviewRecipientAsync(plants[0], [bud, lip, petal], keyboard);
            app.CaptionEventFile(bud, "First bud");
            await app.AcceptRecipientPhotosAsync(plants[0], keyboard, bud, lip, petal);
            app.AssertRecipientTabOrder(plants[0]);

            // The first plant's pending picture is new to the last plant, then a repeat for that plant alone.
            await app.ReviewRecipientAsync(plants[2], [bud, spike], keyboard);
            app.AssertNoEventRepeat(bud);
            app.CaptionEventFile(spike, "Second spike");
            await app.AcceptRecipientPhotosAsync(plants[2], keyboard, bud, spike);
            await app.CancelRecipientReviewAsync(plants[2], bud, keyboard);
            app.RemoveRecipientPhoto(plants[2], 0, keyboard);
            app.AssertRecipientPhotos(plants[2], spike);
            app.AssertRecipientPhotos(plants[1]);
            app.AssertRecipientPhotos(plants[0], bud, lip, petal);
            app.AssertSessionDraft(Bloom);
            Assert.Empty(ReadEvents(db));
            Assert.Empty(Rows(db));

            await app.SaveSessionAsync(3);
            app.AssertSavedRecipients(Bloom.Kind, plants);
            await app.ReopenAsync();
            await AssertSessionPhotosAsync(app, Bloom, (plants[0], [(bud, "First bud"), (lip, ""), (petal, "")]),
                (plants[1], []), (plants[2], [(spike, "Second spike")]));
            AssertNoDebris(db);
        }, new(width, height));

    [Fact]
    public Task OnlyTheOwnerOfAnExistingEventPhotoSeesARepeatAndAcceptedCopiesKeepSeparateCaptionsAndFiles() =>
        RunSession(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var before = Rows(db);
            var plants = app.VisibleOrchids.ToArray();
            var owner = plants.Single(plant => plant.Id == 5);
            var other = plants.Single(plant => plant.Id == 17);
            var copy = Download(db, "copy.png", Picture());
            app.BeginPhotoSession(Bloom, plants);
            await app.ReviewRecipientAsync(owner, [copy]);
            app.AssertEventRepeat(copy, include: true);
            app.CaptionEventFile(copy, "Accepted repeat");
            await app.AcceptRecipientPhotosAsync(owner, true, copy);
            await app.AttachRecipientAsync(other, copy, "First copy");
            await app.SaveSessionAsync(2);
            await app.ReopenAsync();

            var events = ReadSessions(db)[2..];
            AssertSession(events, owner.Id, other.Id);
            var photos = Rows(db);
            Assert.Equal(before, photos[..before.Length]);
            var added = photos[before.Length..];
            Assert.Equal(2, added.Length);
            foreach (var entry in events)
            {
                var photo = Assert.Single(added, row => row.Orchid == entry.OrchidId);
                Assert.Equal(entry.OrchidId == owner.Id ? "Accepted repeat" : "First copy", photo.Caption);
                AssertAttachment(db, photo, entry.EventId, copy);
            }
            AssertOriginals(db, Camera(), Picture(), Picture(), Camera(), Picture(), Picture());
        });

    [Fact]
    public Task AddingFromHistoryTargetsOnlyTheNewMatchingBloomAndPreservesBothProfileAlbumsAndMainChoices() =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var original = Rows(db);
            var plants = app.VisibleOrchids.ToArray();
            app.BeginPhotoSession(Bloom, plants);
            await app.SaveSessionAsync(2);
            var events = ReadEvents(db);
            AssertSession(ReadSessions(db)[2..], 5, 17);
            var target = events[2..].Single(row => row.OrchidId == 5).Entry;
            var other = events[2..].Single(row => row.OrchidId == 17).Entry;
            var source = Download(db, "close-up.jpg", Camera(3));
            await app.SelectOrchidAsync(5);
            await app.ReviewHistoryPhotosAsync(target, [source], keyboard: true);
            app.CaptionEventFile(source, "New flower");
            await app.FinishEventReviewAsync(1, keyboard: true);
            await app.AssertEventPicturesAsync(target, 1, returnToAction: true);

            await app.ReopenAsync();
            await app.SelectOrchidAsync(17);
            await app.AssertEventPicturesAsync(other, 0);
            await app.SelectOrchidAsync(5);
            await app.AssertEventPicturesAsync(target, 1);
            await app.AssertEventPicturesAsync(events[0].Entry, 1);
            Assert.Equal(events, ReadEvents(db));
            var photos = Rows(db);
            Assert.Equal(original, photos[..original.Length]);
            var added = Assert.Single(photos[original.Length..]);
            Assert.Equal((5L, "New flower"), (added.Orchid, added.Caption));
            AssertAttachment(db, added, target.EventId, source);
            AssertOriginals(db, Camera(), Picture(), Picture(), Camera(), Camera(3));
        });

    [Fact]
    public Task RemovingARecipientDiscardsOnlyTheirFilesAndCancelRestoresAllChecksWithEmptyDrafts() =>
        RunSession(SeedTrio, async app =>
        {
            var db = app.DatabasePath;
            var plants = app.VisibleOrchids.ToArray();
            var removed = Download(db, "left.jpg", Camera());
            var kept = Download(db, "right.jpg", Camera(6));
            app.BeginPhotoSession(Bloom, plants);
            await app.AttachRecipientAsync(plants[0], removed, "Left");
            await app.AttachRecipientAsync(plants[1], kept, "Right");
            app.RemoveRecipient(plants[0]);
            app.AssertRecipients(plants[1], plants[2]);
            app.AssertRecipientPhotos(plants[1], kept);
            app.AssertRecipientPhotos(plants[2]);
            await app.CancelEventAsync();
            app.AssertSelectionEventFocused(3);
            app.AssertSelectionReview(plants);
            Assert.Empty(ReadEvents(db));
            Assert.Empty(Rows(db));
            Assert.Empty(ManagedFiles(db));

            app.OpenSelectionEvent(3);
            app.AssertRecipients(plants);
            Assert.All(plants, plant => app.AssertRecipientPhotos(plant));
            app.FillSession(Bloom);
            await app.AttachRecipientAsync(plants[0], removed, "Left");
            await app.AttachRecipientAsync(plants[1], kept, "Right");
            app.RemoveRecipient(plants[0]);
            await app.SaveSessionAsync(2);
            app.AssertSavedRecipients(Bloom.Kind, plants[1], plants[2]);
            await app.ReopenAsync();
            await AssertSessionPhotosAsync(app, Bloom, (plants[1], [(kept, "Right")]), (plants[2], []));
            Assert.Empty(app.OpenStore().History(plants[0].Id));
            Assert.Equal(Camera(), File.ReadAllBytes(removed));
            AssertOriginals(db, Camera(6));
        });
}
