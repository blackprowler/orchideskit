using Orchideskit.Tests.Harness;
using Orchideskit.Tests.Specs.Persistence;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PortableBackupData;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;
using static Orchideskit.Tests.Specs.Workflows.EventPhotoCorrectionScenario;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class BackupPickerSpecs
{
    [Theory]
    [InlineData("D-Bus")]
    [InlineData("COM")]
    [InlineData("Win32")]
    [InlineData("cancel")]
    public Task BackUpReturnsToMoreWithTheSameDiaryAndRetriesWithPhotos(string provider) =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            var path = Destination(app.DatabasePath);
            var snapshot = new DiarySnapshot(app.DatabasePath);
            await InterruptAndCheckDiaryAsync(app, recover: false, provider);
            Assert.False(File.Exists(path));
            if (provider == "cancel")
                Assert.Equal("Backup cancelled.", app.StatusMessage);
            else
            {
                Assert.StartsWith("Couldn’t back up", app.StatusMessage);
                Assert.Matches("(?i)(choose another|try again|retry)", CollectionAppDriver.Require(app.StatusMessage));
            }
            app.AssertBackupCanRetry();
            await app.SaveFromMenuAsync(path);
            snapshot.AssertPackage(path);
        });

    [Theory]
    [InlineData("D-Bus")]
    [InlineData("COM")]
    [InlineData("Win32")]
    [InlineData("cancel")]
    public Task RecoverReturnsToMoreAndOnlyReplacesTheDiaryOnConfirmedRetry(string provider) =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var (path, expected) = Incoming(db);
            var snapshot = new DiarySnapshot(db);
            await InterruptAndCheckDiaryAsync(app, recover: true, provider);
            if (provider == "cancel")
            {
                Assert.Equal("Recovery cancelled.", app.StatusMessage);
                app.AssertBackupCanRetry();
            }
            else
                app.AssertRecoveryRetry();

            var safety = await app.RecoverReviewedAsync(path, RecoveryReview.WithPhotos, keyboard: true);
            Assert.NotNull(safety);
            snapshot.AssertPackage(safety);
            expected.AssertRecovered(db);
        });

    private static async Task InterruptAndCheckDiaryAsync(CollectionAppDriver app, bool recover, string provider)
    {
        await app.OpenPhotoProfileByKeyboardAsync(5);
        var plant = CollectionAppDriver.Require(app.SelectedOrchid);
        var bloom = Entry(app);
        await app.WaitForMainPreviewAsync();
        await app.AssertEventPicturesAsync(bloom, 1);
        var before = LiveFiles(app.DatabasePath);

        await app.InterruptNativePickerAsync(recover, provider);

        Assert.Equal(plant, app.SelectedOrchid);
        Assert.Equal(before, LiveFiles(app.DatabasePath));
        Assert.Empty(Files(RecoveryFolder(app.DatabasePath)));
        await app.WaitForMainPreviewAsync();
        await app.AssertEventPicturesAsync(bloom, 1);
    }
}
