using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableBackupData;
using static Orchideskit.Tests.Specs.Workflows.EventPhotoCorrectionScenario;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class PhotoDiaryBrowsingSpecs
{
    // No Blooms. The main picture is older than both tied photos. The event
    // photos were imported in the opposite order to their History entries.
    private static void SeedPlant(string db)
    {
        SeedPair(db);
        Sql(db, """
            INSERT INTO events (id, orchid_id, kind, event_date, note, fertilizer) VALUES
                (40, 5, 'Repotting', '2022-05', 'Roots after trimming', ''),
                (41, 5, 'General note', NULL, 'New leaf', '');
            """);
        var store = new OrchidStore(db);
        var plant = Download(db, "plant.jpg", Camera());
        var roots = Download(db, "roots.jpg", Camera(6));
        store.Import(5, null, [(plant, "2021", "Whole plant"), (roots, "2023-02", "First"),
            (plant, null, "Old download"), (plant, "2023-02", "Second")]);
        store.Import(5, 41, [(plant, null, "Leaf")]);
        store.Import(5, 40, [(roots, null, "Trimmed")]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task BrowseBothAlbumsWithoutBloomsThenCorrectAnEventAndFindItsPictureAtTheNewDate(bool keyboard) =>
        MainPhotoSkia.RunAsync(BrowseAndCorrectAsync, keyboard);

    private static Task BrowseAndCorrectAsync(bool keyboard) =>
        CollectionAppDriver.RunWithSetupAsync(SeedPlant, async app =>
        {
            var photos = Rows(app.DatabasePath);
            app.Search("Vanda");
            await app.OpenPhotoProfileByKeyboardAsync(5);
            var roots = Entry(app);
            var leaf = Entry(app, 41);
            await app.EnterProfileAlbumAsync(keyboard);
            await app.AssertDiaryPhotoAsync(2, 1, 4, "February 2023", "First", main: false);
            app.SelectDiaryPhoto(1, keyboard);
            await app.AssertDiaryPhotoAsync(1, 3, 4, "2021", "Whole plant", main: true);
            app.SwitchDiaryAlbum(toEvents: true, keyboard);
            await app.AssertEventOrderAsync(keyboard, roots, leaf);
            app.AssertDiaryEventPixels(96, 64, "RGBY");
            app.SelectDiaryEvent(0, keyboard);
            await app.AssertEventDiaryAsync(roots);
            app.AssertDiaryEventPixels(64, 96, "BRYG");
            app.SwitchDiaryAlbum(toEvents: false, keyboard);
            await app.AssertProfileAlbumAsync(1, 2, 4, 1, 3);
            await app.ReturnToProfileAsync(keyboard);
            Assert.Equal("Vanda", app.SearchText);
            await app.EditTimelineEventAsync(1, kind: "Pest control", date: "2024-06-02");
            var corrected = leaf with { Kind = "Pest control", Date = "2024-06-02" };
            await app.EnterHistoryDiaryAsync(corrected, 1, preview: null, keyboard);
            await app.AssertEventDiaryAsync(corrected);
            app.AssertDiaryEventPixels(96, 64, "RGBY");
            await app.AssertEventOrderAsync(keyboard, corrected, roots);
            await app.ReturnToHistoryAsync(corrected, 1, preview: null, keyboard);
            Assert.Equal(photos, Rows(app.DatabasePath));
        }, entryPoint: typeof(SkiaPhotoReview));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task CountOpensTheFirstPictureAndAPreviewOpensItsExactPhotoEvenAfterSwitchingAlbums(bool keyboard) =>
        MainPhotoSkia.RunAsync(OpenMatchingEventsAsync, keyboard);

    private static Task OpenMatchingEventsAsync(bool keyboard) =>
        CollectionAppDriver.RunWithSetupAsync(db =>
        {
            SeedHistory(db);
            // Give the last picture visibly different pixels from the first and middle ones.
            var store = new OrchidStore(db);
            var last = Assert.Single(store.EventPictures(5), picture => picture.Id == 6);
            var path = Download(db, "last.jpg", Camera(6));
            Assert.Equal((true, false), store.ChangePicture(5, last, store.ReviewReplacement(5, 40, path)));
        }, async app =>
        {
            await app.OpenPhotoProfileByKeyboardAsync(5);
            var source = Entry(app);
            var other = Entry(app, 401);
            await app.EnterHistoryDiaryAsync(source, 3, preview: null, keyboard);
            await app.AssertEventDiaryAsync(source, numbered: true);
            app.AssertDiaryEventPixels(96, 64, "RGBY");
            // #4012 has no pictures, #45 was removed, and #42 belongs to the other Vanda.
            await app.AssertEventOrderAsync(keyboard, other, source);
            app.SelectDiaryEvent(0, keyboard);
            await app.AssertEventDiaryAsync(other, numbered: true);
            app.AssertDiaryEventPixels(96, 64, "YBGR");
            await app.ReturnToHistoryAsync(source, 3, preview: null, keyboard);
            app.AssertDistinctDiaryOpeners(source, 3);
            app.AssertDistinctDiaryOpeners(other, 1);
            await app.EnterHistoryDiaryAsync(source, 3, preview: 1, keyboard);
            await app.AssertEventDiaryAsync(source, numbered: true);
            app.AssertDiaryEventPixels(32, 48, "BRYG");
            app.SwitchDiaryAlbum(toEvents: false, keyboard);
            await app.AssertProfileAlbumAsync(1, 2, 1);
            await app.ReturnToHistoryAsync(source, 3, preview: 1, keyboard);
        }, entryPoint: typeof(SkiaPhotoReview));

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public Task AnEventOnlyPlantKeepsTheCompactProfileAndShowsAllSixRecordedKindsInHistoryOrder(
        bool archive, bool keyboard) =>
        CollectionAppDriver.RunWithSetupAsync(db =>
        {
            SeedPair(db);
            Sql(db, """
                INSERT INTO events (id, orchid_id, kind, event_date, note, fertilizer) VALUES
                    (40, 5, 'Bloom', '2023-05-01', 'First flower', ''),
                    (41, 5, 'Repotting', '2023-05-01', 'Root check', ''),
                    (42, 5, 'Division', '2022', 'Two pieces', ''),
                    (43, 5, 'General note', NULL, 'From the old camera', ''),
                    (44, 5, 'Fertilizing', '2023-05', 'Half strength', 'Grow'),
                    (45, 5, 'Pest control', '2024', '', '');
                """);
            var store = new OrchidStore(db);
            var source = Download(db, "orchid.jpg", Camera());
            foreach (var id in new long[] { 42, 45, 44, 40, 43, 41 })
                store.Import(5, id, [(source, null, "")]);
            if (archive)
                Assert.True(store.Archive(5, "Sold", "2025", ""));
        }, async app =>
        {
            if (archive)
                app.SwitchToArchive();
            await app.SelectOrchidAsync(5);
            await app.AssertCompactEmptyProfileAsync();
            var undated = Entry(app, 43);
            HistoryEntry[] order = [Entry(app, 45), Entry(app, 41), Entry(app), Entry(app, 44), Entry(app, 42), undated];
            await app.EnterHistoryDiaryAsync(undated, 1, preview: 0, keyboard);
            await app.AssertEventDiaryAsync(undated);
            await app.AssertEventOrderAsync(keyboard, order);
            await app.ReturnToHistoryAsync(undated, 1, preview: 0, keyboard);
            app.ScrollProfileToTop();
            await app.AssertCompactEmptyProfileAsync();
            Assert.All(Rows(app.DatabasePath), photo => Assert.Null(photo.Main));
        });

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public Task TheSelectedEntryReflowsAndClosingRestoresTheScrolledPreviewSearchAndOrchid(bool dark, bool keyboard) =>
        CollectionAppDriver.RunWithSetupAsync(SeedLongHistory, async app =>
        {
            app.SetDiaryDisplay(dark, larger: true);
            app.Search("Vanda");
            await app.SelectOrchidAsync(5);
            var source = Entry(app);
            var other = Entry(app, 401);
            var position = await app.EnterHistoryDiaryAsync(source, 12, preview: 5, keyboard);
            await app.AssertEventDiaryAsync(source, numbered: true);
            app.AssertEventDiaryLayout(narrow: false);
            app.ResizeEventDiary(narrow: true);
            await app.AssertEventDiaryAsync(source, numbered: true);
            app.ResizeEventDiary(narrow: false);
            await app.AssertEventDiaryAsync(source, numbered: true);
            app.SelectDiaryEvent(0, keyboard);
            await app.AssertEventDiaryAsync(other, numbered: true);
            await app.ReturnToHistoryAsync(source, 12, preview: 5, keyboard);
            app.AssertHistoryPosition(position);
        }, new(1280, 800));

    [Fact]
    public Task RecoveryKeepsTiedAndUndatedPicturesSeparateFromEachSameNameRelativeAndUnrelatedPlant() =>
        Run(db =>
        {
            SeedPlant(db);
            var store = new OrchidStore(db);
            var division = Assert.IsType<long>(store.SaveEvent(5, new(null, "Division", "2020", "Split"), "Vanda Blue"));
            var file = Download(db, "split.jpg", Camera(3));
            store.Import(5, division, [(file, null, "Mother")]);
            var child = Assert.Single(store.ListAll(), plant => plant.Origin is not null);
            foreach (var id in new[] { child.Id, 17L })
            {
                var visit = Assert.IsType<long>(store.SaveEvent(id, new(null, "General note", null, "New leaf")));
                store.Import(id, null, [(file, "2020", "Separate profile")]);
                store.Import(id, visit, [(file, null, "Separate event")]);
            }
        }, async app =>
        {
            var path = Destination(app.DatabasePath);
            var saved = Rows(app.DatabasePath);
            await app.SaveFromMenuAsync(path);
            await app.AddOrchidAsync("After backup");
            Assert.NotNull(await app.RecoverReviewedAsync(path, RecoveryReview.WithPhotos));
            await app.ReopenAsync();
            var restored = Rows(app.DatabasePath);
            Assert.Equal(saved.Select(row => row.Id), restored.Select(row => row.Id));
            Assert.Distinct(restored.Select(row => row.Key));
            foreach (var (original, row) in saved.Zip(restored))
            {
                Assert.DoesNotContain(saved, prior => prior.Key == row.Key);
                Assert.Equal(original with { Key = row.Key }, row);
            }
            await app.SelectOrchidAsync(5);
            var division = Assert.Single(app.TimelineEntries, entry => entry.Kind == "Division");
            HistoryEntry[] motherEvents = [Entry(app), division, Entry(app, 41)];
            await app.EnterProfileAlbumAsync(keyboard: true);
            await app.AssertProfileAlbumAsync(1, 2, 4, 1, 3);
            app.SelectDiaryPhoto(3, keyboard: true);
            await app.AssertDiaryPhotoAsync(3, 4, 4, "Date unknown", "Old download", main: false);
            app.SwitchDiaryAlbum(toEvents: true, keyboard: true);
            await app.AssertEventOrderAsync(true, motherEvents);
            await app.ReturnToProfileAsync(keyboard: true);

            var child = Assert.Single(app.VisibleOrchids, plant => plant.Origin is not null);
            await app.SelectOrchidAsync(child.Id);
            var profile = Assert.Single(saved, row => row.Main == child.Id);
            var childEvent = Assert.Single(app.TimelineEntries);
            await app.OpenProfileAlbumAsync(profile.Id, [profile.Id]);
            app.SwitchDiaryAlbum(toEvents: true, keyboard: false);
            await app.AssertEventOrderAsync(false, childEvent);
            var picture = Assert.Single(saved, row => row.Orchid == child.Id && row.Event == childEvent.EventId);
            await app.ReviewDiaryEventRemovalAsync(picture.Id, keyboard: true);
            await app.CancelDiaryEventRemovalAsync(keyboard: true);
            Assert.Equal(child, app.SelectedOrchid);
        });
}
