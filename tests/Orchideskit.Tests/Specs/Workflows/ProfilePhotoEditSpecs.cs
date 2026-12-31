using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class ProfilePhotoEditSpecs
{
    private static readonly string[] CaptionChanges = ["Root tip", "Léa’s new roots", ""];

    [Fact]
    public Task AppendInArchiveThenCorrectEachPrecisionAndClearTheMainPhotoDateWithoutLosingItsFraming() =>
        CollectionAppDriver.RunWithSetupAsync(db =>
        {
            SeedAlbum(db);
            Assert.True(new OrchidStore(db).Archive(5, "Sold", "2024", "Orchid fair"));
        }, async app =>
        {
            var db = app.DatabasePath;
            var plants = app.OpenStore().ListAll();
            var before = Rows(db);
            var events = ReadEvents(db);
            app.SwitchToArchive();
            await app.SelectOrchidAsync(5);
            await app.AssertAlbumAsync(("April 2023", ""), ("2021", "Blue pot"));
            await app.ReturnToProfileAsync();
            await app.ReviewPhotosAsync(Download(db, "original-before-crop.jpg", Camera()),
                Download(db, "later.jpg", Camera(3)));
            app.AssertDuplicateChoices(0);
            app.SetPhotoDraft(1, "", "Later");
            await app.AddReviewedPhotosAsync(1);
            var saved = Rows(db);
            Assert.Equal(before, saved[..^1]);
            Assert.Null(saved[^1].Main);
            Assert.Null(saved[^1].Date);
            Assert.Equal(5L, saved[^1].Orchid);
            Assert.Null(saved[^1].Event);
            var files = ManagedFiles(db);
            var framing = Framing(db);
            await app.AssertAlbumAsync(("April 2023", ""), ("2021", "Blue pot"), ("Date unknown", "Later"));

            var index = 1;
            foreach (var (date, display) in new[] { ("2024", "2024"), ("2024-02", "February 2024"),
                ("2024-02-29", "29 February 2024"), ("", "Date unknown") })
            {
                await app.EditPhotoAsync(index);
                app.AssertPhotoDraft(0, saved[0].Date ?? "", "Blue pot");
                app.SetPhotoDraft(0, date);
                await app.SavePhotoChangesAsync();
                index = date.Length == 0 ? 1 : 0;
                app.AssertPhotoEditFocused(index);
                await app.ReturnToProfileAsync();
                await app.ReopenAsync();
                app.SwitchToArchive();
                await app.SelectOrchidAsync(5);
                if (index == 0)
                    await app.AssertAlbumAsync((display, "Blue pot"), ("April 2023", ""), ("Date unknown", "Later"));
                else
                    await app.AssertAlbumAsync(("April 2023", ""), (display, "Blue pot"), ("Date unknown", "Later"));
                saved[0] = saved[0] with { Date = date.Length == 0 ? null : date };
                Assert.Equal(saved, Rows(db));
                Assert.Equal(files, ManagedFiles(db));
                Assert.Equal(framing, Framing(db));
                Assert.Equal(plants, app.OpenStore().ListAll());
                Assert.Equal(events, ReadEvents(db));
            }
        });

    [Fact]
    public Task AddEditAndClearOneCaptionWhileTheOtherPhotoStaysUncaptionedAndNotesStaySeparate() =>
        CollectionAppDriver.RunWithSetupAsync(db =>
        {
            SeedAlbum(db);
            Sql(db, "UPDATE photos SET caption = '' WHERE main_for = 5;");
        }, async app =>
        {
            var db = app.DatabasePath;
            var plants = app.OpenStore().ListAll();
            var events = ReadEvents(db);
            var expected = Rows(db);
            var framing = Framing(db);
            var files = ManagedFiles(db);
            await app.SelectOrchidAsync(5);
            await app.AssertAlbumAsync(("April 2023", ""), ("2021", ""));

            foreach (var caption in CaptionChanges)
            {
                await app.EditPhotoAsync(0);
                app.AssertPhotoDraft(0, "2023-04", expected[1].Caption);
                app.SetPhotoDraft(0, caption: caption);
                await app.SavePhotoChangesAsync();
                await app.ReturnToProfileAsync();
                await app.ReopenAsync();
                await app.SelectOrchidAsync(5);
                if (expected[1].Caption.Length > 0)
                    Assert.DoesNotContain(expected[1].Caption, app.VisibleProfileText);
                await app.AssertAlbumAsync(("April 2023", caption), ("2021", ""));
                if (expected[1].Caption.Length > 0)
                    Assert.DoesNotContain(expected[1].Caption, app.VisibleAlbumText);
                expected[1] = expected[1] with { Caption = caption };
                Assert.Equal(expected, Rows(db));
                Assert.Equal(files, ManagedFiles(db));
                Assert.Equal(framing, Framing(db));
                Assert.Equal(plants, app.OpenStore().ListAll());
                Assert.Equal(events, ReadEvents(db));
            }
        });

    [Theory]
    [InlineData("2023-02-29")]
    [InlineData("2024-13")]
    [InlineData("2024-2")]
    [InlineData("9999")]
    [InlineData("9999-12")]
    [InlineData("9999-12-31")]
    public Task RejectAnInvalidOrFutureCorrectionAndKeepTheRestOfTheDraftForRetry(string invalid) =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var expected = Rows(db);
            var files = ManagedFiles(db);
            await app.SelectOrchidAsync(5);
            await app.AssertAlbumAsync(("April 2023", ""), ("2021", "Blue pot"));
            await app.EditPhotoAsync(1);
            app.SetPhotoDraft(0, invalid, "Keep my caption");
            await app.RejectPhotoSaveAsync("date");
            app.AssertPhotoDraft(0, invalid, "Keep my caption");
            Assert.Equal(expected, Rows(db));
            Assert.Equal(files, ManagedFiles(db));

            app.SetPhotoDraft(0, "2022-10");
            await app.SavePhotoChangesAsync();
            await app.ReturnToProfileAsync();
            await app.ReopenAsync();
            await app.SelectOrchidAsync(5);
            await app.AssertAlbumAsync(("April 2023", ""), ("October 2022", "Keep my caption"));
            expected[0] = expected[0] with { Date = "2022-10", Caption = "Keep my caption" };
            Assert.Equal(expected, Rows(db));
            Assert.Equal(files, ManagedFiles(db));
        });

    [Theory]
    [InlineData("2021-02-29")]
    [InlineData("9999-07")]
    public Task AnInvalidReviewDateCannotSaveEvenTheOtherValidPicture(string invalid) =>
        CollectionAppDriver.RunWithSetupAsync(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            await app.SelectOrchidAsync(5);
            await app.ReviewPhotosAsync(Download(db, "first.jpg", Camera()), Download(db, "next.png", Picture()));
            app.SetPhotoDraft(0, caption: "Keep me");
            app.SetPhotoDraft(1, invalid, "Second");
            await app.RejectPhotoSaveAsync("date", count: 2);
            app.AssertPhotoDraft(0, "2024-02-29", "Keep me");
            app.AssertPhotoDraft(1, invalid, "Second");
            Assert.Empty(Rows(db));
            Assert.Empty(ManagedFiles(db));
            app.SetPhotoDraft(1, "2020");
            await app.AddReviewedPhotosAsync(2);
            await app.ReopenAsync();
            await app.SelectOrchidAsync(5);
            await app.AssertAlbumAsync(("29 February 2024", "Keep me"), ("2020", "Second"));
            AssertOriginals(db, Camera(), Picture());
        });

    private static string Framing(string db) => Assert.IsType<string>(Sql(db, """
        SELECT json_group_array(json_array(id, crop_x, crop_y, crop_width, crop_height, quarter_turns) ORDER BY id)
        FROM photos;
        """));
}
