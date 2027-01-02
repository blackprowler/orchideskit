using System.Diagnostics;
using Orchideskit.Tests.Harness;
using Orchideskit.Tests.Specs.Persistence;
using SkiaSharp;
using Xunit;
using Xunit.Abstractions;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Performance;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class PhotoCollectionScaleSpecs(ITestOutputHelper output)
{
    // Keep the existing collection sizes. Repeat synthetic downloads as separate managed
    // originals, including two pictures beyond the optimized long edge in each collection.
    private static OrchidStore SeedWithPhotos(string db, int plants, int heavy, int remaining)
    {
        var store = new OrchidStore(db);
        CollectionScaleSpecs.SeedLargeCollection(db, plants, heavy, remaining);
        var wide = Download(db, "whole.jpg", Picture(SKEncodedImageFormat.Jpeg, 2400, 1600));
        var detail = Download(db, "detail.jpg", Picture(SKEncodedImageFormat.Jpeg, 640, 480));
        var portrait = Download(db, "spike.jpg", Picture(SKEncodedImageFormat.Jpeg, 480, 640));
        store.Import(1, null, Enumerable.Range(1, 12)
            .Select(i => (i == 1 ? wide : portrait, (string?)"2024", $"Plant {i}")).ToArray());
        foreach (var plant in store.List().Take(20))
            store.Import(plant.Id, null, [(detail, "2024", "Whole plant")]);
        var blooms = store.History(1).Take(8).ToArray();
        foreach (var bloom in blooms)
        {
            var first = bloom == blooms[0] ? wide : portrait;
            store.Import(1, bloom.EventId, Enumerable.Range(1, 8)
                .Select(i => (i == 1 ? first : detail, (string?)null, $"Flower {i}")).ToArray());
        }
        File.Delete(wide);
        File.Delete(detail);
        File.Delete(portrait);
        var photos = Rows(db);
        Assert.Equal(96, photos.Length);
        Assert.Equal(21, photos.Count(photo => photo.Main.HasValue));
        Assert.Equal(64, photos.Count(photo => photo.Event.HasValue));
        return store;
    }

    [Theory]
    [InlineData(720, 600)]
    [InlineData(1280, 800)]
    public Task BrowseHeavyHistoryAndReturnFromTheLastActivityGroupToTheSameBloom(int width, int height) =>
        CollectionAppDriver.RunWithSetupAsync(db =>
        {
            var store = SeedWithPhotos(db, plants: 130, heavy: 100, remaining: 2400);
            SeedSession(db, new DateTime(2023, 12, 19, 15, 0, 0, DateTimeKind.Utc),
                new(null, "Division", "2023", "Split"), store.List().Take(2).ToArray());
        }, async app =>
        {
            var plants = app.VisibleOrchids;
            Assert.Equal(117, plants.Count);
            var last = plants[^1];
            Assert.Equal(1, last.Id);
            var watch = Stopwatch.StartNew();
            await app.GoToLastOrchidByKeyboardAsync();
            Assert.Equal(100, app.TimelineEntries.Count);
            var bloom = app.TimelineEntries[0];
            await app.WaitForMainPreviewAsync();
            await app.AssertEventPicturesAsync(bloom, 8);
            Record("Select plant through main and first eight thumbnails", watch);

            watch.Restart();
            await app.OpenActivityAsync(byKeyboard: true);
            Assert.Equal(2501, app.ActivityCount);
            app.GoToLastActivityGroupByKeyboard();
            app.AssertCollapsedGroup(2500, "Division", 2);
            app.ToggleFocusedActivityGroup();
            app.AssertActivityMembers(2500, plants[0], plants[1]);
            app.ToggleFocusedActivityGroup();
            app.AssertCollapsedGroup(2500, "Division", 2);
            await app.ReturnToOrchidByKeyboardAsync(last);
            Assert.Equal(100, app.TimelineEntries.Count);
            Assert.Equal(bloom, app.TimelineEntries[0]);
            Record("Activity round trip", watch);

            watch.Restart();
            await app.EnterHistoryDiaryAsync(bloom, 8, preview: 0, keyboard: true);
            await app.AssertEventDiaryAsync(bloom);
            app.AssertEventPictureLabel(1, 8, "Flower 1");
            Record("Open Bloom from History", watch);
            watch.Restart();
            app.StepInViewer(next: true, keyboard: true);
            await app.AssertEventDiaryAsync(bloom);
            app.AssertEventPictureLabel(2, 8, "Flower 2");
            Record("Advance one photo", watch);
            await app.ReturnToHistoryAsync(bloom, 8, preview: 0);
            ReportCollection(app.DatabasePath);
        }, new(width, height));

    [Fact]
    public void FullBackupAndReplacementPreserve500Plants5000EventsAndBothAlbumsWithUndo()
    {
        var directory = Directory.CreateTempSubdirectory("orchideskit-photo-scale-");
        try
        {
            var db = Path.Combine(directory.FullName, "collection.db");
            var store = SeedWithPhotos(db, plants: 500, heavy: 200, remaining: 4800);
            var watch = Stopwatch.StartNew();
            var all = store.ListAll();
            Record("List all", watch);
            Assert.Equal(500, all.Count);
            Assert.Equal(450, store.List().Count);
            watch.Restart();
            var history = store.History(1);
            Record("Read heavy History", watch);
            Assert.Equal(200, history.Count);
            var expected = new RecoveryDiary(db);
            var backup = PortableBackupData.Destination(db);
            long temporary = 0;
            watch.Restart();
            store.SavePortable(backup, staged: path => temporary = Size(path));
            Record("Full ZIP backup", watch);
            output.WriteLine($"Backup staging bytes={temporary} published ZIP bytes={Size(backup)}");

            store.Add("After backup");
            var undo = new DiarySnapshot(db);
            var safety = MeasureReplacement(store, db, backup);
            Assert.Equal(all, store.ListAll());
            Assert.Equal(history, store.History(1));
            undo.AssertPackage(safety);
            watch.Restart();
            expected.AssertRecovered(db);
            Record("Verify records and originals and rebuild previews", watch);
            AssertNoDebris(db);
            ReportCollection(db);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    // Sample at the existing commit boundaries. Do not scan unrelated system temp folders.
    private string MeasureReplacement(OrchidStore store, string db, string backup)
    {
        var previous = BytesIn(OriginalsFor(db));
        var staging = Path.Combine(db + ".files", "Staging");
        long safetyTemporary = 0, incoming = 0, operation = 0, journal = 0;
        var watch = Stopwatch.StartNew();
        var safety = store.RecoverObserved(backup,
            safetyStaged: path => safetyTemporary = Size(path),
            originalsStaged: () =>
            {
                incoming = BytesIn(OriginalsFor(db)) - previous;
                operation = BytesIn(staging);
                if (File.Exists(db + "-journal"))
                    journal = Size(db + "-journal");
            });
        Record("Replace including safety ZIP", watch);
        output.WriteLine($"Safety staging bytes={safetyTemporary} published safety ZIP bytes={Size(safety)}");
        output.WriteLine($"Before commit incoming original bytes={incoming} staging bytes={operation} journal bytes={journal}");
        Assert.Empty(Files(staging));
        return safety;
    }

    private void Record(string action, Stopwatch watch)
    {
        watch.Stop();
        using var host = Process.GetCurrentProcess();
        output.WriteLine($"{action} ms={watch.ElapsedMilliseconds} testhost working set bytes={host.WorkingSet64} " +
            $"process peak bytes={host.PeakWorkingSet64}");
    }

    private void ReportCollection(string db) =>
        output.WriteLine($"96 photos database bytes={Size(db)} originals bytes={BytesIn(OriginalsFor(db))} " +
            $"optimized bytes={BytesIn(PreviewsFor(db))}");

    private static long BytesIn(string folder) => Files(folder).Sum(Size);

    private static long Size(string path) => new FileInfo(path).Length;
}
