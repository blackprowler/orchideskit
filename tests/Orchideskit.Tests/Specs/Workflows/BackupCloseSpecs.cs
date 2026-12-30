using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class BackupCloseSpecs
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task RepeatedCloseDuringBackupKeepsTheLeaseAndSuccessRequiresAFreshClose(bool replace) =>
        CollectionAppDriver.RunWithSetupAsync(SeedCollection, async app =>
        {
            var folder = Directory.CreateDirectory(Path.Combine(app.DataDirectory, "copies"));
            var destination = Path.Combine(folder.FullName, "snapshot.zip");
            if (replace)
                new OrchidStore(destination).Add("Previous collection");
            var plants = app.OpenStore().ListAll();
            var events = ReadSessions(app.DatabasePath);

            await app.CloseDuringBackupAsync(destination, replace);
            Assert.Equal("Backup saved with photos.", app.StatusMessage);
            await app.RequireFreshCloseAfterBackupAsync();
            Assert.Equal(destination, Assert.Single(Directory.GetFileSystemEntries(folder.FullName)));
            Assert.Equal(plants, app.OpenStore().ListAll());
            Assert.Equal(events, ReadSessions(app.DatabasePath));
            AssertRecoverable(app, destination);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task CancellingAfterCloseKeepsThePreviousBackupAndAllowsAnotherChoice(bool atReplacement) =>
        CollectionAppDriver.RunWithSetupAsync(SeedCollection, async app =>
        {
            var folder = Directory.CreateDirectory(Path.Combine(app.DataDirectory, "copies"));
            var previous = Path.Combine(folder.FullName, "previous.zip");
            new OrchidStore(previous).Add("Previous collection");
            var original = File.ReadAllBytes(previous);
            var plants = app.OpenStore().ListAll();
            var events = ReadSessions(app.DatabasePath);

            if (atReplacement)
                await app.CloseDuringBackupConfirmationThenCancelAsync(previous);
            else
                await app.CloseDuringBackupPickerThenCancelAsync();
            Assert.Equal("Backup cancelled.", app.StatusMessage);
            app.AssertBackupCanRetry();
            Assert.Equal(previous, Assert.Single(Directory.GetFileSystemEntries(folder.FullName)));
            Assert.Equal(original, File.ReadAllBytes(previous));
            Assert.Equal(plants, app.OpenStore().ListAll());
            Assert.Equal(events, ReadSessions(app.DatabasePath));

            var next = Path.Combine(folder.FullName, "another.zip");
            await app.BackUpToAsync(next);
            Assert.Equal("Backup saved with photos.", app.StatusMessage);
            app.AssertBackupCanRetry();
            Assert.Equal(original, File.ReadAllBytes(previous));
            AssertRecoverable(app, next);
            await app.RequireFreshCloseAfterBackupAsync();
        });

    [Fact]
    public Task FailedReplacementAfterClosePreservesBothCollectionsAndLetsMeRetry() =>
        CollectionAppDriver.RunWithSetupAsync(SeedCollection, async app =>
        {
            var folder = Directory.CreateDirectory(Path.Combine(app.DataDirectory, "copies"));
            var destination = Path.Combine(folder.FullName, "previous.zip");
            new OrchidStore(destination).Add("Previous collection");
            var original = File.ReadAllBytes(destination);
            var plants = app.OpenStore().ListAll();
            var events = ReadSessions(app.DatabasePath);
            // A destination with an active journal must be rejected after staging begins.
            var journal = destination + "-journal";
            File.WriteAllText(journal, "In use");

            await app.CloseDuringBackupAsync(destination, replace: true);
            Assert.StartsWith("Couldn’t back up", app.StatusMessage);
            app.AssertBackupCanRetry();
            Assert.Equal("In use", File.ReadAllText(journal));
            Assert.Equal(original, File.ReadAllBytes(destination));
            Assert.Equal(plants, app.OpenStore().ListAll());
            Assert.Equal(events, ReadSessions(app.DatabasePath));
            File.Delete(journal);
            Assert.Equal(destination, Assert.Single(Directory.GetFileSystemEntries(folder.FullName)));

            await app.CloseDuringBackupAsync(destination, replace: true);
            Assert.Equal("Backup saved with photos.", app.StatusMessage);
            await app.RequireFreshCloseAfterBackupAsync();
            Assert.Equal(destination, Assert.Single(Directory.GetFileSystemEntries(folder.FullName)));
            AssertRecoverable(app, destination);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task EachCloseExplainsWhenToTryAgainEvenWhileBrowsingActivity(bool browseActivity) =>
        CollectionAppDriver.RunWithSetupAsync(SeedCollection, async app =>
        {
            await app.AssertBackupCloseExplanationAsync(browseActivity);
            app.AssertBackupOutcome("Backup cancelled.");
        });

    private static void SeedCollection(string path)
    {
        var store = new OrchidStore(path);
        var mother = store.Add("Vanda Blue");
        var duplicate = store.Add(mother.Name);
        Assert.NotNull(store.SaveEvent(mother.Id, new(null, "Division", "2024-02", "Two shoots"), "Child"));
        Assert.NotNull(store.SaveEvent(duplicate.Id, new(null, "Bloom", "2023", "Three flowers")));
        Assert.True(store.Archive(duplicate.Id, "Sold", "2025", "Spring show"));
    }

    private static void AssertRecoverable(CollectionAppDriver app, string destination)
    {
        var snapshot = File.ReadAllBytes(destination);
        var live = app.OpenStore();
        var path = Path.Combine(app.DataDirectory, "recovered.db");
        var (plants, safety) = new OrchidStore(path).Recover(destination, replace: false);
        Assert.Null(safety);
        Assert.Equal(live.ListAll(), plants);
        var reopened = new OrchidStore(path);
        Assert.Equal(plants, reopened.ListAll());
        foreach (var plant in plants)
            Assert.Equal(live.History(plant.Id), reopened.History(plant.Id));
        Assert.Equal(ReadSessions(app.DatabasePath), ReadSessions(path));
        Assert.Equal(snapshot, File.ReadAllBytes(destination));
    }
}
