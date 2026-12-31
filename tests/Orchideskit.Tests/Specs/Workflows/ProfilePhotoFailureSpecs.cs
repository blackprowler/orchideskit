using Orchideskit.Tests.Harness;
using Orchideskit.Tests.Specs.Persistence;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class ProfilePhotoFailureSpecs
{
    [Fact]
    public Task AnUnavailablePickerExplainsHowToRetryAndReturnsToTheSameProfile() =>
        CollectionAppDriver.RunWithSetupAsync(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            var source = Download(db, "flower.jpg", Camera());
            var before = PortableBackupData.LiveFiles(db);
            await app.SelectOrchidAsync(5);
            await app.FailPhotoPickerAsync();
            Assert.Equal(5L, app.SelectedOrchid?.Id);
            Assert.Equal(before, PortableBackupData.LiveFiles(db));
            await app.ReviewPhotosAsync(source);
            await app.AddReviewedPhotosAsync(1);
            AssertOriginals(db, Camera());
        });

    [Fact]
    public Task ReplacingAReviewedFileWithADifferentReadablePictureRequiresAFreshChoiceBeforeEitherIsSaved() =>
        CollectionAppDriver.RunWithSetupAsync(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            var first = Download(db, "first.png", Picture());
            var second = Download(db, "second.jpg", Camera());
            var replacement = Camera(capture: "2020:06:13 14:59:58");
            var modified = File.GetLastWriteTimeUtc(second);
            await app.SelectOrchidAsync(5);
            await app.ReviewPhotosAsync(first, second);
            app.AssertPhotoDraft(1, "2024-02-29", "");
            app.SetPhotoDraft(0, caption: "Keep this draft");
            Assert.Equal(new FileInfo(second).Length, replacement.LongLength);
            await File.WriteAllBytesAsync(second, replacement);
            File.SetLastWriteTimeUtc(second, modified);
            await app.RejectChangedSourceAsync("second.jpg");
            app.AssertPhotoDraft(0, "", "Keep this draft");
            Assert.Empty(Rows(db));
            Assert.Empty(ManagedFiles(db));
            Assert.Equal(Picture(), await File.ReadAllBytesAsync(first));
            Assert.Equal(replacement, await File.ReadAllBytesAsync(second));
            await app.CancelPhotosAsync();

            await app.ReviewPhotosAsync(first, second);
            app.AssertPhotoDraft(1, "2020-06-13", "");
            await app.AddReviewedPhotosAsync(2);
            await app.ReopenAsync();
            await app.SelectOrchidAsync(5);
            await app.AssertAlbumAsync(("13 June 2020", ""), ("Date unknown", ""));
            AssertOriginals(db, Picture(), replacement);
        });

    [Fact]
    public Task AnInterruptedCorrectionPreservesTheOldDateAndCaptionThenSavesBothOnRetry() =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var saved = Rows(db);
            var files = ManagedFiles(db);
            await app.SelectOrchidAsync(5);
            await app.AssertAlbumAsync(("April 2023", ""), ("2021", "Blue pot"));
            await app.EditPhotoAsync(1);
            app.SetPhotoDraft(0, "2022", "Blue pot in shade");
            Sql(db, """
                CREATE TRIGGER stop_edit AFTER UPDATE OF caption ON photos
                    BEGIN SELECT RAISE(ABORT, 'Interrupted correction'); END;
                """);
            await app.RejectPhotoSaveAsync("try again");
            app.AssertPhotoDraft(0, "2022", "Blue pot in shade");
            Assert.Equal(saved, Rows(db));
            Assert.Equal(files, ManagedFiles(db));
            Sql(db, "DROP TRIGGER stop_edit;");
            await app.SavePhotoChangesAsync();
            await app.ReturnToProfileAsync();
            await app.ReopenAsync();
            await app.SelectOrchidAsync(5);
            await app.AssertAlbumAsync(("April 2023", ""), ("2022", "Blue pot in shade"));
            saved[0] = saved[0] with { Date = "2022", Caption = "Blue pot in shade" };
            Assert.Equal(saved, Rows(db));
            Assert.Equal(files, ManagedFiles(db));
        });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task SqliteFullOnTheSecondInsertKeepsEveryOriginalAndEditAndAllowsOneRetry(bool restart) =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var first = Download(db, "first.jpg", Camera(3));
            var second = Download(db, "second.jpg", Camera(6));
            var unrelated = Path.Combine(OriginalsFor(db), "unrelated.jpg");
            File.Copy(first, unrelated);
            var before = new RecoveryDiary(db);
            var files = ManagedFiles(db);
            var saved = Rows(db);
            await app.SelectOrchidAsync(5);
            await app.AssertAlbumAsync(("April 2023", ""), ("2021", "Blue pot"));
            await app.ReturnToProfileAsync();
            await app.ReviewPhotosAsync(first, second);
            app.SetPhotoDraft(0, "2020", "First");
            app.SetPhotoDraft(1, "2019", "Second");
            // The first AUTOINCREMENT succeeds. The next insert hits SQLite's real SQLITE_FULL path.
            Sql(db, "UPDATE sqlite_sequence SET seq = 9223372036854775806 WHERE name = 'photos';");
            await app.RejectPhotoSaveAsync("try again", count: 2);
            app.AssertPhotoDraft(0, "2020", "First");
            app.AssertPhotoDraft(1, "2019", "Second");
            Assert.Equal(files, ManagedFiles(db));
            before.AssertPreservedForRepair(db);
            if (restart)
            {
                await app.CancelPhotosAsync();
                await app.ReopenAsync();
                before.AssertPreservedForRepair(db);
                Assert.Equal(files, ManagedFiles(db));
                await app.SelectOrchidAsync(5);
                await app.ReviewPhotosAsync(first, second);
                app.AssertDuplicateChoices();
                app.SetPhotoDraft(0, "2020", "First");
                app.SetPhotoDraft(1, "2019", "Second");
            }
            Sql(db, "UPDATE sqlite_sequence SET seq = (SELECT max(id) FROM photos) WHERE name = 'photos';");
            await app.AddReviewedPhotosAsync(2);
            await app.ReopenAsync();
            await app.SelectOrchidAsync(5);
            await app.AssertAlbumAsync(("April 2023", ""), ("2021", "Blue pot"), ("2020", "First"), ("2019", "Second"));
            var rows = Rows(db);
            Assert.Equal(saved, rows[..^2]);
            Assert.Equal(Camera(3), await File.ReadAllBytesAsync(first));
            Assert.Equal(Camera(6), await File.ReadAllBytesAsync(second));
            Assert.Equal(Camera(3), await File.ReadAllBytesAsync(unrelated));
            Assert.Equal(Camera(3), await File.ReadAllBytesAsync(app.OpenStore().Original(rows[^2].Id)));
            Assert.Equal(Camera(6), await File.ReadAllBytesAsync(app.OpenStore().Original(rows[^1].Id)));
            AssertNoDebris(db, unrelated);
        });

    [Fact]
    public Task APreviewFailureAfterCommitOffersReloadAndDoesNotSaveTheSelectionAgain() =>
        CollectionAppDriver.RunWithSetupAsync(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            var source = Download(db, "flower.jpg", Camera(6));
            await app.SelectOrchidAsync(5);
            await app.ReviewPhotosAsync(source);
            app.SetPhotoDraft(0, caption: "First bloom");
            // Only the optimized directory is unavailable. The original and row can commit.
            var optimized = PreviewsFor(db);
            Directory.CreateDirectory(Path.GetDirectoryName(optimized)!);
            await File.WriteAllTextAsync(optimized, "Blocked");
            await app.AddReviewedPhotosAsync(1);
            var committed = Assert.Single(Rows(db));
            Assert.Equal("First bloom", committed.Caption);
            Assert.Equal(Camera(6), await File.ReadAllBytesAsync(app.OpenStore().Original(committed.Id)));
            Assert.Equal("Blocked", await File.ReadAllTextAsync(optimized));
            File.Delete(source);
            await app.ReloadCommittedPhotosAsync(() => File.Delete(optimized));
            await app.AssertAlbumAsync(("29 February 2024", "First bloom"));
            AssertPicture(Assert.Single(Files(optimized)), 64, 96, "BRYG");
            await app.ReopenAsync();
            Assert.Equal(committed, Assert.Single(Rows(db)));
            AssertOriginals(db, Camera(6));
        });
}
