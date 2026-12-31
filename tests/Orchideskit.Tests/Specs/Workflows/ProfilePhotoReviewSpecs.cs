using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableBackupData;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class ProfilePhotoReviewSpecs
{
    [Fact]
    public Task NativePickerCancellationIsQuietAndAProviderFailureAllowsOneRetryOnTheSameProfile() =>
        CollectionAppDriver.RunWithSetupAsync(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            var source = Download(db, "bloom.jpg", Camera());
            await app.SelectOrchidAsync(5);
            var before = LiveFiles(db);
            await app.CancelNativePhotoPickerAsync();
            Assert.Equal(5L, app.SelectedOrchid?.Id);
            Assert.Equal(before, LiveFiles(db));
            await app.FailNativePhotoPickerAsync();
            Assert.Equal(5L, app.SelectedOrchid?.Id);
            Assert.Equal(before, LiveFiles(db));
            await app.ReviewPhotosAsync(source);
            await app.AddReviewedPhotosAsync(1);
            Assert.Equal(5L, Assert.Single(Rows(db)).Orchid);
            AssertOriginals(db, Camera());
        });

    [Fact]
    public Task LinuxPortalErrorReturnsToTheSameProfileAndAllowsOneRetry() =>
        CollectionAppDriver.RunWithSetupAsync(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            var source = Download(db, "pot.png", Picture());
            await app.SelectOrchidAsync(17);
            var before = LiveFiles(db);
            await app.FailLinuxPortalPhotoPickerAsync();
            Assert.Equal(17L, app.SelectedOrchid?.Id);
            Assert.Equal(before, LiveFiles(db));
            await app.ReviewPhotosAsync(source);
            await app.AddReviewedPhotosAsync(1);
            Assert.Equal(17L, Assert.Single(Rows(db)).Orchid);
            AssertOriginals(db, Picture());
        });

    [Fact]
    public Task SwitchingAwayAndBackWhileAThumbnailIsBusySkipsTheSupersededAlbum() =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var saved = Rows(db);
            var first = Assert.Single(saved, row => row.Orchid == 5 && row.Date == "2023-04");
            var other = Assert.Single(saved, row => row.Orchid == 17);
            var currentPreview = Path.Combine(PreviewsFor(db), first.Key + ".jpg");
            var skippedPreview = Path.Combine(PreviewsFor(db), other.Key + ".jpg");
            File.Delete(currentPreview);
            File.Delete(skippedPreview);

            await app.HoldPreviewPublicationAsync(async () =>
            {
                await app.SelectBeforeThumbnailAsync(5, first.Id);
                await app.ReturnToProfileAsync();
                await app.SelectBeforeThumbnailAsync(17, other.Id);
                await app.ReturnToProfileAsync();
                await app.SelectBeforeThumbnailAsync(5, first.Id);
            });
            await app.AssertOpenAlbumAsync(("April 2023", ""), ("2021", "Blue pot"));
            Assert.DoesNotContain("Other plant", app.VisibleAlbumText);
            Assert.DoesNotContain("Reload photos", app.VisibleAlbumText);
            await app.ReturnToProfileAsync();
            Assert.DoesNotContain("Other plant", app.VisibleProfileText);
            Assert.DoesNotContain("Reload photos", app.VisibleProfileText);
            // Close drains even superseded reads. A discarded result would still leave its
            // optimized copy on disk if the other album had started a second load.
            await app.ReopenAsync();
            Assert.True(File.Exists(currentPreview));
            Assert.False(File.Exists(skippedPreview), "A thumbnail ran for the superseded profile.");
            Assert.Equal(saved, Rows(db));
            await app.SelectOrchidAsync(17);
            await app.AssertAlbumAsync(("2020", "Other plant"));
            AssertNoDebris(db);
        });

    [Fact]
    public Task RepeatedCloseHoldsTheLeaseUntilTheActivePreviewFinishesAndSkipsTheQueuedProfile() =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var saved = Rows(db);
            var active = Assert.Single(saved, row => row.Orchid == 5 && row.Date == "2023-04");
            var queued = Assert.Single(saved, row => row.Orchid == 17);
            var activePreview = Path.Combine(PreviewsFor(db), active.Key + ".jpg");
            var queuedPreview = Path.Combine(PreviewsFor(db), queued.Key + ".jpg");
            File.Delete(activePreview);
            File.Delete(queuedPreview);

            await app.CloseDuringPreviewPublicationAsync(async () =>
            {
                await app.SelectBeforeThumbnailAsync(5, active.Id);
                await app.ReturnToProfileAsync();
                await app.SelectBeforeThumbnailAsync(17, queued.Id);
            });
            Assert.True(File.Exists(activePreview), "Close did not wait for the active preview to finish.");
            Assert.False(File.Exists(queuedPreview), "A queued preview ran after Close was requested.");
            Assert.Equal(saved, Rows(db));
        });

    [Fact]
    public Task EditingBeforeThePictureArrivesShowsTheMatchingPreviewAndKeepsTheDraftAndFocus() =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var saved = Rows(db);
            var main = Assert.Single(saved, row => row.Main == 5);
            File.Delete(Path.Combine(PreviewsFor(db), main.Key + ".jpg"));
            try
            {
                await app.HoldPreviewPublicationAsync(async () =>
                {
                    await app.SelectBeforeThumbnailAsync(5, main.Id, index: 1);
                    await app.EditBeforeThumbnailAsync(1, "2022", "Blue pot in shade");
                });
                await app.AssertLateEditPreviewAsync(1);
                app.AssertPhotoDraft(0, "2022", "Blue pot in shade");
                await app.SavePhotoChangesAsync();
            }
            finally
            {
                await app.DismissOpenPhotoDialogAsync(editing: true);
            }
            app.AssertPhotoEditFocused(1);
            await app.ReturnToProfileAsync();
            await app.ReopenAsync();
            await app.SelectOrchidAsync(5);
            await app.AssertAlbumAsync(("April 2023", ""), ("2022", "Blue pot in shade"));
            var updated = main with { Date = "2022", Caption = "Blue pot in shade" };
            Assert.Equal(saved.Select(row => row.Id == main.Id ? updated : row), Rows(db));
        });

    [Theory]
    [InlineData(0L)]
    [InlineData(128L * 1024 * 1024 + 1)]
    public Task AReviewedFileBecomingEmptyOrTooLargeRequiresFreshSelectionAndRollsBackBothFiles(long length) =>
        CollectionAppDriver.RunWithSetupAsync(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            var first = Download(db, "pot.png", Picture());
            var second = Download(db, "bloom.jpg", Camera());
            await app.SelectOrchidAsync(5);
            await app.ReviewPhotosAsync(first, second);
            try
            {
                app.SetPhotoDraft(0, "2020", "Chipped pot");
                app.SetPhotoDraft(1, caption: "New flower");
                using (var file = File.OpenWrite(second))
                    file.SetLength(length);
                await app.RejectChangedSourceAsync("bloom.jpg");
                app.AssertNoPhotoToSave();
                app.AssertPhotoDraft(0, "2020", "Chipped pot");
                app.AssertPhotoDraft(1, "2024-02-29", "New flower");
                Assert.Empty(Rows(db));
                Assert.Empty(ManagedFiles(db));
                Assert.Equal(Picture(), await File.ReadAllBytesAsync(first));
                Assert.Equal(length, new FileInfo(second).Length);
            }
            finally
            {
                await app.CancelPhotosAsync();
            }

            var replacement = Camera(capture: "2021:06:13 14:59:58");
            await File.WriteAllBytesAsync(second, replacement);
            await app.ReviewPhotosAsync(first, second);
            app.AssertDuplicateChoices();
            app.AssertPhotoDraft(1, "2021-06-13", "");
            await app.AddReviewedPhotosAsync(2);
            await app.ReopenAsync();
            AssertOriginals(db, Picture(), replacement);
        });

    [Fact]
    public Task RestoringAnInaccessibleSourceAllowsRetryOfTheSameDraftWithoutReselection() =>
        CollectionAppDriver.RunWithSetupAsync(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            var first = Download(db, "pot.png", Picture());
            var second = Download(db, "bloom.jpg", Camera());
            var moved = second + ".away";
            await app.SelectOrchidAsync(5);
            await app.ReviewPhotosAsync(first, second);
            try
            {
                app.SetPhotoDraft(0, "2020", "Chipped pot");
                app.SetPhotoDraft(1, caption: "New flower");
                File.Move(second, moved);
                await app.RejectPhotoSaveAsync("try again", count: 2);
                app.AssertPhotoDraft(0, "2020", "Chipped pot");
                app.AssertPhotoDraft(1, "2024-02-29", "New flower");
                Assert.Empty(Rows(db));
                Assert.Empty(ManagedFiles(db));
                File.Move(moved, second);
                await app.AddReviewedPhotosAsync(2);
            }
            finally
            {
                await app.DismissOpenPhotoDialogAsync();
            }
            await app.ReopenAsync();
            await app.SelectOrchidAsync(5);
            await app.AssertAlbumAsync(("29 February 2024", "New flower"), ("2020", "Chipped pot"));
            AssertOriginals(db, Picture(), Camera());
        });
}
