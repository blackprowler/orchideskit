using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class MainPhotoRemovalPreviewSpecs
{
    [Theory]
    [InlineData(1L, 1)]
    [InlineData(2L, 0)]
    public Task RemoveWaitsForTheChosenPictureAndLeavesCancelFocusedWhenItArrives(long id, int index) =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var before = Rows(db);
            var target = Assert.Single(before, row => row.Id == id);
            File.Delete(Path.Combine(PreviewsFor(db), target.Key + ".jpg"));
            var waiting = ManagedFiles(db);
            try
            {
                await app.HoldPreviewPublicationAsync(async () =>
                {
                    await app.SelectBeforeThumbnailAsync(5, id, index);
                    await app.OpenRemovalBeforePreviewAsync(id);
                    await app.AssertRemovalBlockedAsync();
                    Assert.Equal(before, Rows(db));
                    Assert.Equal(waiting, ManagedFiles(db));
                });
                await app.AssertRemovalReadyAsync(id);
                Assert.Equal(before, Rows(db));
                await app.SavePictureChangeAsync(replace: false, keyboard: true);
            }
            finally
            {
                await app.DismissOpenPhotoDialogAsync(editing: true);
            }

            var survivor = id == 1 ? 2L : 1L;
            await app.AssertProfileAlbumAsync(survivor, survivor);
            await app.ReopenAsync();
            var expected = before.Where(row => row.Id != id)
                .Select(row => row.Id == survivor ? row with { Main = 5 } : row);
            Assert.Equal(expected, Rows(db));
            AssertNoDebris(db);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task FailedPreviewRequiresCancelAndReloadBeforeAnotherRemovalReview(bool failedBeforeOpening) =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var before = Rows(db);
            var target = Assert.Single(before, row => row.Id == 2);
            var path = Path.Combine(PreviewsFor(db), target.Key + ".jpg");
            File.Delete(path);
            var waiting = ManagedFiles(db);
            await app.SelectOrchidAsync(5);
            // The main picture is available. It cannot identify the other picture being removed.
            await app.WaitForMainPreviewAsync();
            try
            {
                if (failedBeforeOpening)
                {
                    Directory.CreateDirectory(path);
                    await app.EnterProfileAlbumAsync(keyboard: false);
                    await app.WaitForAlbumReloadAsync();
                    await app.OpenRemovalBeforePreviewAsync(target.Id);
                }
                else
                {
                    await app.HoldPreviewPublicationAsync(async () =>
                    {
                        await app.EnterProfileAlbumAsync(keyboard: false);
                        await app.OpenRemovalBeforePreviewAsync(target.Id);
                        Directory.CreateDirectory(path);
                    });
                    await app.WaitForAlbumReloadAsync();
                }

                // Restore access before trying Remove. The store could now delete the original.
                Directory.Delete(path);
                app.AssertRemovalReloadGuidance();
                await app.AssertRemovalBlockedAsync();
                await app.CancelPictureChangeAsync(target.Id, replace: false, keyboard: true);
                Assert.Equal(before, Rows(db));
                Assert.Equal(waiting, ManagedFiles(db));
                await app.ReloadAlbumPreviewsAsync();
                await app.AssertProfileAlbumAsync(1, 2, 1);
                await app.ReviewPhotoRemovalAsync(target.Id);
                await app.AssertRemovalReadyAsync(target.Id);
                await app.CancelPictureChangeAsync(target.Id, replace: false);
            }
            finally
            {
                await app.DismissOpenPhotoDialogAsync(editing: true);
            }
            await app.ReopenAsync();
            Assert.Equal(before, Rows(db));
            AssertOriginals(db, Camera(), Picture(), Picture(), Camera());
        });
}
