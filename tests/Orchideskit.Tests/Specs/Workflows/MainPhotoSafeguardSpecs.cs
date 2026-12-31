using System.Security.Cryptography;
using Orchideskit.Tests.Harness;
using Orchideskit.Tests.Specs.Persistence;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableBackupData;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class MainPhotoSafeguardSpecs
{
    [Theory]
    [InlineData(false, 720, 600)]
    [InlineData(true, 1280, 800)]
    public Task AnEmptyProfileShowsTheCompactSproutAndOnlyOffersTheAlbumAfterTheFirstSave(
        bool archived, int width, int height) =>
        CollectionAppDriver.RunWithSetupAsync(db =>
        {
            SeedPair(db);
            if (archived)
                Assert.True(new OrchidStore(db).Archive(5, "Sold", "2024", "Orchid fair"));
        }, async app =>
        {
            var db = app.DatabasePath;
            if (archived)
                app.SwitchToArchive();
            await app.SelectOrchidAsync(5);
            Assert.Equal(5L, app.SelectedOrchid?.Id);
            await app.AssertCompactEmptyProfileAsync();
            await app.CancelPhotoPickerAsync();
            await app.AssertCompactEmptyProfileAsync();
            Assert.Empty(Rows(db));

            await app.ReviewPhotosAsync(Download(db, "first.jpg", Camera()));
            await app.AddReviewedPhotosAsync(1);
            var saved = Assert.Single(Rows(db));
            Assert.Equal(5L, saved.Main);
            await app.AssertMainLayoutAsync();
            await app.OpenProfileAlbumAsync(saved.Id, [saved.Id]);
            await app.ReturnToProfileAsync();
            AssertOriginals(db, Camera());
        }, new(width, height));

    [Theory]
    [InlineData(false, "missing")]
    [InlineData(false, "changed")]
    [InlineData(false, "linked")]
    [InlineData(true, "missing")]
    [InlineData(true, "changed")]
    [InlineData(true, "linked")]
    public Task ConfirmationRechecksTheStoredOriginalAndKeepsTheEditedMainUntilRepairAndRetry(
        bool replace, string problem) =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var before = Rows(db);
            var original = Path.Combine(OriginalsFor(db), before[0].Key);
            await ReviewChangeAsync(app, replace);
            var intact = LiveFiles(db);
            var repair = InterruptOriginal(app.DataDirectory, original, problem);
            var interrupted = LiveFiles(db);
            await app.RejectPictureChangeAsync(replace);
            Assert.Equal(before, Rows(db));
            Assert.Equal(interrupted, LiveFiles(db));

            repair();
            Assert.Equal(intact, LiveFiles(db));
            await app.SavePictureChangeAsync(replace);
            await app.AssertProfileAlbumAsync(replace ? 1 : 2, replace ? [2, 1] : [2]);
            var saved = AssertSaved(db, before, replace);
            await app.ReopenAsync();
            Assert.Equal(saved, Rows(db));
            AssertNoDebris(db);
        });

    private static Action InterruptOriginal(string folder, string original, string problem)
    {
        var old = File.ReadAllBytes(original);
        if (problem == "linked")
        {
            var link = AddLink(folder, original);
            return () =>
            {
                Assert.Equal(old, File.ReadAllBytes(link));
                File.Delete(link);
            };
        }

        if (problem == "missing")
            File.Delete(original);
        else
        {
            // Same length, modification time and readable JPEG, but different content.
            var modified = File.GetLastWriteTimeUtc(original);
            var other = Camera(6);
            Assert.Equal(old.Length, other.Length);
            File.WriteAllBytes(original, other);
            File.SetLastWriteTimeUtc(original, modified);
        }
        return () => File.WriteAllBytes(original, old);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task AnUnrelatedMissingEventOriginalDoesNotBlockChangingTheProfilePicture(bool replace) =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var before = Rows(db);
            var bloom = Assert.Single(before, row => row.Event == 40);
            var unrelated = Path.Combine(OriginalsFor(db), bloom.Key);
            File.Delete(unrelated);
            await ReviewChangeAsync(app, replace);
            await app.SavePictureChangeAsync(replace);
            await app.AssertProfileAlbumAsync(replace ? 1 : 2, replace ? [2, 1] : [2]);
            var saved = AssertSaved(db, before, replace);
            Assert.False(File.Exists(unrelated));
            await app.ReopenAsync();
            Assert.Equal(saved, Rows(db));
            Assert.False(File.Exists(unrelated));
        });

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public Task FailedCleanupReportsTheSaveAndReopeningReclaimsOnlyTheVerifiedOldFilesOnce(
        bool replace, bool preview) =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var before = Rows(db);
            var blocked = OldFile(db, before[0], preview);
            var backup = Destination(db);
            app.OpenStore().SavePortable(backup);
            var earlier = await File.ReadAllBytesAsync(backup);
            var link = await SaveWithBlockedCleanupAsync(app, replace, blocked);
            var saved = AssertSaved(db, before, replace);
            await app.ReopenAsync(_ => File.Delete(link));
            Assert.Equal(saved, Rows(db));
            AssertNoDebris(db);
            Assert.False(File.Exists(blocked));
            var clean = ManagedFiles(db);
            await app.ReopenAsync();
            Assert.Equal(saved, Rows(db));
            Assert.Equal(clean, ManagedFiles(db));
            Assert.Equal(earlier, await File.ReadAllBytesAsync(backup));
            if (replace)
                AssertOriginals(db, Camera(3), Picture(), Picture(), Camera());
            else
                AssertOriginals(db, Picture(), Picture(), Camera());
        });

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public Task AChangedFileAtTheOldPathSurvivesCleanupEvenWhenTheSavedCollectionStillMatches(
        bool replace, bool preview) =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var before = Rows(db);
            var blocked = OldFile(db, before[0], preview);
            var link = await SaveWithBlockedCleanupAsync(app, replace, blocked);
            var saved = AssertSaved(db, before, replace);
            var changed = Camera(6);
            await app.ReopenAsync(_ =>
            {
                File.Delete(link);
                File.WriteAllBytes(blocked, changed);
            });
            Assert.Equal(changed, await File.ReadAllBytesAsync(blocked));
            await app.ReopenAsync();
            Assert.Equal(changed, await File.ReadAllBytesAsync(blocked));
            Assert.Equal(saved, Rows(db));
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task AFileClaimedByAnotherOrchidAfterTheSaveSurvivesCleanupEvenWhenTheDigestMatches(bool replace) =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var before = Rows(db);
            var old = before[0];
            var original = OldFile(db, old, preview: false);
            var link = await SaveWithBlockedCleanupAsync(app, replace, original);
            var saved = AssertSaved(db, before, replace);
            var other = Assert.Single(saved, row => row.Orchid == 17);
            Assert.Equal(old.Digest, other.Digest);
            // The other Vanda has the identical download. A later write now owns the old key.
            await app.ReopenAsync(database =>
            {
                File.Delete(link);
                using var connection = EventSessionData.Connection(database);
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = "UPDATE photos SET file_key = $key WHERE id = $id;";
                command.Parameters.AddWithValue("$key", Convert.FromHexString(old.Key));
                command.Parameters.AddWithValue("$id", other.Id);
                Assert.Equal(1, command.ExecuteNonQuery());
            });
            var expected = saved.Select(row => row == other ? other with { Key = old.Key } : row).ToArray();
            Assert.Equal(expected, Rows(db));
            Assert.Equal(Camera(), await File.ReadAllBytesAsync(original));
            await app.ReopenAsync();
            Assert.Equal(expected, Rows(db));
            Assert.Equal(Camera(), await File.ReadAllBytesAsync(original));
        });

    private static string OldFile(string db, Row row, bool preview) => preview
        ? Path.Combine(PreviewsFor(db), row.Key + ".jpg")
        : Path.Combine(OriginalsFor(db), row.Key);

    private static async Task ReviewChangeAsync(CollectionAppDriver app, bool replace)
    {
        await app.SelectOrchidAsync(5);
        await app.OpenProfileAlbumAsync(1, [2, 1]);
        if (replace)
            await app.ReviewReplacementAsync(1, Download(app.DatabasePath, "replacement.jpg", Camera(3)));
        else
            await app.ReviewPhotoRemovalAsync(1);
    }

    private static async Task<string> SaveWithBlockedCleanupAsync(CollectionAppDriver app, bool replace, string file)
    {
        await ReviewChangeAsync(app, replace);
        var bytes = await File.ReadAllBytesAsync(file);
        string? link = null;
        // The SQLite reader pins COMMIT after validation. A new alias makes deletion unsafe.
        await app.CapturePictureChangeAsync(replace, beforeCommit: () => link = AddLink(app.DataDirectory, file));
        app.AssertPhotoCleanupWarning();
        Assert.NotNull(link);
        Assert.Equal(bytes, await File.ReadAllBytesAsync(link));
        Assert.Equal(bytes, await File.ReadAllBytesAsync(file));
        await app.AssertProfileAlbumAsync(replace ? 1 : 2, replace ? [2, 1] : [2]);
        return link;
    }

    // Opening another store here would run reconciliation before the first real restart.
    private static Row[] AssertSaved(string db, Row[] before, bool replace)
    {
        var rows = Rows(db);
        var downloads = Path.Combine(Path.GetDirectoryName(db)!, "Downloads");
        Assert.Equal(Camera(), File.ReadAllBytes(Path.Combine(downloads, "camera.jpg")));
        if (replace)
        {
            var next = Camera(3);
            Assert.NotEqual(before[0].Key, rows[0].Key);
            var expected = before[0] with { Key = rows[0].Key, Digest = Convert.ToHexString(SHA256.HashData(next)) };
            Assert.Equal(before[1..].Prepend(expected), rows);
            Assert.Equal(next, File.ReadAllBytes(Path.Combine(OriginalsFor(db), rows[0].Key)));
            Assert.Equal(next, File.ReadAllBytes(Path.Combine(downloads, "replacement.jpg")));
        }
        else
            Assert.Equal(before[2..].Prepend(before[1] with { Main = 5 }), rows);
        return rows;
    }
}
