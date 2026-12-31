using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableBackupData;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class ProfilePhotoInputSpecs
{
    [Theory]
    [InlineData(720, 600, false, false)]
    [InlineData(720, 600, false, true)]
    [InlineData(720, 600, true, false)]
    [InlineData(720, 600, true, true)]
    [InlineData(1280, 800, false, false)]
    [InlineData(1280, 800, false, true)]
    [InlineData(1280, 800, true, false)]
    [InlineData(1280, 800, true, true)]
    public Task LargerTextKeepsReviewAndEditingReachableAndReturnsToTheSameOrchidAndReadingPosition(
        int width, int height, bool dark, bool keyboard) =>
        CollectionAppDriver.RunWithSetupAsync(db =>
        {
            SeedPair(db);
            var notes = string.Concat(Enumerable.Repeat("Look for fresh roots near the stake.\n", 45));
            Assert.True(new OrchidStore(db).SaveNotes(5, notes));
        }, async app =>
        {
            var db = app.DatabasePath;
            var a = Download(db, "roots.png", Picture());
            var b = Download(db, "blue.jpg", Camera());
            var c = Download(db, "another.png", Picture());
            await app.VisitPhotoProfileAsync(dark, keyboard);
            await app.ReviewByInputAsync(keyboard, a, b, c);
            await app.EnterProfileAlbumAsync(keyboard);
            await app.AssertOpenAlbumAsync(("29 February 2024", ""), ("February 2023", "New roots"));
            await app.CancelPhotoEditAsync(0, keyboard);
            await app.EditPhotoAsync(0, keyboard);
            app.AssertPhotoDraft(0, "2024-02-29", "");
            app.TypeSavedCaption("Fresh spike", keyboard);
            await app.SavePhotoChangesAsync(keyboard);
            app.AssertPhotoEditFocused(0);
            await app.AssertOpenAlbumAsync(("29 February 2024", "Fresh spike"), ("February 2023", "New roots"));
            await app.ReturnToProfileAsync(keyboard);
            AssertOriginals(db, Picture(), Camera());
        }, new(width, height));

    [Fact]
    public Task BusyPickerAndReviewHoldTheLeaseIgnoreRepeatedCloseAndRequireAFreshCloseAfterEscape() =>
        CollectionAppDriver.RunWithSetupAsync(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            var file = Download(db, "spike.jpg", Camera());
            var before = LiveFiles(db);
            await app.SelectOrchidAsync(5);
            await app.HoldPickerThenReviewAsync(file);
            Assert.Equal(before, LiveFiles(db));
            await app.ReopenAsync(_ => Assert.False(app.HoldsCollectionLease));
            Assert.Empty(Rows(db));
            await app.SelectOrchidAsync(5);
            await app.ReviewPhotosAsync(file);
            await app.AddReviewedPhotosAsync(1);
            AssertOriginals(db, Camera());
        });

    [Fact]
    public Task CloseDuringBackgroundInspectionKeepsTheOriginalRecipientAndWaitsForReview() =>
        CollectionAppDriver.RunWithSetupAsync(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            var source = Download(db, "bloom.jpg", Camera());
            await app.SelectOrchidAsync(5);
            await app.CloseDuringPhotoInspectionAsync(source);
            Assert.Empty(Rows(db));
            await app.AddReviewedPhotosAsync(1);
            await app.ReopenAsync(_ => Assert.False(app.HoldsCollectionLease));
            Assert.Equal(5L, Assert.Single(Rows(db)).Orchid);
            AssertOriginals(db, Camera());
        });

    [Fact]
    public Task RepeatedSubmitAndCloseDuringTheWriteCannotDoubleImportOrReleaseTheCollection() =>
        CollectionAppDriver.RunWithSetupAsync(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            await app.SelectOrchidAsync(5);
            await app.ReviewPhotosAsync(Download(db, "first.png", Picture()), Download(db, "second.jpg", Camera()));
            app.SetPhotoDraft(1, caption: "Two flowers");
            await app.RepeatWhileSavingPhotosAsync(2);
            await app.ReopenAsync(_ => Assert.False(app.HoldsCollectionLease));
            await app.SelectOrchidAsync(5);
            await app.AssertAlbumAsync(("29 February 2024", "Two flowers"), ("Date unknown", ""));
            AssertOriginals(db, Picture(), Camera());
            Assert.Equal([5L, null], Rows(db).Select(row => row.Main));
        });

    [Fact]
    public Task ClosingAndResubmittingDuringCorrectionCannotSaveTwiceOrChangeAnotherPicture() =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var before = Rows(db);
            await app.SelectOrchidAsync(5);
            await app.AssertAlbumAsync(("April 2023", ""), ("2021", "Blue pot"));
            Sql(db, """
                CREATE TABLE writes (photo INTEGER);
                CREATE TRIGGER count_writes AFTER UPDATE OF caption ON photos
                    BEGIN INSERT INTO writes VALUES (NEW.id); END;
                """);
            await app.EditPhotoAsync(0);
            app.SetPhotoDraft(0, "2023", "Only once");
            await app.RepeatWhileSavingPhotosAsync(null);
            await app.ReturnToProfileAsync();
            Assert.Equal(1L, Sql(db, "SELECT count(*) FROM writes;"));
            Assert.Equal(before[1].Id, Sql(db, "SELECT photo FROM writes;"));
            Sql(db, "DROP TRIGGER count_writes; DROP TABLE writes;");
            await app.ReopenAsync(_ => Assert.False(app.HoldsCollectionLease));
            before[1] = before[1] with { Date = "2023", Caption = "Only once" };
            Assert.Equal(before, Rows(db));
        });
}
