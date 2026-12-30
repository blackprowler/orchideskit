using Orchideskit.Tests.Harness;
using Orchideskit.Tests.Specs.Persistence;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PortableBackupData;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class PortableRecoveryRepairSpecs
{
    [Fact]
    public Task DamagedStartupKeepsEditsBlockedUntilAValidRecoveryPreservesTheDamagedDatabaseAndAllItsFiles() =>
        CollectionAppDriver.RunWithSetupAsync(SeedDamaged, async app =>
        {
            Assert.False(app.IsAddEnabled);
            Assert.True(app.IsMoreEnabled);
            Assert.Contains("damaged", app.StatusMessage, StringComparison.OrdinalIgnoreCase);
            var (path, expected) = Incoming(app.DatabasePath);
            var damaged = await File.ReadAllBytesAsync(app.DatabasePath);
            var files = ManagedFiles(app.DatabasePath);
            var before = LiveFiles(app.DatabasePath);

            await RejectIncompletePackageAsync(app, path);
            Assert.False(app.IsAddEnabled);
            Assert.Equal(before, LiveFiles(app.DatabasePath));
            await app.RecoverReviewedAsync(path, RecoveryReview.Damaged, cancel: true);
            Assert.False(app.IsAddEnabled);
            Assert.Equal(before, LiveFiles(app.DatabasePath));
            Assert.Empty(Files(RecoveryFolder(app.DatabasePath)));

            var repair = await app.RecoverReviewedAsync(path, RecoveryReview.Damaged);

            Assert.NotNull(repair);
            Assert.Equal(RecoveryFolder(app.DatabasePath), Path.GetDirectoryName(repair));
            Assert.Equal(damaged, await File.ReadAllBytesAsync(repair));
            Assert.Equal(files, ManagedFiles(repair));
            Assert.True(app.IsAddEnabled);
            Assert.Equal(app.OpenStore().List(), app.VisibleOrchids);
            await app.ReopenAsync();
            expected.AssertRecovered(app.DatabasePath);
            Assert.Equal(damaged, await File.ReadAllBytesAsync(repair));
            Assert.Equal(files, ManagedFiles(repair));
        });

    [Theory]
    [InlineData(1L)]
    [InlineData(3L)]
    [InlineData(5L)]
    public Task MissingOriginalNeedsSeparateConsentAndKeepsRecordsAndEverySurvivorForRepairWithoutPromisingUndo(
        long missing) =>
        CollectionAppDriver.RunWithSetupAsync(SeedForRepair, async app =>
        {
            var previous = new RecoveryDiary(app.DatabasePath);
            var (path, expected) = Incoming(app.DatabasePath);
            var store = app.OpenStore();
            File.Delete(store.Original(missing));
            await app.ReopenAsync();
            Assert.True(app.IsAddEnabled);
            var before = LiveFiles(app.DatabasePath);
            var files = ManagedFiles(app.DatabasePath);

            Assert.ThrowsAny<IOException>(() => store.Recover(path, replace: true));
            await RejectIncompletePackageAsync(app, path);
            Assert.Equal(before, LiveFiles(app.DatabasePath));
            await app.RecoverReviewedAsync(path, RecoveryReview.MissingOriginal, keyboard: true, cancel: true);
            Assert.Equal(before, LiveFiles(app.DatabasePath));
            Assert.Empty(Files(RecoveryFolder(app.DatabasePath)));

            var repair = await app.RecoverReviewedAsync(path, RecoveryReview.MissingOriginal);

            Assert.NotNull(repair);
            Assert.Equal(RecoveryFolder(app.DatabasePath), Path.GetDirectoryName(repair));
            Assert.Equal(files, ManagedFiles(repair));
            previous.AssertPreservedForRepair(repair);
            await app.ReopenAsync();
            expected.AssertRecovered(app.DatabasePath);
            Assert.Equal(files, ManagedFiles(repair));
            previous.AssertPreservedForRepair(repair);
        });

    [Theory]
    [InlineData(true, "blocked folder")]
    [InlineData(false, "blocked folder")]
    [InlineData(true, "linked survivor")]
    [InlineData(false, "linked survivor")]
    public Task IfAnySurvivorCannotBePreservedReplacementStopsUntilTheProblemIsFixed(bool damaged, string failure) =>
        CollectionAppDriver.RunWithSetupAsync(database =>
        {
            if (damaged)
                SeedDamaged(database);
            else
            {
                SeedForRepair(database);
                File.Delete(new OrchidStore(database).Original(5));
            }
        }, async app =>
        {
            var review = damaged ? RecoveryReview.Damaged : RecoveryReview.MissingOriginal;
            var (path, expected) = Incoming(app.DatabasePath);
            var source = await File.ReadAllBytesAsync(path);
            var before = LiveFiles(app.DatabasePath);
            var files = ManagedFiles(app.DatabasePath);
            var blocked = RecoveryFolder(app.DatabasePath);
            var survivor = ExtraFile(app.DatabasePath);
            void BlockPreservation()
            {
                if (failure == "linked survivor")
                    blocked = AddLink(app.DataDirectory, survivor);
                else
                    File.WriteAllText(blocked, "Keep");
            }

            var repair = await app.RecoverReviewedAsync(path, review, afterReview: BlockPreservation);

            Assert.Null(repair);
            app.AssertRecoveryRetry();
            Assert.Equal(!damaged, app.IsAddEnabled);
            Assert.Equal(before, LiveFiles(app.DatabasePath));
            Assert.Equal(source, await File.ReadAllBytesAsync(path));
            Assert.Equal("Keep", await File.ReadAllTextAsync(blocked));
            File.Delete(blocked);
            var preserved = await app.RecoverReviewedAsync(path, review);
            Assert.NotNull(preserved);
            Assert.Equal(files, ManagedFiles(preserved));
            expected.AssertRecovered(app.DatabasePath);
        });

    [Theory]
    [InlineData("-wal")]
    [InlineData("-shm")]
    [InlineData("-journal")]
    [InlineData("healthy database")]
    [InlineData("linked database")]
    public Task DamageMustStillBePresentAndTheDatabaseIndependentAndJournalFreeAfterConfirmation(string change) =>
        CollectionAppDriver.RunWithSetupAsync(SeedDamaged, async app =>
        {
            var (path, expected) = Incoming(app.DatabasePath);
            var database = app.DatabasePath;
            var damaged = await File.ReadAllBytesAsync(database);
            var files = ManagedFiles(database);
            var healthy = Path.Combine(app.DataDirectory, "Healthy.db");
            new OrchidStore(healthy).Add("Repaired elsewhere");
            var extra = database + change;
            void ChangeAfterOpening()
            {
                if (change == "healthy database")
                    File.Copy(healthy, database, overwrite: true);
                else if (change == "linked database")
                    extra = AddLink(app.DataDirectory, database);
                else
                    File.WriteAllText(extra, "Keep");
            }

            var repair = await app.RecoverReviewedAsync(path, RecoveryReview.Damaged, afterReview: ChangeAfterOpening);

            Assert.Null(repair);
            app.AssertRecoveryRetry();
            Assert.Equal(files, ManagedFiles(database));
            if (change == "healthy database")
                Assert.Equal(await File.ReadAllBytesAsync(healthy), await File.ReadAllBytesAsync(database));
            else
            {
                Assert.Equal(damaged, await File.ReadAllBytesAsync(database));
                if (change == "linked database")
                    Assert.Equal(damaged, await File.ReadAllBytesAsync(extra));
                else
                    Assert.Equal("Keep", await File.ReadAllTextAsync(extra));
                File.Delete(extra);
            }
            await File.WriteAllBytesAsync(database, damaged);
            Assert.NotNull(await app.RecoverReviewedAsync(path, RecoveryReview.Damaged));
            expected.AssertRecovered(database);
        });

    private static async Task RejectIncompletePackageAsync(CollectionAppDriver app, string path)
    {
        var broken = Path.Combine(app.DataDirectory, "Incomplete.zip");
        File.Copy(path, broken);
        RemoveOriginal(broken);
        var source = await File.ReadAllBytesAsync(broken);

        await app.RejectRecoveryAsync(broken);

        Assert.Equal(source, await File.ReadAllBytesAsync(broken));
        Assert.Empty(Files(RecoveryFolder(app.DatabasePath)));
    }

    private static string ExtraFile(string database) => Path.Combine(database + ".files", "Staging", "unknown.part");

    private static void SeedForRepair(string database)
    {
        SeedWindow(database);
        var extra = ExtraFile(database);
        Directory.CreateDirectory(Path.GetDirectoryName(extra)!);
        File.WriteAllText(extra, "Keep");
    }

    private static void SeedDamaged(string database)
    {
        SeedForRepair(database);
        File.WriteAllText(database, "Unreadable collection header");
    }
}
