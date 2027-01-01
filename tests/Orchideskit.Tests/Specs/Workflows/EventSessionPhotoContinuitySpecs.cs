using Orchideskit.Tests.Harness;
using Orchideskit.Tests.Specs.Persistence;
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
public sealed class EventSessionPhotoContinuitySpecs
{
    private static HistoryEntry Division => new(null, "Division", "2023-04", "Three shoots");

    [Fact]
    public Task ChildrenAddedNowAndLaterStartEmptyAndOnlyOneGetsAPhotoEvenAfterRecovery() =>
        CollectionAppDriver.RunWithSetupAsync(db =>
        {
            SeedAlbum(db);
            var store = new OrchidStore(db);
            var id = Assert.IsType<long>(store.SaveEvent(5, Division));
            var source = Download(db, "split.jpg", Camera(3));
            store.Import(5, id, [(source, null, "Before division")]);
        }, async app =>
        {
            var db = app.DatabasePath;
            var saved = Rows(db);
            var events = ReadEvents(db);
            await app.SelectOrchidAsync(5);
            var division = Assert.Single(app.TimelineEntries, entry => entry.Kind == "Division");
            await app.AssertEventPicturesAsync(division, 1);
            app.BeginAddingChildren(division);
            app.AddAnotherChild();
            await app.SaveEventDraftAsync();
            Assert.Equal(2, app.VisibleOrchids.Count(plant => plant.Origin is not null));
            Assert.Equal(saved, Rows(db));

            await app.ReopenAsync();
            await app.SelectOrchidAsync(5);
            app.BeginAddingChildren(division);
            await app.SaveEventDraftAsync();
            var children = app.VisibleOrchids.Where(plant => plant.Origin is not null).ToArray();
            Assert.Equal(3, children.Length);
            Assert.Equal(saved, Rows(db));
            await FollowFamilyAsync(app, division, children, photographed: null);

            var chosen = children[1];
            await app.SelectOrchidAsync(chosen.Id);
            await app.ReviewPhotosAsync(Download(db, "child.jpg", Camera(6)));
            app.SetPhotoDraft(0, caption: "New growth");
            await app.AddReviewedPhotosAsync(1);
            var photos = Rows(db);
            Assert.Equal(saved, photos[..saved.Length]);
            var added = Assert.Single(photos[saved.Length..]);
            Assert.Equal(chosen.Id, added.Orchid);
            Assert.Equal(chosen.Id, added.Main);
            Assert.Null(added.Event);
            Assert.Equal(events, ReadEvents(db));
            AssertOriginals(db, Camera(), Picture(), Picture(), Camera(), Camera(3), Camera(6));
            await FollowFamilyAsync(app, division, children, chosen);

            var backup = PortableBackupData.Destination(db);
            var expected = new RecoveryDiary(db);
            await app.SaveFromMenuAsync(backup);
            await app.AddOrchidAsync("After backup");
            Assert.NotNull(await app.RecoverReviewedAsync(backup, RecoveryReview.WithPhotos));
            await app.ReopenAsync();
            expected.AssertRecovered(db);
            await FollowFamilyAsync(app, division, children, chosen);
            AssertNoDebris(db);
        });

    private static async Task FollowFamilyAsync(CollectionAppDriver app, HistoryEntry division, Orchid[] children,
        Orchid? photographed)
    {
        await app.SelectOrchidAsync(5);
        var origin = new DivisionOrigin(CollectionAppDriver.RequireValue(division.EventId), 5, division.Date);
        foreach (var child in children)
        {
            await app.FollowProfileLinkAsync($"Child: {child.Name} #{child.Id}", "April 2023");
            Assert.Equal(child, app.SelectedOrchid);
            Assert.Equal(origin, child.Origin);
            Assert.Empty(app.TimelineEntries);
            if (child.Id == photographed?.Id)
            {
                await app.AssertAlbumAsync(("29 February 2024", "New growth"));
                await app.ReturnToProfileAsync();
            }
            else
            {
                await app.AssertProfileSproutAsync();
                app.AssertEmptyProfileAlbum();
            }
            await app.FollowProfileLinkAsync("Mother: Vanda Blue #5", "April 2023");
            Assert.Equal(5L, app.SelectedOrchid?.Id);
            await app.AssertEventPicturesAsync(division, 1);
        }
        await app.AssertEventPicturesAsync(Assert.Single(app.TimelineEntries, entry => entry.EventId == 40), 1);
        await app.OpenProfileAlbumAsync(1, [2, 1]);
        await app.ReturnToProfileAsync();
    }

    [Fact]
    public Task RemovingOneMemberAndCorrectingTheOthersKeepsPicturesOnTheirOriginalEventsWhenRestored() =>
        CollectionAppDriver.RunWithSetupAsync(db => SeedPhotographedGroup(db, Bloom), async app =>
        {
            var db = app.DatabasePath;
            var plants = app.VisibleOrchids.ToArray();
            var target = plants[1];
            var events = ReadEvents(db);
            var photos = Rows(db);
            var files = ManagedFiles(db);
            var original = Assert.Single(events, row => row.OrchidId == target.Id);
            await app.OpenActivityAsync();
            app.ExpandActivityGroup(0);
            app.SelectActivityMember(0, target);
            app.PreviewRemoval(target, original.Entry);
            await app.ConfirmEventChangeAsync();
            Assert.Empty(app.OpenStore().EventPictures(target.Id));
            Assert.Equal(photos, Rows(db));
            Assert.Equal(files, ManagedFiles(db));

            app.ShowBatchMembers(0);
            app.AssertActivityMembers(0, plants[0], plants[2]);
            app.BeginActivitySelection();
            app.CheckActivityGroup(0);
            app.EditCheckedEntries();
            app.AssertBatchTargets((plants[0], Bloom.Kind), (plants[2], Bloom.Kind));
            app.EnterBatchValue("date", "2024");
            app.PreviewBatch();
            await app.ApplyCorrectionAsync();
            var removed = Assert.Single(ReadEvents(db), row => row.RemovedAt is not null);
            Assert.Equal(original, removed with { RemovedAt = null });
            await app.OpenRecentlyRemovedAsync();
            app.SelectRemovedEntry(0, target, original.Entry);
            app.PreviewRestoration(target, original.Entry);
            await app.ConfirmEventChangeAsync();

            await app.ReopenAsync();
            var expected = events.Select(row => row == original ? row :
                row with { Entry = row.Entry with { Date = "2024" } }).ToArray();
            Assert.Equal(expected, ReadEvents(db));
            Assert.Equal(photos, Rows(db));
            Assert.Equal(files, ManagedFiles(db));
            await app.OpenActivityAsync();
            Assert.Equal(1, app.ActivityCount);
            app.ExpandActivityGroup(0);
            app.AssertActivityMembers(0, plants);
            foreach (var plant in plants)
            {
                var entry = Assert.Single(expected, row => row.OrchidId == plant.Id).Entry;
                app.AssertMemberDetails(0, plant, entry);
                var picture = Assert.Single(app.OpenStore().EventPictures(plant.Id));
                Assert.Equal(entry.EventId, picture.EventId);
                Assert.Equal(Assert.Single(photos, row => row.Orchid == plant.Id).Key, picture.Key);
            }
        });

    [Fact]
    public Task OneLinkedDivisionProtectsBothSelectedEntriesAndTheirOriginals() =>
        CollectionAppDriver.RunWithSetupAsync(db =>
        {
            SeedPhotographedGroup(db, Division);
            var store = new OrchidStore(db);
            var split = Assert.Single(store.History(5));
            Assert.Equal(split.EventId, store.SaveEvent(5, split, "Child"));
        }, async app =>
        {
            var db = app.DatabasePath;
            var before = new RecoveryDiary(db);
            var files = ManagedFiles(db);
            var child = Assert.Single(before.Plants, plant => plant.Origin is not null);
            var mother = before.Plants.Single(plant => plant.Id == 5);
            var other = before.Plants.Single(plant => plant.Id == 17);
            await app.OpenActivityAsync();
            app.ExpandActivityGroup(0);
            app.BeginActivitySelection();
            app.ToggleActivityCheck(0, other);
            app.ToggleActivityCheck(0, mother);
            app.ReviewCheckedEntries(restoring: false);
            app.AssertPairProtected(child);
            await app.CancelEventChangeAsync(byKeyboard: true);
            app.AssertActivityChecked(0, mother, true);
            app.AssertActivityChecked(0, other, true);
            await app.ReopenAsync();
            before.AssertPreservedForRepair(db);
            Assert.Equal(files, ManagedFiles(db));
            foreach (var plant in new[] { mother, other })
            {
                await app.SelectOrchidAsync(plant.Id);
                await app.AssertEventPicturesAsync(Assert.Single(app.TimelineEntries), 1);
            }
        });

    private static void SeedPhotographedGroup(string db, HistoryEntry draft)
    {
        SeedTrio(db);
        var store = new OrchidStore(db);
        var plants = store.List().ToArray();
        SeedSession(db, new DateTime(2025, 6, 12, 14, 3, 28, DateTimeKind.Utc), draft, plants);
        for (var index = 0; index < plants.Length; index++)
        {
            var plant = plants[index];
            var entry = Assert.Single(store.History(plant.Id));
            var file = Download(db, $"flower-{plant.Id}.jpg", Camera((byte)(index + 1)));
            store.Import(plant.Id, entry.EventId, [(file, null, $"Flower {plant.Id}")]);
        }
    }
}
