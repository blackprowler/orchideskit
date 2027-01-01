using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;
using static Orchideskit.Tests.Specs.Workflows.EventPhotoCorrectionScenario;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class EventPhotoCorrectionWorkflowSpecs
{
    [Theory]
    [InlineData(720, 600, false, true)]
    [InlineData(720, 600, true, false)]
    [InlineData(1280, 800, false, false)]
    [InlineData(1280, 800, true, true)]
    public Task LargerTextKeepsOneActionRowReachableAndCancellationReturnsToTheSamePhotoAndHistoryPosition(
        int width, int height, bool dark, bool keyboard) =>
        Run(SeedLongHistory, async app =>
        {
            var db = app.DatabasePath;
            var saved = Rows(db);
            var files = ManagedFiles(db);
            app.ShowHistoryTheme(dark);
            app.EnlargeProfileText();
            app.Search("Vanda");
            await app.SelectOrchidAsync(5);
            var source = Entry(app);
            var position = await app.ManageEventPhotosAsync(source, 12, keyboard);
            await app.SelectManagedPhotoAsync(0, 3, "Bloom caption", keyboard);
            await app.SelectManagedPhotoAsync(11, 18, "Close-up 9", keyboard);
            if (keyboard)
                app.AssertPhotoManagerOrder();
            await app.ReviewEventRemovalAsync(18, keyboard);
            await app.CancelEventCorrectionAsync("Remove", 18, keyboard);
            await app.SelectManagedPhotoAsync(0, 3, "Bloom caption", keyboard);
            await app.CancelPhotoManagerAsync(source, keyboard);
            app.AssertHistoryPosition(position);
            Assert.Equal(saved, Rows(db));
            Assert.Equal(files, ManagedFiles(db));
        }, new(width, height));

    [Theory]
    [InlineData(401L, true)]
    [InlineData(4012L, false)]
    [InlineData(44L, true)]
    [InlineData(41L, false)]
    public Task ArchivedMovesDistinguishMatchingBloomsAndIncludeEmptyPartialAndUnknownDateDestinations(
        long destinationId, bool keyboard) =>
        Run(SeedArchive, async app =>
        {
            var db = app.DatabasePath;
            var saved = Rows(db);
            var events = ReadEvents(db);
            var files = ManagedFiles(db);
            app.SwitchToArchive();
            app.Search("Vanda");
            await app.SelectOrchidAsync(5);
            var source = Entry(app);
            var destination = Entry(app, destinationId);
            await app.ManageEventPhotosAsync(source, 3, keyboard);
            await app.SelectManagedPhotoAsync(1, 5, "Opened today", keyboard);
            await app.ChooseMoveDestinationAsync(source, destination, keyboard);
            await app.CancelEventCorrectionAsync("Move", 5, keyboard);
            Assert.Equal(saved, Rows(db));
            await app.ChooseMoveDestinationAsync(source, destination, keyboard);
            Assert.Equal(saved, Rows(db));
            await app.SaveEventCorrectionAsync("Move", keyboard);
            await app.AssertEventCorrectionAsync(source, 2, "moved", destination);
            app.AssertAutomaticHistoryReadOnly();
            app.AssertDistinctPhotoTargets(source, Entry(app, 401));
            Assert.Equal("Archive", app.CurrentSection);
            Assert.Equal(5L, app.SelectedOrchid?.Id);
            Assert.Equal(events, ReadEvents(db));
            Assert.Equal(saved.Select(row => row.Id == 5 ? row with { Event = destinationId } : row), Rows(db));
            Assert.Equal(files, ManagedFiles(db));
            await app.ReopenAsync();
            app.SwitchToArchive();
            await app.SelectOrchidAsync(5);
            var count = destinationId == 401 ? 2 : 1;
            await app.AssertEventPicturesAsync(destination, count);
            await app.ManageEventPhotosAsync(destination, count, keyboard);
            await app.SelectManagedPhotoAsync(0, 5, "Opened today", keyboard);
            await app.CancelPhotoManagerAsync(destination, keyboard);
        });

    [Fact]
    public Task ARemovedEventAndAnotherOrchidProvideNoDestinationButOtherCorrectionsRemainAvailable() =>
        Run(db =>
        {
            SeedAlbum(db);
            var store = new OrchidStore(db);
            store.ChangeActivityRemoval(41, restore: false);
            Assert.NotNull(store.SaveEvent(17, new(null, "Bloom", "2022-05", "First flower")));
        }, async app =>
        {
            await app.SelectOrchidAsync(5);
            var source = Assert.Single(app.TimelineEntries);
            await app.ManageEventPhotosAsync(source, 1);
            await app.SelectManagedPhotoAsync(0, 3, "Bloom caption");
            app.AssertNoMoveDestination();
            await app.CancelPhotoManagerAsync(source);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task EmptyingTheEventReturnsFocusToItsOwnAddPhotosAndLeavesItEditable(bool moving) =>
        Run(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var events = ReadEvents(db);
            var saved = Rows(db);
            await app.SelectOrchidAsync(5);
            var source = Entry(app);
            var other = Entry(app, 41);
            await app.ManageEventPhotosAsync(source, 1, keyboard: true);
            await app.SelectManagedPhotoAsync(0, 3, "Bloom caption", keyboard: true);
            if (moving)
                await app.ChooseMoveDestinationAsync(source, other, keyboard: true);
            else
                await app.ReviewEventRemovalAsync(3, keyboard: true);
            await app.SaveEventCorrectionAsync(moving ? "Move" : "Remove", keyboard: true);
            await app.AssertEventCorrectionAsync(source, 0, moving ? "moved" : "removed", moving ? other : null);
            await app.AssertEventPicturesAsync(other, moving ? 1 : 0);
            Assert.Equal(events, ReadEvents(db));
            Assert.Equal(saved.Where(row => row.Id != 3), Rows(db).Where(row => row.Id != 3));
            await app.CancelEventPickerAsync(source);
            await app.ReopenAsync();
            await app.SelectOrchidAsync(5);
            await app.AssertEventPicturesAsync(source, 0);
            app.AssertNoPhotoManager(source);
            await app.OpenActivityAsync();
            await app.OpenRecentlyRemovedAsync();
            app.AssertNothingRemoved();
        });

    [Fact]
    public Task OnlyTheSurvivingPictureFollowsAnEventCorrectionAndReturnsAfterActivityRestoration() =>
        Run(db =>
        {
            SeedPair(db);
            var store = new OrchidStore(db);
            var id = Assert.IsType<long>(store.SaveEvent(5, new(null, "Bloom", "2022", "First spike")));
            var path = Download(db, "flower.jpg", Camera());
            store.Import(5, id, [(path, null, "Mistake"), (path, null, "Keep")]);
        }, async app =>
        {
            await app.SelectOrchidAsync(5);
            var plant = CollectionAppDriver.Require(app.SelectedOrchid);
            var source = Assert.Single(app.TimelineEntries);
            await app.ManageEventPhotosAsync(source, 2);
            await app.SelectManagedPhotoAsync(0, 1, "Mistake");
            await app.ReviewEventRemovalAsync(1);
            await app.SaveEventCorrectionAsync("Remove");
            await app.AssertEventCorrectionAsync(source, 1, "removed");
            await app.EditTimelineEventAsync(0, kind: "Repotting", date: "2023-08");
            var corrected = source with { Kind = "Repotting", Date = "2023-08" };
            await app.AssertEventPicturesAsync(corrected, 1);
            await app.OpenActivityAsync();
            app.SelectActivityMember(0, plant);
            app.PreviewRemoval(plant, corrected);
            await app.ConfirmEventChangeAsync();
            app.AssertNoRecordedEvents();
            app.SwitchToMyOrchids();
            await app.WaitForTimelineLoadedAsync();
            Assert.Empty(app.TimelineEntries);
            await app.OpenEmptyActivityAsync();
            await app.OpenRecentlyRemovedAsync();
            app.SelectRemovedEntry(0, plant, corrected);
            app.PreviewRestoration(plant, corrected);
            await app.ConfirmEventChangeAsync();
            await app.ReopenAsync();
            await app.SelectOrchidAsync(5);
            await app.ManageEventPhotosAsync(corrected, 1);
            await app.SelectManagedPhotoAsync(0, 2, "Keep");
            await app.CancelPhotoManagerAsync(corrected);
            AssertOriginals(app.DatabasePath, Camera());
        });
}
