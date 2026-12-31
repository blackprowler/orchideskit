using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableBackupData;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class ProfileViewerOriginalSpecs
{
    private static void SeedDetails(string database)
    {
        SeedAlbum(database);
        var roots = Download(database, "roots.png", Picture(width: 3072, height: 1536));
        var spike = Download(database, "spike.jpg", Camera(6));
        new OrchidStore(database).Import(5, null, [(roots, "2020", "Roots"), (spike, "2019", "Spike")]);
        File.Delete(roots);
        File.Delete(spike);
    }

    [Fact]
    public Task StoredOriginalsShowAllPixelsWithCameraOrientationOnlyAndReturnToTheEditedPreview() =>
        MainPhotoSkia.RunAsync(InspectStoredPicturesAsync);

    private static Task InspectStoredPicturesAsync() =>
        CollectionAppDriver.RunWithSetupAsync(SeedDetails, async app =>
        {
            await app.OpenPhotoProfileByKeyboardAsync(5);
            await app.WaitForMainPreviewAsync();
            await app.EnterProfileAlbumAsync(keyboard: true);
            await app.AssertAlbumPixelsAsync(2, 96, 64, "RGBY");
            var before = LiveFiles(app.DatabasePath);
            app.StepInViewer(next: true, keyboard: true);
            await app.AssertAlbumPixelsAsync(1, 32, 48, "BRYG");
            var offset = app.DiaryListOffset();
            app.MagnifyPicture(keyboard: true);
            await app.InspectOriginalAsync(keyboard: true);
            await app.AssertAlbumPixelsAsync(1, 96, 64, "RGBY");
            app.MagnifyPicture(keyboard: true);
            await app.BackToPreviewAsync(keyboard: true);
            await app.AssertAlbumPixelsAsync(1, 32, 48, "BRYG");
            Assert.Equal(offset, app.DiaryListOffset());
            app.StepInViewer(next: true, keyboard: true);
            await app.AssertAlbumPixelsAsync(5, 2048, 1024, "RGBY");
            await app.InspectOriginalAsync(keyboard: true);
            await app.AssertAlbumPixelsAsync(5, 3072, 1536, "RGBY");
            app.MagnifyPicture(keyboard: true);
            app.StepInViewer(next: true, keyboard: true);
            await app.AssertDiaryPhotoAsync(6, 4, 4, "2019", "Spike", main: false);
            app.AssertFittedPicture();
            await app.InspectOriginalAsync(keyboard: true);
            await app.AssertAlbumPixelsAsync(6, 64, 96, "BRYG");
            await app.BackToPreviewAsync(keyboard: true);
            await app.ReturnToProfileAsync(keyboard: true);
            await app.AssertMainPixelsAsync(32, 48, "BRYG");
            Assert.Equal(before, LiveFiles(app.DatabasePath));
        }, new(720, 600), typeof(SkiaPhotoReview));

    [Theory]
    [InlineData("missing")]
    [InlineData("changed")]
    [InlineData("linked")]
    public Task AFaultInTheOriginalKeepsThePreviewAndOffersRetryWithoutChangingTheAlbum(string problem) =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            await app.SelectOrchidAsync(5);
            await app.WaitForMainPreviewAsync();
            await app.EnterProfileAlbumAsync(keyboard: true);
            await app.AssertDiaryPhotoAsync(2, 1, 2, "April 2023", "", main: false);
            app.StepInViewer(next: true, keyboard: true);
            await app.AssertDiaryPhotoAsync(1, 2, 2, "2021", "Blue pot", main: true);
            var database = app.DatabasePath;
            var path = Path.Combine(OriginalsFor(database), Rows(database)[0].Key);
            var bytes = File.ReadAllBytes(path);
            var intact = LiveFiles(database);
            string? link = null;
            if (problem == "missing")
                File.Delete(path);
            else if (problem == "changed")
                File.WriteAllBytes(path, Camera(6));
            else
                link = AddLink(app.DataDirectory, path);

            var interrupted = LiveFiles(database);
            await app.RejectOriginalAsync();
            await app.AssertDiaryPhotoAsync(1, 2, 2, "2021", "Blue pot", main: true);
            Assert.Equal(interrupted, LiveFiles(database));
            if (link is not null)
                File.Delete(link);
            else
                File.WriteAllBytes(path, bytes);
            await app.InspectOriginalAsync(keyboard: true);
            await app.BackToPreviewAsync(keyboard: true);
            Assert.Equal(intact, LiveFiles(database));
        });

    [Theory]
    [InlineData("orchid")]
    [InlineData("album")]
    [InlineData("file")]
    public Task AnOpenDiaryCannotReadAnOriginalReassignedSinceSelection(string changed) =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            await app.SelectOrchidAsync(5);
            await app.WaitForMainPreviewAsync();
            await app.EnterProfileAlbumAsync(keyboard: true);
            await app.AssertDiaryPhotoAsync(2, 1, 2, "April 2023", "", main: false);
            var db = app.DatabasePath;
            var previous = Rows(db)[1];
            // Each new target is a real, readable original with a matching digest.
            if (changed == "orchid")
                Sql(db, "UPDATE photos SET orchid_id = 17 WHERE id = 2;");
            else if (changed == "album")
                Sql(db, "UPDATE photos SET profile_date = NULL, event_id = 40 WHERE id = 2;");
            else
            {
                Sql(db, "UPDATE photos SET file_key = randomblob(16) WHERE id = 2;");
                var folder = OriginalsFor(db);
                File.Copy(Path.Combine(folder, previous.Key), Path.Combine(folder, Rows(db)[1].Key));
            }
            var before = LiveFiles(db);
            await app.RejectOriginalAsync();
            Assert.Equal(before, LiveFiles(db));
        });

    [Fact]
    public Task ADelayedOriginalCannotReplaceTheNextPictureOrReopenOriginalMode() =>
        MainPhotoSkia.RunAsync(LeavePendingOriginalAsync);

    private static Task LeavePendingOriginalAsync() =>
        CollectionAppDriver.RunWithSetupAsync(SeedDetails, async app =>
        {
            await app.OpenPhotoProfileByKeyboardAsync(5);
            await app.WaitForMainPreviewAsync();
            await app.EnterProfileAlbumAsync(keyboard: true);
            await app.AssertAlbumPixelsAsync(2, 96, 64, "RGBY");
            app.StepInViewer(next: true, keyboard: true);
            await app.AssertAlbumPixelsAsync(1, 32, 48, "BRYG");
            await app.PassPendingOriginalAsync();
            await app.AssertAlbumPixelsAsync(5, 2048, 1024, "RGBY");
            app.AssertFittedPicture();
            await app.InspectOriginalAsync(keyboard: true);
            await app.AssertAlbumPixelsAsync(5, 3072, 1536, "RGBY");
        }, entryPoint: typeof(SkiaPhotoReview));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ClosingDuringFullScreenInspectionKeepsTheLeaseUntilReadCompletionAndSavesPriorPlacement(
        bool maximized) =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            await app.SelectOrchidAsync(17);
            await app.WaitForMainPreviewAsync();
            await app.EnterProfileAlbumAsync(keyboard: true);
            await app.AssertDiaryPhotoAsync(4, 1, 1, "2020", "Other plant", main: true);
            await app.CloseDuringOriginalAsync(maximized);
        }, new(975, 665));
}
