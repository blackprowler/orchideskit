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
public sealed class EventPhotoCorrectionReviewSpecs
{
    [Fact]
    public Task RemovalShowsTheChosenCropAndReplacementWarnsAboutAnotherEventsOriginalBeforeChangingPixels() =>
        MainPhotoSkia.RunAsync(ReviewPixelsAsync);

    private static Task ReviewPixelsAsync() =>
        Run(SeedHistory, async app =>
        {
            var db = app.DatabasePath;
            var source = await ManageMiddleAsync(app, keyboard: true);
            var events = ReadEvents(db);
            var before = Rows(db);
            var files = ManagedFiles(db);
            var repeat = Download(db, "renamed.jpg", Camera(3));
            app.AssertCorrectionPixels("BRYG", confirmation: false);
            await app.ReviewEventRemovalAsync(5, keyboard: true);
            app.AssertCorrectionPixels("BRYG", confirmation: true);
            await app.CancelEventCorrectionAsync("Remove", 5, keyboard: true);
            await app.CancelEventReplacementPickerAsync(5);
            await app.ReviewEventReplacementAsync(5, repeat, keyboard: true, duplicate: true);
            app.AssertCorrectionPixels("YBGR", confirmation: true);
            await app.CancelEventCorrectionAsync("Replace", 5, keyboard: true);
            app.AssertCorrectionPixels("BRYG", confirmation: false);
            Assert.Equal(before, Rows(db));
            Assert.Equal(files, ManagedFiles(db));

            await app.ReviewEventReplacementAsync(5, repeat, keyboard: true, duplicate: true);
            await app.SaveEventCorrectionAsync("Replace", keyboard: true);
            await app.AssertEventCorrectionAsync(source, 3, "replaced");
            app.AssertEventPixels(source, 1, "YBGR");
            app.AssertEventPixels(source, 2, "RGBY");
            Assert.Equal(events, ReadEvents(db));
            var saved = Rows(db);
            Assert.NotEqual(before[4].Key, saved[4].Key);
            Assert.Equal(before[4] with { Key = saved[4].Key, Digest = before[6].Digest }, saved[4]);
            Assert.Equal(before.Where(row => row.Id != 5), saved.Where(row => row.Id != 5));
            Assert.Equal(Camera(3), File.ReadAllBytes(repeat));
            await app.ReopenAsync();
            await ManageMiddleAsync(app, keyboard: true);
            app.AssertCorrectionPixels("YBGR", confirmation: false);
            await app.CancelPhotoManagerAsync(source, keyboard: true);
            Assert.Equal(saved, Rows(db));
        }, entryPoint: typeof(SkiaPhotoReview));

    [Fact]
    public Task ChangingTheReviewedFileRequiresAFreshChoiceWithoutLosingTheOriginalOrChosenRow() =>
        Run(SeedHistory, async app =>
        {
            var source = await ManageMiddleAsync(app);
            var db = app.DatabasePath;
            var before = Rows(db);
            var files = ManagedFiles(db);
            var next = Download(db, "different.jpg", Camera(6));
            await app.ReviewEventReplacementAsync(5, next);
            File.WriteAllBytes(next, Camera(3));
            await app.RejectEventCorrectionAsync("Replace", "changed");
            await app.CancelEventCorrectionAsync("Replace", 5, keyboard: false);
            Assert.Equal(before, Rows(db));
            Assert.Equal(files, ManagedFiles(db));
            await app.ReviewEventReplacementAsync(5, next, duplicate: true);
            await app.SaveEventCorrectionAsync("Replace");
            await app.AssertEventCorrectionAsync(source, 3, "replaced");
            Assert.Equal(2, app.EventPhotoPickerRequests);
            Assert.Equal(Camera(3), File.ReadAllBytes(app.OpenStore().Original(5)));
        });

    [Fact]
    public Task ADelayedSelectedPreviewCannotBeRemovedUsingTheOtherPicturesImage() =>
        Run(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var target = Assert.Single(Rows(db), row => row.Event == 40);
            File.Delete(Path.Combine(PreviewsFor(db), target.Key + ".jpg"));
            await app.HoldPreviewPublicationAsync(async () =>
            {
                await app.SelectOrchidAsync(5);
                await app.ManageEventPhotosAsync(Entry(app), 1);
                await app.AssertRemovalNeedsImageAsync(target.Id, failed: false);
                Assert.Equal(target, Assert.Single(Rows(db), row => row.Event == 40));
            });
            await app.SelectManagedPhotoAsync(0, target.Id, target.Caption);
            await app.ReviewEventRemovalAsync(target.Id);
            await app.CancelEventCorrectionAsync("Remove", target.Id, keyboard: true);
            await app.CancelPhotoManagerAsync(Entry(app));
        });

    [Fact]
    public Task AnUnavailablePreviewBlocksRemovalUntilHistoryCanDisplayThePictureAgain() =>
        Run(SeedHistory, async app =>
        {
            var db = app.DatabasePath;
            var before = Rows(db);
            var preview = Path.Combine(PreviewsFor(db), before[2].Key + ".jpg");
            File.Delete(preview);
            Directory.CreateDirectory(preview);
            await app.SelectOrchidAsync(5);
            await app.WaitForHistoryImageFailureAsync();
            var source = Entry(app);
            await app.ManageEventPhotosAsync(source, 3);
            await app.AssertRemovalNeedsImageAsync(3, failed: true);
            Directory.Delete(preview);
            await app.CancelPhotoManagerAsync(source);
            Assert.Equal(before, Rows(db));
            await app.ReloadHistoryAsync();
            await app.AssertEventPicturesAsync(source, 3);
            await app.ManageEventPhotosAsync(source, 3);
            await app.SelectManagedPhotoAsync(0, 3, "Bloom caption");
            await app.ReviewEventRemovalAsync(3);
            await app.CancelEventCorrectionAsync("Remove", 3, keyboard: false);
            await app.CancelPhotoManagerAsync(source);
            Assert.Equal(before, Rows(db));
        });

    [Fact]
    public Task ReplacingInScrolledHistoryPreservesSearchAndPositionAndReleasesThePickerOnCancellation() =>
        Run(SeedLongHistory, async app =>
        {
            app.Search("Vanda");
            await app.SelectOrchidAsync(5);
            var source = Entry(app);
            var position = await app.ManageEventPhotosAsync(source, 12, keyboard: true);
            await app.SelectManagedPhotoAsync(1, 5, "Opened today", keyboard: true);
            await app.HoldEventReplacementPickerAsync(5);
            var next = Download(app.DatabasePath, "next.jpg", Camera(3));
            await app.ReviewEventReplacementAsync(5, next, duplicate: true);
            await app.SaveEventCorrectionAsync("Replace");
            await app.AssertEventCorrectionAsync(source, 12, "replaced");
            app.AssertHistoryPosition(position);
            Assert.Equal(2, app.EventPhotoPickerRequests);
        }, new(720, 600));
}
