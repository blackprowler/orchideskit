using Orchideskit.Tests.Harness;
using Orchideskit.Tests.Specs.Persistence;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableBackupData;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class MainPhotoChangeSpecs
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task ReplacingACroppedPictureKeepsItsPlaceAndMainStatusAndShowsFreshPixelsOnlyAfterSuccess(bool main) =>
        MainPhotoSkia.RunAsync(ReplaceAndReopenAsync, main);

    private static Task ReplaceAndReopenAsync(bool main) =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var old = Path.Combine(app.DataDirectory, "Downloads", "camera.jpg");
            var replacement = Download(db, "replacement.jpg", Camera(3));
            await app.OpenPhotoProfileByKeyboardAsync(5);
            await app.AssertMainPixelsAsync(32, 48, "BRYG");
            await app.OpenProfileAlbumAsync(1, [2, 1], keyboard: true);
            if (!main)
                await app.ChooseMainAsync(2, keyboard: true);
            var choice = main ? 1 : 2;
            var pending = app.OpenStore().PreparePreview(1);
            var saved = Rows(db);
            var files = ManagedFiles(db);
            await app.ReviewReplacementAsync(1, replacement, keyboard: true);
            await app.CancelPictureChangeAsync(1, replace: true, keyboard: true);
            Assert.Equal(saved, Rows(db));
            Assert.Equal(files, ManagedFiles(db));

            await app.ReviewReplacementAsync(1, replacement, keyboard: true);
            Sql(db, """
                CREATE TRIGGER interrupt_replacement AFTER UPDATE OF file_key ON photos
                    BEGIN SELECT RAISE(ABORT, 'Interrupted replacement'); END;
                """);
            await app.RejectPictureChangeAsync(replace: true, keyboard: true);
            Sql(db, "DROP TRIGGER interrupt_replacement;");
            Assert.Equal(saved, Rows(db));
            Assert.Equal(files, ManagedFiles(db));
            AssertPicture(Assert.IsType<string>(pending()), 32, 48, "BRYG");
            await app.SavePictureChangeAsync(replace: true, keyboard: true);
            Assert.Null(pending());
            await app.AssertAlbumPixelsAsync(1, 96, 64, "YBGR");
            await app.AssertProfileAlbumAsync(choice, 2, 1);
            await app.ReturnToProfileAsync(keyboard: true);
            await app.AssertMainPixelsAsync(96, 64, main ? "YBGR" : "RGBY");
            AssertReplacement(db, saved);
            await app.ReopenAsync();
            await app.OpenPhotoProfileByKeyboardAsync(5);
            await app.AssertMainPixelsAsync(96, 64, main ? "YBGR" : "RGBY");
            await app.OpenProfileAlbumAsync(choice, [2, 1], keyboard: true);
            app.SelectDiaryPhoto(1, keyboard: true);
            await app.AssertAlbumPixelsAsync(1, 96, 64, "YBGR");
            AssertReplacement(db, saved);
            Assert.Equal(Camera(), await File.ReadAllBytesAsync(old));
            Assert.Equal(Camera(3), await File.ReadAllBytesAsync(replacement));
        }, entryPoint: typeof(SkiaPhotoReview));

    private static void AssertReplacement(string db, PhotoFileData.Row[] saved)
    {
        var rows = Rows(db);
        Assert.Equal(saved[1..], rows[1..]);
        var updated = rows[0];
        Assert.NotEqual(saved[0].Key, updated.Key);
        Assert.NotEqual(saved[0].Digest, updated.Digest);
        Assert.Equal(saved[0] with { Key = updated.Key, Digest = updated.Digest }, updated);
        Assert.Equal(1L, Sql(db, """
            SELECT count(*) FROM photos WHERE id = 1 AND crop_x IS NULL AND crop_y IS NULL
                AND crop_width IS NULL AND crop_height IS NULL AND quarter_turns = 0;
            """));
        AssertOriginals(db, Camera(3), Picture(), Picture(), Camera());
    }

    [Fact]
    public Task AReplacementThatRepeatsAnotherPhotoWarnsBeforeChangingEitherPicture() =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var copy = Download(db, "renamed.png", Picture());
            await app.SelectOrchidAsync(5);
            await app.OpenProfileAlbumAsync(1, [2, 1]);
            var before = LiveFiles(db);
            await app.ReviewReplacementAsync(1, copy);
            app.AssertDuplicateReplacementWarning();
            await app.CancelPictureChangeAsync(1, replace: true);
            Assert.Equal(before, LiveFiles(db));
        });

    [Fact]
    public Task ChangingTheReviewedReplacementRequiresChoosingItAgainAndLeavesTheEditedPictureIntact() =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var replacement = Download(db, "new.jpg", Camera(6));
            var saved = new RecoveryDiary(db);
            var files = ManagedFiles(db);
            await app.SelectOrchidAsync(5);
            await app.OpenProfileAlbumAsync(1, [2, 1]);
            await app.ReviewReplacementAsync(1, replacement);
            await File.WriteAllBytesAsync(replacement, Camera(3));
            await app.RejectPictureChangeAsync(replace: true, changedSource: true);
            await app.CancelPictureChangeAsync(1, replace: true);
            saved.AssertPreservedForRepair(db);
            Assert.Equal(files, ManagedFiles(db));
            var before = Rows(db);
            await app.ReviewReplacementAsync(1, replacement);
            await app.SavePictureChangeAsync(replace: true);
            await app.AssertProfileAlbumAsync(1, 2, 1);
            AssertReplacement(db, before);
        });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task FailingToMarkTheNextPictureRollsBackTheWholeChoiceOrRemovalAndAllowsOneRetry(bool remove) =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            await app.SelectOrchidAsync(5);
            await app.OpenProfileAlbumAsync(1, [2, 1]);
            var before = Rows(db);
            var files = ManagedFiles(db);
            var pending = app.OpenStore().PreparePreview(1);
            Sql(db, """
                CREATE TRIGGER interrupt_main AFTER UPDATE OF main_for ON photos WHEN NEW.main_for = 5
                    BEGIN SELECT RAISE(ABORT, 'Interrupted main choice'); END;
                """);
            if (remove)
            {
                await app.ReviewPhotoRemovalAsync(1);
                await app.RejectPictureChangeAsync(replace: false);
            }
            else
                await app.RejectMainChoiceAsync(2);
            Sql(db, "DROP TRIGGER interrupt_main;");
            Assert.Equal(before, Rows(db));
            Assert.Equal(files, ManagedFiles(db));
            AssertPicture(Assert.IsType<string>(pending()), 32, 48, "BRYG");
            if (remove)
                await app.SavePictureChangeAsync(replace: false);
            else
                await app.ChooseMainAsync(2);
            await app.ReopenAsync();
            await app.SelectOrchidAsync(5);
            await app.OpenProfileAlbumAsync(2, remove ? [2] : [2, 1]);
            before[0] = before[0] with { Main = null };
            before[1] = before[1] with { Main = 5 };
            Assert.Equal(remove ? before[1..] : before, Rows(db));
            if (remove)
                Assert.Null(pending());
            else
                Assert.Equal(files, ManagedFiles(db));
            AssertNoDebris(db);
        });

    [Theory]
    [InlineData("Set as main photo", "key")]
    [InlineData("Replace photo", "key")]
    [InlineData("Remove photo", "key")]
    [InlineData("Remove photo", "other orchid")]
    [InlineData("Replace photo", "event")]
    public Task AStaleCommandCannotActOnTheSameIdWithADifferentKeyOwnerOrAlbum(string action, string change) =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var replacement = Download(db, "new.jpg", Camera(3));
            await app.SelectOrchidAsync(5);
            await app.OpenProfileAlbumAsync(1, [2, 1]);
            if (action == "Remove photo")
                await app.ReviewPhotoRemovalAsync(2);
            else if (action == "Replace photo")
                await app.ReviewReplacementAsync(2, replacement);

            // Arrange a valid competing change after the app has identified photo #2.
            // Real recovery preserves the ID and even the pixels but gives it a new key.
            var prior = Rows(db)[1];
            if (change == "key")
            {
                var store = app.OpenStore();
                var path = Destination(db);
                store.SavePortable(path);
                store.Recover(path, replace: true);
                var current = Rows(db)[1];
                Assert.NotEqual(prior.Key, current.Key);
                Assert.Equal(prior with { Key = current.Key }, current);
                foreach (var row in Rows(db))
                    store.Preview(row.Id);
            }
            else if (change == "event")
                Sql(db, "UPDATE photos SET profile_date = NULL, event_id = 40 WHERE id = 2;");
            else
                Sql(db, "UPDATE photos SET orchid_id = 17 WHERE id = 2;");
            var expected = new RecoveryDiary(db);
            var files = ManagedFiles(db);
            await app.RejectStalePhotoAsync(2, action);
            await app.ReopenAsync();
            expected.AssertPreservedForRepair(db);
            Assert.Equal(files, ManagedFiles(db));
            Assert.Equal(Camera(3), await File.ReadAllBytesAsync(replacement));
        });
}
