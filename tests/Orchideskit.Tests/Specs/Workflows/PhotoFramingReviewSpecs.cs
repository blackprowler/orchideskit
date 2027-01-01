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
public sealed class PhotoFramingReviewSpecs
{
    [Fact]
    public Task GrowingTheOriginalPastTheLimitAfterOpeningNamesTheLimitAndKeepsBothTabsForRetry() =>
        Run(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var saved = Rows(db);
            var before = ManagedFiles(db);
            await DraftChangesAsync(app);
            var path = Path.Combine(OriginalsFor(db), saved[0].Key);
            var length = new FileInfo(path).Length;
            const long oversized = 128L * 1024 * 1024 + 1;
            using (var file = File.OpenWrite(path))
                file.SetLength(oversized);

            await app.RejectOversizedEditAsync();
            AssertUnchanged(db, saved);
            Assert.Equal(oversized, new FileInfo(path).Length);
            // Remove just the sparse extension. Compare every original and cache
            // against its opening digest without reading the oversized payload.
            using (var file = File.OpenWrite(path))
                file.SetLength(length);
            Assert.Equal(before, ManagedFiles(db));
            await RetryAndReopenAsync(app, saved);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task AnUnrelatedOrHardLinkedPreviewCannotBeRetiredByAnEdit(bool linked) =>
        Run(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var saved = Rows(db);
            await DraftChangesAsync(app);
            var path = Path.Combine(PreviewsFor(db), saved[0].Key + ".jpg");
            var verified = File.ReadAllBytes(path);
            string? otherName = null;
            if (linked)
                otherName = AddLink(app.DataDirectory, path);
            else
                File.WriteAllBytes(path, Camera(6));
            var interrupted = ManagedFiles(db);

            await app.RejectPhotoSaveAsync("try again");
            AssertUnchanged(db, saved);
            Assert.Equal(interrupted, ManagedFiles(db));
            if (otherName is not null)
            {
                Assert.Equal(verified, File.ReadAllBytes(otherName));
                File.Delete(otherName);
            }
            else
                File.WriteAllBytes(path, verified);
            await RetryAndReopenAsync(app, saved);
        });

    [Fact]
    public Task FailedCommitAfterRetiringThePreviewRebuildsTheSavedCropBeforeRetry() =>
        Run(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var saved = Rows(db);
            await DraftChangesAsync(app);
            var cache = Path.Combine(PreviewsFor(db), saved[0].Key + ".jpg");
            AssertPicture(cache, 32, 48, "BRYG");
            // The UPDATE succeeds. Only COMMIT checks the missing parent, so
            // the writer has already retired the verified display copy.
            Assert.Equal(1L, Sql(db, "PRAGMA foreign_keys;"));
            Sql(db, """
                CREATE TABLE pending_edit (
                    photo_id INTEGER REFERENCES photos(id) DEFERRABLE INITIALLY DEFERRED
                );
                CREATE TRIGGER interrupt_edit AFTER UPDATE OF crop_x ON photos WHEN NEW.id = 1
                    BEGIN INSERT INTO pending_edit VALUES (-1); END;
                """);
            await app.RejectPhotoSaveAsync("try again");
            Assert.False(File.Exists(cache));
            AssertUnchanged(db, saved);
            Assert.Equal(0L, Sql(db, "SELECT count(*) FROM pending_edit;"));
            Sql(db, "DROP TRIGGER interrupt_edit; DROP TABLE pending_edit;");

            AssertPicture(app.OpenStore().Preview(1), 32, 48, "BRYG");
            AssertOriginals(db, Camera(), Picture(), Picture(), Camera());
            await RetryAndReopenAsync(app, saved);
        });

    [Fact]
    public Task CancellingAPendingCropKeepsTheLeaseUntilTheReadDrainsAndNeverPublishesIt() =>
        Run(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var saved = Rows(db);
            var before = ManagedFiles(db);
            await EditMainAsync(app);
            app.SetPhotoDraft(0, "2022", "Discard this");
            await app.CancelDuringCropReadAsync();
            await app.AssertDiaryPhotoAsync(1, 2, 2, "2021", "Blue pot", main: true);
            await app.EditPhotoAsync(1, keyboard: true);
            app.AssertPhotoDraft(0, "2021", "Blue pot");
            await app.ShowCropAsync();
            app.AssertTrim(16, 24, 16, 24);
            await app.CancelProfileEditAsync(1, keyboard: true);
            AssertUnchanged(db, saved);
            Assert.Equal(before, ManagedFiles(db));
        });

    private static async Task DraftChangesAsync(CollectionAppDriver app)
    {
        await EditMainAsync(app);
        app.SetPhotoDraft(0, "2022-03", "New growth");
        await app.ShowCropAsync();
        app.AssertTrim(16, 24, 16, 24);
        app.TurnPhoto(right: false);
        app.SetTrim("Left", 12);
        app.SetTrim("Right", 12);
    }

    private static void AssertUnchanged(string db, PhotoFileData.Row[] saved)
    {
        Assert.Equal(saved, Rows(db));
        AssertFrame(db, 1, (24, 16, 48, 32), 1);
    }

    private static async Task RetryAndReopenAsync(CollectionAppDriver app, PhotoFileData.Row[] saved)
    {
        app.AssertTrim(12, 16, 12, 16);
        app.ShowPhotoDetails();
        app.AssertPhotoDraft(0, "2022-03", "New growth");
        await app.SavePhotoChangesAsync(keyboard: true);
        await app.AssertDiaryPhotoAsync(1, 2, 2, "March 2022", "New growth", main: true);
        await app.ReopenAsync();
        var db = app.DatabasePath;
        saved[0] = saved[0] with { Date = "2022-03", Caption = "New growth" };
        Assert.Equal(saved, Rows(db));
        AssertFrame(db, 1, (12, 16, 72, 32), 0);
        AssertPicture(Path.Combine(PreviewsFor(db), saved[0].Key + ".jpg"), 72, 32, "RGBY");
        AssertOriginals(db, Camera(), Picture(), Picture(), Camera());
    }
}
