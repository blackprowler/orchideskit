using Avalonia;
using Orchideskit.Tests.Harness;
using Orchideskit.Tests.Specs.Persistence;
using SkiaSharp;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PhotoStorageData;
using static Orchideskit.Tests.Specs.Persistence.PortableBackupData;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class PortableRecoveryWorkflowSpecs
{
    [Theory]
    [InlineData(720, 600, false, false)]
    [InlineData(720, 600, false, true)]
    [InlineData(720, 600, true, false)]
    [InlineData(720, 600, true, true)]
    [InlineData(1280, 800, false, false)]
    [InlineData(1280, 800, false, true)]
    [InlineData(1280, 800, true, false)]
    [InlineData(1280, 800, true, true)]
    public Task OmissionWarnsBeforeReplacementCancelPreservesReadingPositionAndTheDisplayedCopyUndoesRecovery(
        int width, int height, bool dark, bool keyboard) =>
        CollectionAppDriver.RunWithSetupAsync(SeedHistory, async app =>
        {
            var position = await app.ReadBeforeBackupAsync(dark);
            var previous = new RecoveryDiary(app.DatabasePath);
            var undo = new DiarySnapshot(app.DatabasePath);
            var (path, expected) = Incoming(app.DatabasePath, includePhotos: false);
            var before = LiveFiles(app.DatabasePath);

            await app.RecoverReviewedAsync(path, RecoveryReview.WithoutPhotos, keyboard, cancel: true);

            app.AssertReturnedFromBackup(position);
            Assert.Equal(before, LiveFiles(app.DatabasePath));
            Assert.Empty(Files(RecoveryFolder(app.DatabasePath)));
            var safety = await app.RecoverReviewedAsync(path, RecoveryReview.WithoutPhotos, keyboard);
            Assert.NotNull(safety);
            undo.AssertPackage(safety);
            Assert.Null(app.SelectedOrchid);
            Assert.Equal(app.OpenStore().List(), app.VisibleOrchids);
            expected.AssertRecovered(app.DatabasePath, includePhotos: false);
            AssertNoDebris(app.DatabasePath);
            var redo = await app.RecoverReviewedAsync(safety, RecoveryReview.WithPhotos, keyboard);

            Assert.NotNull(redo);
            Assert.NotEqual(safety, redo);
            await app.ReopenAsync();
            previous.AssertRecovered(app.DatabasePath);
            AssertNoDebris(app.DatabasePath);
            undo.AssertPackage(safety);
        }, new Size(width, height));

    [Fact]
    public Task TheNormalBackupMenuAndOfflineRecoveryKeepArchivedMainAndRestoreTheExactRemovedBloomWithItsPhoto() =>
        CollectionAppDriver.RunWithSetupAsync(SeedWindow, async app =>
        {
            var path = Destination(app.DatabasePath);
            var saved = new DiarySnapshot(app.DatabasePath);
            var expected = new RecoveryDiary(app.DatabasePath);
            var plant = Assert.Single(expected.Plants, p => p.Id == 5);
            var removed = Assert.Single(ReadEvents(app.DatabasePath), e => e.RemovedAt is not null);
            Assert.Equal(41L, removed.Entry.EventId);
            app.SwitchToArchive();
            await app.SaveFromMenuAsync(path);
            saved.AssertPackage(path);
            await app.ReopenAsync(database =>
            {
                File.Delete(database);
                Directory.Delete(database + ".files", recursive: true);
                new OrchidStore(database).Add("Unrelated plant");
            });

            Assert.NotNull(await app.RecoverReviewedAsync(path, RecoveryReview.WithPhotos));
            File.Delete(path);
            expected.AssertRecovered(app.DatabasePath);
            Assert.DoesNotContain(removed.Entry, app.OpenStore().History(5));
            await app.OpenActivityAsync();
            await app.OpenRecentlyRemovedAsync();
            Assert.Equal(1, app.RemovedCount);
            app.SelectRemovedEntry(0, plant, removed.Entry);
            app.PreviewRestoration(plant, removed.Entry);
            await app.ConfirmEventChangeAsync();
            await app.ReopenAsync();

            var store = app.OpenStore();
            Assert.Contains(removed.Entry, store.History(5));
            Assert.Equal(5L, Sql(app.DatabasePath, "SELECT id FROM photos WHERE orchid_id = 5 AND event_id = 41;"));
            Assert.Equal(Camera(6), await File.ReadAllBytesAsync(store.Original(5)));
            Assert.Equal(3L, Sql(app.DatabasePath, "SELECT id FROM photos WHERE main_for = 17;"));
            Assert.Equal(Picture(SKEncodedImageFormat.Webp), await File.ReadAllBytesAsync(store.Original(3)));
            AssertNoDebris(app.DatabasePath);
        });

    [Fact]
    public Task TheNormalPickerAlsoOffersThePhotoFreeChoiceAndResetsToFullForTheNextBackup() =>
        CollectionAppDriver.RunWithSetupAsync(SeedWindow, async app =>
        {
            var omitted = Destination(app.DatabasePath);
            var full = Path.Combine(app.DataDirectory, "Full.zip");
            var source = new DiarySnapshot(app.DatabasePath);

            await app.SavePortableAsync(omitted, includePhotos: false);
            Assert.Contains("without photos", app.StatusMessage, StringComparison.OrdinalIgnoreCase);
            source.AssertPackage(omitted, includePhotos: false);
            await app.SaveFromMenuAsync(full);
            source.AssertPackage(full);
        });

    [Fact]
    public Task OlderDatabasesAlsoWarnAndTheDisplayedSafetyCopyRestoresPicturesDespiteReusedIds() =>
        CollectionAppDriver.RunWithSetupAsync(SeedWindow, async app =>
        {
            var legacy = Path.Combine(app.DataDirectory, "Older.db");
            CreateVersionTwelve(legacy);
            var source = await File.ReadAllBytesAsync(legacy);
            var events = ReadEvents(legacy);
            var previous = new RecoveryDiary(app.DatabasePath);
            var pending = app.OpenStore().PreparePreview(1);
            await app.SelectOrchidAsync(5);

            var safety = await app.RecoverReviewedAsync(legacy, RecoveryReview.WithoutPhotos);

            Assert.NotNull(safety);
            AssertPreserved(app.DatabasePath, events);
            Assert.Null(app.SelectedOrchid);
            Assert.Null(pending());
            AssertNoDebris(app.DatabasePath);
            Assert.NotNull(await app.RecoverReviewedAsync(safety, RecoveryReview.WithPhotos));
            previous.AssertRecovered(app.DatabasePath);
            Assert.Equal(source, await File.ReadAllBytesAsync(legacy));
        });

    [Theory]
    [InlineData("incomplete")]
    [InlineData("blocked safety")]
    [InlineData("changed live original")]
    public Task FailureOffersRetryAndDoesNotTurnAnOrdinaryErrorIntoPermissionToReplaceWithoutUndo(string error) =>
        CollectionAppDriver.RunWithSetupAsync(SeedHistory, async app =>
        {
            var position = await app.ReadBeforeBackupAsync(dark: false);
            var (path, expected) = Incoming(app.DatabasePath);
            var folder = RecoveryFolder(app.DatabasePath);
            var badFile = error switch
            {
                "incomplete" => path,
                "blocked safety" => folder,
                "changed live original" => app.OpenStore().Original(5),
                _ => throw new InvalidOperationException($"Unknown recovery failure scenario '{error}'.")
            };
            var original = File.Exists(badFile) ? await File.ReadAllBytesAsync(badFile) : null;
            if (error == "incomplete")
                RemoveOriginal(badFile);
            else
                await File.WriteAllBytesAsync(badFile, Camera(3));
            var changed = await File.ReadAllBytesAsync(badFile);
            var before = LiveFiles(app.DatabasePath);

            await app.RejectRecoveryAsync(path);

            app.AssertReturnedFromBackup(position);
            Assert.Equal(changed, await File.ReadAllBytesAsync(badFile));
            Assert.Equal(before, LiveFiles(app.DatabasePath));
            Assert.Empty(Files(folder));
            if (original is null)
                File.Delete(badFile);
            else
                await File.WriteAllBytesAsync(badFile, original);
            Assert.NotNull(await app.RecoverReviewedAsync(path, RecoveryReview.WithPhotos));
            expected.AssertRecovered(app.DatabasePath);
        });

    [Theory]
    [InlineData("omitted instead")]
    [InlineData("another full backup")]
    [InlineData("linked source")]
    [InlineData("linked original")]
    public Task AChangeAfterReviewCannotUseTheEarlierConfirmation(string change) =>
        CollectionAppDriver.RunWithSetupAsync(SeedWindow, async app =>
        {
            var (path, expected) = Incoming(app.DatabasePath);
            var original = await File.ReadAllBytesAsync(path);
            var alternate = Path.Combine(app.DataDirectory, "Alternate.zip");
            var store = app.OpenStore();
            store.SavePortable(alternate, includePhotos: change != "omitted instead");
            var before = LiveFiles(app.DatabasePath);
            string? alias = null;
            void ChangeFile()
            {
                if (change is "linked source" or "linked original")
                    alias = AddLink(app.DataDirectory, change == "linked source" ? path : store.Original(1));
                else
                    File.Copy(alternate, path, overwrite: true);
            }

            var result = await app.RecoverReviewedAsync(path, RecoveryReview.WithPhotos, afterReview: ChangeFile);

            Assert.Null(result);
            app.AssertRecoveryRetry();
            Assert.Equal(before, LiveFiles(app.DatabasePath));
            Assert.Empty(Files(RecoveryFolder(app.DatabasePath)));
            if (alias is not null)
            {
                Assert.True(File.Exists(alias));
                File.Delete(alias);
            }
            else
                Assert.Equal(await File.ReadAllBytesAsync(alternate), await File.ReadAllBytesAsync(path));
            await File.WriteAllBytesAsync(path, original);
            Assert.NotNull(await app.RecoverReviewedAsync(path, RecoveryReview.WithPhotos));
            expected.AssertRecovered(app.DatabasePath);
        });

    [Fact]
    public Task CloseAndEditingStayBlockedWithTheLeaseHeldWhileOriginalsAreWaitingForCommit() =>
        CollectionAppDriver.RunWithSetupAsync(SeedWindow, async app =>
        {
            var before = new DiarySnapshot(app.DatabasePath);
            var (path, expected) = Incoming(app.DatabasePath);

            var safety = await app.CloseDuringRecoveryAsync(path);

            before.AssertPackage(safety);
            await app.ReopenAsync(_ => Assert.False(app.HoldsCollectionLease));
            expected.AssertRecovered(app.DatabasePath);
        });

    private static void SeedHistory(string path)
    {
        SeedWindow(path);
        Sql(path, """
            WITH RECURSIVE numbers(i) AS (SELECT 1 UNION ALL SELECT i+1 FROM numbers WHERE i < 18)
            INSERT INTO events (orchid_id, kind, event_date, note, fertilizer)
            SELECT 5, 'Bloom', '2022', 'Reading position ' || i, '' FROM numbers;
            """);
    }
}
