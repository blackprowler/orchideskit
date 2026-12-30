using Avalonia.Controls;
using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Harness.HeadlessCollectionHarness;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class BackupAndRecoveryWorkflowSpecs
{
    [Fact]
    public Task BackupAndRecoverWithRepeatedIdsReplacesWorkspaceAndSupportsUndoViaSafetyCopy() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var backupPath = Path.Combine(app.DataDirectory, "snapshot.zip");
            await app.BackUpToAsync(backupPath);
            Assert.Equal("Backup saved with photos.", app.StatusMessage);

            // Replace the live database content with an unrelated plant sharing ID #1.
            var otherDbPath = Path.Combine(app.DataDirectory, "alternate.db");
            var otherStore = new OrchidStore(otherDbPath);
            var replacement = otherStore.Add("Cattleya Replacement");
            otherStore.SaveNotes(replacement.Id, "Replaced notes");

            app.Search("vanda");
            var safetyPath = await app.RecoverFromAsync(otherDbPath, confirmReplace: true);

            Assert.NotNull(safetyPath);
            Assert.True(File.Exists(safetyPath));
            Assert.Equal("Collection recovered.", app.StatusMessage);
            app.AssertSearchSummary("1 total");
            Assert.Equal(["Cattleya Replacement"], app.VisibleOrchids.Select(p => p.Name));

            // Undo by recovering from the generated safety copy.
            await app.RecoverFromAsync(safetyPath, confirmReplace: true);
            Assert.Equal(["Vanda Original"], app.VisibleOrchids.Select(p => p.Name));
            Assert.Equal(["Vanda Original"], app.OpenStore().List().Select(p => p.Name));
        }, "Vanda Original");

    [Fact]
    public Task CorruptStartupBlocksEditsRejectsBadBackupAndRecoversWithPreservedDamagedFile() =>
        CollectionAppDriver.RunWithSetupAsync(path =>
        {
            var dir = Path.GetDirectoryName(path)!;
            var store = new OrchidStore(path);
            store.Add("Vanda Healthy");
            store.Backup(Path.Combine(dir, "good.db"));
            File.WriteAllText(path, "Corrupted SQLite bytes");
            File.WriteAllText(Path.Combine(dir, "bad.db"), "Not a valid backup");
        }, async app =>
        {
            Assert.False(app.IsAddEnabled);
            Assert.True(app.IsMoreEnabled);
            Assert.Contains("damaged", app.StatusMessage ?? "", StringComparison.OrdinalIgnoreCase);

            var badBackup = Path.Combine(app.DataDirectory, "bad.db");
            var goodBackup = Path.Combine(app.DataDirectory, "good.db");

            var failedCopy = await app.RecoverFromAsync(badBackup, confirmReplace: true);
            Assert.Null(failedCopy);
            Assert.StartsWith("Couldn’t recover", app.StatusMessage ?? "");
            Assert.False(app.IsAddEnabled);

            var preservedDamaged = await app.RecoverFromAsync(goodBackup, confirmReplace: true);
            Assert.NotNull(preservedDamaged);
            Assert.Equal("Corrupted SQLite bytes", File.ReadAllText(preservedDamaged));
            Assert.True(app.IsAddEnabled);
            Assert.Equal(["Vanda Healthy"], app.VisibleOrchids.Select(p => p.Name));
        });

    [Fact]
    public Task SecondWindowRespectsCollectionLockUntilFirstWindowCloses() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var second = new MainWindow();
            try
            {
                await WaitForFeedback(second, second.Show);
                second.UpdateLayout();
                Assert.Contains("already open", CollectionAppDriver.Require(second.FindControl<TextBlock>("Message")).Text);
                Assert.False(CollectionAppDriver.Require(second.FindControl<Border>("Entry")).IsEnabled);
            }
            finally
            {
                await CloseCollection(second);
            }

            await app.ReopenAsync();
            Assert.True(app.IsAddEnabled);
            Assert.Equal(["Vanda Locked"], app.VisibleOrchids.Select(p => p.Name));
        }, "Vanda Locked");
}
