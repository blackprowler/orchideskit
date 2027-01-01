using Orchideskit.Tests.Harness;
using Orchideskit.Tests.Specs.Persistence;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;
using static Orchideskit.Tests.Specs.Workflows.EventPhotoCorrectionScenario;
using static Orchideskit.Tests.Specs.Workflows.PhotoFramingScenario;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class PhotoFramingFailureSpecs
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task AnUnavailableOriginalDoesNotBlockMetadataOrResetExistingFraming(bool profile) =>
        Run(SeedHistory, async app =>
        {
            var db = app.DatabasePath;
            var saved = Rows(db);
            var index = profile ? 0 : 4;
            var photo = saved[index];
            var path = Path.Combine(OriginalsFor(db), photo.Key);
            File.Delete(path);
            var files = ManagedFiles(db);
            if (profile)
            {
                await EditMainAsync(app);
                app.SetPhotoDraft(0, caption: "New caption");
                await app.SavePhotoChangesAsync(keyboard: true);
            }
            else
            {
                await EditBloomAsync(app);
                app.ChangeEventCaption(0, "New caption");
                await app.SaveEventCorrectionAsync("Save changes", keyboard: true);
            }
            await app.ReopenAsync();
            saved[index] = photo with { Caption = "New caption" };
            Assert.Equal(saved, Rows(db));
            Assert.Equal(files, ManagedFiles(db));
            AssertFrame(db, photo.Id, (24, 16, 48, 32), 1);
        });

    [Fact]
    public Task AChangedOriginalCannotBeSubstitutedByTheCachedPreviewWhenOpeningCrop() =>
        Run(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var path = Path.Combine(OriginalsFor(db), Rows(db)[0].Key);
            File.WriteAllBytes(path, Camera(3));
            var before = ManagedFiles(db);
            await EditMainAsync(app);
            app.SetPhotoDraft(0, "2022", "Keep this");
            await app.AssertCropUnavailableAsync();
            app.ShowPhotoDetails();
            app.AssertPhotoDraft(0, "2022", "Keep this");
            await app.CancelProfileEditAsync(1, keyboard: true);
            Assert.Equal(before, ManagedFiles(db));
            AssertFrame(db, 1, (24, 16, 48, 32), 1);
        });

    [Theory]
    [InlineData("missing")]
    [InlineData("changed")]
    [InlineData("linked")]
    public Task RecheckTheOriginalAtSaveAndKeepTheWholeDraftUntilRetry(string fault) =>
        Run(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var saved = Rows(db);
            await EditMainAsync(app);
            app.SetPhotoDraft(0, "2022", "Keep this");
            await app.ShowCropAsync();
            app.TurnPhoto(right: false);
            app.SetTrim("Left", 8);
            var path = Path.Combine(OriginalsFor(db), saved[0].Key);
            string? link = null;
            if (fault == "linked")
                link = AddLink(app.DataDirectory, path);
            else if (fault == "changed")
                File.WriteAllBytes(path, Camera(6));
            else
                File.Delete(path);
            var interrupted = ManagedFiles(db);
            await app.RejectPhotoSaveAsync(fault == "linked" ? "link" : "try again");
            Assert.Equal(saved, Rows(db));
            AssertFrame(db, 1, (24, 16, 48, 32), 1);
            Assert.Equal(interrupted, ManagedFiles(db));
            app.AssertTrim(8, 16, 24, 16);
            app.ShowPhotoDetails();
            app.AssertPhotoDraft(0, "2022", "Keep this");
            if (link is not null)
                File.Delete(link);
            else
                File.WriteAllBytes(path, Camera());
            await app.SavePhotoChangesAsync(keyboard: true);
            await app.ReopenAsync();
            saved[0] = saved[0] with { Date = "2022", Caption = "Keep this" };
            Assert.Equal(saved, Rows(db));
            AssertFrame(db, 1, (8, 16, 64, 32), 0);
            AssertOriginals(db, Camera(), Picture(), Picture(), Camera());
        });

    [Theory]
    [InlineData("crop")]
    [InlineData("rotation")]
    [InlineData("move")]
    [InlineData("removed event")]
    [InlineData("replacement")]
    [InlineData("other orchid")]
    [InlineData("profile album")]
    public Task AStaleBloomDraftCannotOverwriteANewerFrameOrFollowThePictureElsewhere(string change) =>
        Run(SeedHistory, async app =>
        {
            var db = app.DatabasePath;
            await EditBloomAsync(app);
            app.ChangeEventCaption(0, "Unsaved caption");
            await app.ShowCropAsync();
            app.SetTrim("Bottom", 0);
            ChangeTarget(app, change);
            var current = new RecoveryDiary(db);
            var files = ManagedFiles(db);
            await app.RejectStaleFramingAsync();
            await app.CancelEventViewerDialogAsync("Edit photo", keyboard: true);
            current.AssertPreservedForRepair(db);
            Assert.Equal(files, ManagedFiles(db));
        });

    private static void ChangeTarget(CollectionAppDriver app, string change)
    {
        var db = app.DatabasePath;
        var store = app.OpenStore();
        var target = Assert.Single(store.EventPictures(5), picture => picture.Id == 5);
        switch (change)
        {
            case "crop":
                Sql(db, "UPDATE photos SET crop_x = 0 WHERE id = 5;");
                break;
            case "rotation":
                Sql(db, "UPDATE photos SET quarter_turns = 2 WHERE id = 5;");
                break;
            case "move":
                Assert.True(store.MovePicture(5, target, 401));
                break;
            case "removed event":
                store.ChangeActivityRemoval(40, restore: false);
                break;
            case "replacement":
                var file = Download(db, "new.jpg", Camera(6));
                Assert.Equal((true, false), store.ChangePicture(5, target, store.ReviewReplacement(5, 40, file)));
                break;
            case "other orchid":
                Sql(db, """
                    BEGIN;
                    PRAGMA defer_foreign_keys = ON;
                    UPDATE events SET orchid_id = 17 WHERE id = 40;
                    UPDATE photos SET orchid_id = 17 WHERE event_id = 40;
                    COMMIT;
                    """);
                break;
            case "profile album":
                Sql(db, "UPDATE photos SET event_id = NULL WHERE id = 5;");
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(change));
        }
    }

    [Fact]
    public Task InvalidDateOnTheOtherTabRejectsTheCropAndReturnsToTheDraftForCorrection() =>
        Run(SeedPhone, async app =>
        {
            var db = app.DatabasePath;
            var saved = Rows(db);
            await EditMainAsync(app);
            app.SetPhotoDraft(0, "2023-02-29", "Petal");
            await app.ShowCropAsync();
            app.SetTrim("Bottom", 48);
            // Returning to Details also reveals the Date label and its format hint.
            await app.RejectPhotoSaveAsync("valid date");
            app.AssertPhotoDraft(0, "2023-02-29", "Petal");
            Assert.Equal(saved, Rows(db));
            AssertFrame(db, 1, null, 0);
            app.SetPhotoDraft(0, "2024-02-29");
            await app.ShowCropAsync();
            app.AssertTrim(0, 0, 0, 48);
            await app.SavePhotoChangesAsync(keyboard: true);
            saved[0] = saved[0] with { Date = "2024-02-29", Caption = "Petal" };
            Assert.Equal(saved, Rows(db));
            AssertFrame(db, 1, (0, 0, 64, 48), 0);
        });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task InterruptingEitherHalfRollsBackBothTabsAndOneRetrySurvivesRestart(bool interruptCaption) =>
        Run(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var saved = Rows(db);
            var files = ManagedFiles(db);
            await EditMainAsync(app);
            app.SetPhotoDraft(0, "2022-01", "Unopened bud");
            await app.ShowCropAsync();
            app.TurnPhoto(right: true);
            app.SetTrim("Top", 8);
            Sql(db, interruptCaption
                ? "CREATE TRIGGER stop_edit AFTER UPDATE OF caption ON photos BEGIN SELECT RAISE(ABORT, 'Stopped'); END;"
                : "CREATE TRIGGER stop_edit AFTER UPDATE OF crop_height ON photos BEGIN SELECT RAISE(ABORT, 'Stopped'); END;");
            await app.RejectPhotoSaveAsync("try again");
            Assert.Equal(saved, Rows(db));
            Assert.Equal(files, ManagedFiles(db));
            AssertFrame(db, 1, (24, 16, 48, 32), 1);
            app.AssertTrim(24, 8, 24, 16);
            app.ShowPhotoDetails();
            app.AssertPhotoDraft(0, "2022-01", "Unopened bud");
            Sql(db, "DROP TRIGGER stop_edit;");
            await app.RepeatWhileSavingPhotosAsync(count: null);
            await app.ReopenAsync();
            saved[0] = saved[0] with { Date = "2022-01", Caption = "Unopened bud" };
            Assert.Equal(saved, Rows(db));
            AssertFrame(db, 1, (24, 16, 48, 40), 2);
            AssertPicture(app.OpenStore().Preview(1), 48, 40, "YBGR");
            AssertOriginals(db, Camera(), Picture(), Picture(), Camera());
        });

    [Fact]
    public Task FailedDisplayAfterCommitOffersReloadWithoutASecondSave() =>
        Run(SeedPhone, async app =>
        {
            var db = app.DatabasePath;
            var saved = Rows(db);
            await EditMainAsync(app);
            app.SetPhotoDraft(0, caption: "Profile close-up");
            await app.ShowCropAsync();
            app.SetTrim("Bottom", 48);
            app.TurnPhoto(right: true);
            var cache = Path.Combine(PreviewsFor(db), saved[0].Key + ".jpg");
            await app.SaveBeforePreviewRefreshAsync(() =>
            {
                File.Delete(cache);
                Directory.CreateDirectory(cache);
            });
            await app.WaitForAlbumReloadAsync();
            saved[0] = saved[0] with { Caption = "Profile close-up" };
            Assert.Equal(saved, Rows(db));
            AssertFrame(db, 1, (0, 0, 64, 48), 1);
            Sql(db, "CREATE TRIGGER no_replay BEFORE UPDATE ON photos BEGIN SELECT RAISE(ABORT, 'Unexpected write'); END;");
            await app.ReloadAfterPictureChangeAsync(() => Directory.Delete(cache));
            await app.AssertDiaryPhotoAsync(1, 2, 2, "2021", "Profile close-up", main: true);
            AssertPicture(cache, 48, 64, "BBRR");
            Sql(db, "DROP TRIGGER no_replay;");
            await app.ReopenAsync();
            Assert.Equal(saved, Rows(db));
            AssertFrame(db, 1, (0, 0, 64, 48), 1);
            AssertNoDebris(db);
        });

    [Fact]
    public Task RemovingAnEditedPhotoBeforeTheViewerRefreshLeavesNoOldPreviewOrLatePublication() =>
        Run(SeedHistory, async app =>
        {
            var db = app.DatabasePath;
            var saved = Rows(db);
            await EditBloomAsync(app);
            var store = app.OpenStore();
            var target = Assert.Single(store.EventPictures(5), picture => picture.Id == 5);
            var pending = store.PreparePreview(5);
            await app.ShowCropAsync();
            app.ResetPhotoEdits();
            object? committed = null;
            (bool Saved, bool CleanupPending) removed = default;
            await app.SaveBeforePreviewRefreshAsync(() =>
            {
                committed = Sql(db, "SELECT count(*) FROM photos WHERE id = 5 AND crop_x IS NULL AND quarter_turns = 0;");
                removed = store.ChangePicture(5, target, null);
            });
            Assert.Equal(1L, committed);
            Assert.Equal((true, false), removed);
            Assert.Null(pending());
            await app.ReopenAsync();
            Assert.Equal(saved.Where(row => row.Id != 5), Rows(db));
            Assert.False(File.Exists(Path.Combine(OriginalsFor(db), target.Key)));
            Assert.False(File.Exists(Path.Combine(PreviewsFor(db), target.Key + ".jpg")));
            AssertPicture(store.Preview(6));
            AssertNoDebris(db);
        });
}
