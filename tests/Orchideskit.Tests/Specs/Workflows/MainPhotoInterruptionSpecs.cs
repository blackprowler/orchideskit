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
public sealed class MainPhotoInterruptionSpecs
{
    [Fact]
    public Task ABlockedNewPreviewAfterReplacementOffersReloadWithoutReplacingTheOriginalAgain() =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var source = Download(db, "fresh.jpg", Camera(3));
            await app.SelectOrchidAsync(5);
            await app.OpenProfileAlbumAsync(1, [2, 1]);
            var before = Rows(db);
            await app.ReviewReplacementAsync(1, source);
            // Block only the fresh display copy. The old preview and both originals remain usable.
            await app.CapturePictureChangeAsync(replace: true, afterStaging: original =>
                Directory.CreateDirectory(Path.Combine(PreviewsFor(db), Path.GetFileName(original) + ".jpg")));
            var saved = Rows(db);
            Assert.NotEqual(before[0].Key, saved[0].Key);
            Assert.Equal(before[1..], saved[1..]);
            Assert.Equal(Camera(3), await File.ReadAllBytesAsync(Path.Combine(OriginalsFor(db), saved[0].Key)));
            File.Delete(source);
            await app.ReloadAfterPictureChangeAsync(() =>
                Directory.Delete(Path.Combine(PreviewsFor(db), saved[0].Key + ".jpg")));
            await app.AssertProfileAlbumAsync(1, 2, 1);
            AssertPicture(Path.Combine(PreviewsFor(db), saved[0].Key + ".jpg"), 96, 64, "YBGR");
            await app.ReopenAsync();
            Assert.Equal(saved, Rows(db));
            AssertNoDebris(db);
        });

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public Task RestartBeforeOrAfterCommitKeepsExactlyOneCompleteVersionAndOnlyARolledBackChangeNeedsRetry(
        bool replace, bool committed) =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var source = Path.Combine(app.DataDirectory, "Downloads", "camera.jpg");
            var next = Download(db, "replacement.jpg", Camera(3));
            var unrelated = Path.Combine(OriginalsFor(db), Guid.NewGuid().ToString("N"));
            File.Copy(source, unrelated);
            await app.SelectOrchidAsync(5);
            await app.OpenProfileAlbumAsync(1, [2, 1]);
            var before = Rows(db);
            var files = ManagedFiles(db);
            var oldDatabase = await File.ReadAllBytesAsync(db);
            await ReviewChangeAsync(app, replace, next);
            var interrupted = await app.CapturePictureChangeAsync(replace);
            var saved = Rows(db);
            var oldKey = before[0].Key;
            Assert.Contains(interrupted, entry => entry.Path == Path.Combine(OriginalsFor(db), oldKey) &&
                entry.Bytes.SequenceEqual(Camera()));
            Assert.Contains(interrupted, entry => entry.Path == Path.Combine(PreviewsFor(db), oldKey + ".jpg"));
            if (replace)
                Assert.Contains(interrupted, entry => entry.Path == Path.Combine(OriginalsFor(db), saved[0].Key) &&
                    entry.Bytes.SequenceEqual(Camera(3)));

            await app.ReopenAsync(database =>
            {
                RestoreInterruptedFiles(database, interrupted);
                if (!committed)
                    File.WriteAllBytes(database, oldDatabase);
            });
            Assert.Equal(committed ? saved : before, Rows(db));
            await app.SelectOrchidAsync(5);
            if (!committed)
            {
                Assert.Equal(files, ManagedFiles(db));
                await app.OpenProfileAlbumAsync(1, [2, 1]);
                AssertPicture(app.OpenStore().Preview(1), 32, 48, "BRYG");
                await ReviewChangeAsync(app, replace, next);
                await app.SavePictureChangeAsync(replace);
                await app.ReopenAsync();
                await app.SelectOrchidAsync(5);
            }
            await app.OpenProfileAlbumAsync(replace ? 1 : 2, replace ? [2, 1] : [2]);
            AssertCommittedChange(app, replace, before);
            AssertNoDebris(db, unrelated);
            Assert.Equal(Camera(), await File.ReadAllBytesAsync(unrelated));
            Assert.Equal(Camera(), await File.ReadAllBytesAsync(source));
            Assert.Equal(Camera(3), await File.ReadAllBytesAsync(next));
        });

    [Fact]
    public Task RollingBackAReplacementCannotDiscardChangedBytesUnderTheFreshKey() =>
        CollectionAppDriver.RunWithSetupAsync(SeedAlbum, async app =>
        {
            var db = app.DatabasePath;
            var next = Download(db, "replacement.jpg", Camera(3));
            await app.SelectOrchidAsync(5);
            await app.OpenProfileAlbumAsync(1, [2, 1]);
            var before = Rows(db);
            var oldDatabase = await File.ReadAllBytesAsync(db);
            await app.ReviewReplacementAsync(1, next);
            var interrupted = await app.CapturePictureChangeAsync(replace: true);
            var fresh = Path.Combine(OriginalsFor(db), Rows(db)[0].Key);
            Assert.Contains(interrupted, entry => entry.Path == fresh && entry.Bytes.SequenceEqual(Camera(3)));
            var changed = Camera(6);
            await app.ReopenAsync(database =>
            {
                RestoreInterruptedFiles(database, interrupted);
                File.WriteAllBytes(database, oldDatabase);
                File.WriteAllBytes(fresh, changed);
            });
            Assert.Equal(before, Rows(db));
            Assert.Equal(changed, await File.ReadAllBytesAsync(fresh));
            await app.SelectOrchidAsync(5);
            await app.OpenProfileAlbumAsync(1, [2, 1]);
            await app.ReopenAsync();
            Assert.Equal(before, Rows(db));
            Assert.Equal(changed, await File.ReadAllBytesAsync(fresh));
            Assert.Equal(Camera(3), await File.ReadAllBytesAsync(next));
            Assert.Equal(Camera(), await File.ReadAllBytesAsync(Path.Combine(OriginalsFor(db), before[0].Key)));
            AssertPicture(Path.Combine(PreviewsFor(db), before[0].Key + ".jpg"), 32, 48, "BRYG");
        });

    private static Task ReviewChangeAsync(CollectionAppDriver app, bool replace, string next) => replace
        ? app.ReviewReplacementAsync(1, next)
        : app.ReviewPhotoRemovalAsync(1);

    private static void RestoreInterruptedFiles(string database, (string Path, byte[] Bytes)[] files)
    {
        Directory.Delete(database + ".files", recursive: true);
        foreach (var (path, bytes) in files)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, bytes);
        }
    }

    private static void AssertCommittedChange(CollectionAppDriver app, bool replace,
        PhotoFileData.Row[] before)
    {
        var db = app.DatabasePath;
        var rows = Rows(db);
        if (replace)
        {
            Assert.NotEqual(before[0].Key, rows[0].Key);
            before[0] = before[0] with { Key = rows[0].Key, Digest = rows[0].Digest };
            Assert.Equal(before, rows);
            Assert.Equal(0L, Sql(db, "SELECT quarter_turns FROM photos WHERE id = 1;"));
            Assert.Equal(1L, Sql(db, """
                SELECT count(*) FROM photos WHERE id = 1 AND crop_x IS NULL AND crop_y IS NULL
                    AND crop_width IS NULL AND crop_height IS NULL;
                """));
            Assert.Equal(Camera(3), File.ReadAllBytes(app.OpenStore().Original(1)));
            AssertPicture(app.OpenStore().Preview(1), 96, 64, "YBGR");
        }
        else
        {
            before[1] = before[1] with { Main = 5 };
            Assert.Equal(before[1..], rows);
            AssertPicture(app.OpenStore().Preview(2));
        }
    }
}
