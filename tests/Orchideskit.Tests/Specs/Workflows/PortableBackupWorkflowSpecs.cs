using Avalonia;
using Orchideskit.Tests.Harness;
using Orchideskit.Tests.Specs.Persistence;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PortableBackupData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class PortableBackupWorkflowSpecs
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
    public Task OmissionWarnsAndTheNextBackupDefaultsToPhotosWithSelectionAndReadingPositionIntact(
        int width, int height, bool dark, bool keyboard) =>
        CollectionAppDriver.RunWithSetupAsync(SeedLongHistory, async app =>
        {
            var position = await app.ReadBeforeBackupAsync(dark);
            var expected = new DiarySnapshot(app.DatabasePath);
            var before = LiveFiles(app.DatabasePath);
            var without = Destination(app.DatabasePath);
            var full = Path.Combine(app.DataDirectory, "Full.zip");
            app.EnablePortableBackup();

            await app.SavePortableAsync(without, includePhotos: false, keyboard: keyboard);
            AssertSaved(app, includePhotos: false);
            app.AssertReturnedFromBackup(position);
            expected.AssertPackage(without, includePhotos: false);
            Assert.Equal(before, LiveFiles(app.DatabasePath));

            await app.SavePortableAsync(full, keyboard: keyboard);
            AssertSaved(app, includePhotos: true);
            app.AssertReturnedFromBackup(position);
            expected.AssertPackage(full);
            Assert.Equal(before, LiveFiles(app.DatabasePath));
        }, new Size(width, height));

    [Fact]
    public Task MissingRemovedEventOriginalExplainsFailureAndRepairLetsMeRetryWithoutChangingMyDiary() =>
        CollectionAppDriver.RunWithSetupAsync(SeedWindow, async app =>
        {
            var destination = Destination(app.DatabasePath);
            var snapshot = new DiarySnapshot(app.DatabasePath);
            var key = Assert.IsType<string>(Sql(app.DatabasePath,
                "SELECT hex(file_key) FROM photos JOIN events ON event_id = events.id WHERE removed_at IS NOT NULL;"));
            var path = Path.Combine(app.DatabasePath + ".files", "Photos", "Originals", key);
            var original = await File.ReadAllBytesAsync(path);
            File.Delete(path);
            var before = LiveFiles(app.DatabasePath);
            app.EnablePortableBackup();

            await app.SavePortableAsync(destination);

            Assert.Contains("original", app.StatusMessage, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("try again", app.StatusMessage, StringComparison.OrdinalIgnoreCase);
            Assert.Empty(Directory.GetFileSystemEntries(Path.GetDirectoryName(destination)!));
            Assert.Equal(before, LiveFiles(app.DatabasePath));

            await File.WriteAllBytesAsync(path, original);
            await app.SavePortableAsync(destination);
            AssertSaved(app, includePhotos: true);
            snapshot.AssertPackage(destination);
        });

    [Fact]
    public Task EscapeAfterOptingOutAndRepeatedCloseCancelsBeforeThePickerAndResetsTheChoice() =>
        CollectionAppDriver.RunWithSetupAsync(SeedWindow, async app =>
        {
            var destination = Destination(app.DatabasePath);
            var snapshot = new DiarySnapshot(app.DatabasePath);
            var before = LiveFiles(app.DatabasePath);
            app.EnablePortableBackup();

            await app.CancelPortableChoiceAfterCloseAsync();

            app.AssertBackupOutcome("Backup cancelled.");
            app.AssertBackupCanRetry();
            Assert.Equal(before, LiveFiles(app.DatabasePath));
            await app.SavePortableAsync(destination);
            AssertSaved(app, includePhotos: true);
            snapshot.AssertPackage(destination);
            await app.FreshCloseAfterPortableBackupAsync();
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task EveryCloseDuringThePickerKeepsTheLeaseAndExplainsHowToCloseAfterCancellation(bool activity) =>
        CollectionAppDriver.RunWithSetupAsync(SeedWindow, async app =>
        {
            var before = LiveFiles(app.DatabasePath);
            app.EnablePortableBackup();

            await app.CancelPortablePickerAfterCloseAsync(activity);

            app.AssertBackupOutcome("Backup cancelled.");
            Assert.Equal(before, LiveFiles(app.DatabasePath));
            await app.FreshCloseAfterPortableBackupAsync();
        });

    [Fact]
    public Task ConfirmTheFinalPathWithCancelFocusedThenReplaceOnlyOnExplicitRetry() =>
        CollectionAppDriver.RunWithSetupAsync(SeedWindow, async app =>
        {
            var destination = Destination(app.DatabasePath);
            var previous = PreviousBackup(destination);
            var snapshot = new DiarySnapshot(app.DatabasePath);
            var before = LiveFiles(app.DatabasePath);
            app.EnablePortableBackup();

            await app.ConfirmPortableOverwriteAsync(destination, replace: false);

            app.AssertBackupOutcome("Backup cancelled.");
            Assert.Equal(previous, await File.ReadAllBytesAsync(destination));
            Assert.Equal(before, LiveFiles(app.DatabasePath));
            await app.ConfirmPortableOverwriteAsync(destination, replace: true);
            AssertSaved(app, includePhotos: true);
            snapshot.AssertPackage(destination);
            Assert.Equal(before, LiveFiles(app.DatabasePath));
            await app.FreshCloseAfterPortableBackupAsync();
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task CloseDuringTheBackgroundCopyWaitsForPublicationOrCleanupAndAlwaysRequiresAFreshClose(bool fail) =>
        CollectionAppDriver.RunWithSetupAsync(SeedWindow, async app =>
        {
            var destination = Destination(app.DatabasePath);
            var snapshot = new DiarySnapshot(app.DatabasePath);
            var before = LiveFiles(app.DatabasePath);

            await app.CloseDuringPortablePublicationAsync(destination, fail);

            if (fail)
            {
                Assert.StartsWith("Couldn’t back up", app.StatusMessage);
                Assert.False(File.Exists(destination));
            }
            else
            {
                AssertSaved(app, includePhotos: true);
                snapshot.AssertPackage(destination);
            }
            Assert.Equal(before, LiveFiles(app.DatabasePath));
            await app.FreshCloseAfterPortableBackupAsync();
        });

    private static void AssertSaved(CollectionAppDriver app, bool includePhotos)
    {
        Assert.Contains("saved", app.StatusMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(includePhotos ? "with photos" : "without photos", app.StatusMessage,
            StringComparison.OrdinalIgnoreCase);
    }

    private static void SeedLongHistory(string path)
    {
        SeedWindow(path);
        Sql(path, """
            WITH RECURSIVE numbers(i) AS (SELECT 1 UNION ALL SELECT i+1 FROM numbers WHERE i < 18)
            INSERT INTO events (orchid_id, kind, event_date, note, fertilizer)
            SELECT 5, 'Bloom', '2022', 'Reading position ' || i, '' FROM numbers;
            """);
    }
}
