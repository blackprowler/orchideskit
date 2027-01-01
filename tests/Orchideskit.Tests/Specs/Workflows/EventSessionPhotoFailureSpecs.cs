using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;
using static Orchideskit.Tests.Specs.Workflows.EventSessionPhotoScenario;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class EventSessionPhotoFailureSpecs
{
    [Fact]
    public Task FailureOnTheSecondPhotographedRecipientRollsBackEveryoneAndRetriesWithoutPickingAgain() =>
        RunSession(SeedTrio, async app =>
        {
            var db = app.DatabasePath;
            var plants = app.VisibleOrchids.ToArray();
            var first = Download(db, "first.jpg", Camera());
            var last = Download(db, "last.png", Picture());
            var draft = new HistoryEntry(null, "Fertilizing", null, "Half strength", "Grow");
            app.BeginPhotoSession(draft, plants);
            await app.AttachRecipientAsync(plants[0], first, "Roots");
            await app.AttachRecipientAsync(plants[2], last, "Leaves");
            Sql(db, """
                CREATE TRIGGER reject_second BEFORE INSERT ON photos
                WHEN EXISTS (SELECT 1 FROM photos WHERE orchid_id <> NEW.orchid_id)
                BEGIN SELECT RAISE(ABORT, 'Second recipient failed'); END;
                """);

            Assert.Contains("try again", await app.AttemptRejectedSessionAsync(3), StringComparison.OrdinalIgnoreCase);
            app.AssertRecipients(plants);
            app.AssertSessionDraft(draft);
            app.AssertRecipientPhotos(plants[0], first);
            app.AssertRecipientPhotos(plants[1]);
            app.AssertRecipientPhotos(plants[2], last);
            Assert.Empty(ReadEvents(db));
            Assert.Empty(Rows(db));
            Assert.Empty(ManagedFiles(db));
            Assert.Equal(Camera(), File.ReadAllBytes(first));
            Assert.Equal(Picture(), File.ReadAllBytes(last));

            Sql(db, "DROP TRIGGER reject_second;");
            await app.SaveSessionAsync(3);
            app.AssertSavedRecipients(draft.Kind, plants);
            Assert.Equal(2, app.EventPhotoPickerRequests);
            await app.ReopenAsync();
            await AssertSessionPhotosAsync(app, draft, (plants[0], [(first, "Roots")]), (plants[1], []),
                (plants[2], [(last, "Leaves")]));
            AssertNoDebris(db);
        });

    [Fact]
    public Task ChangedFileIsCaughtBeforeAnyEventInsertAndOnlyThatRecipientNeedsAFreshReview() =>
        RunSession(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            var plants = app.VisibleOrchids.ToArray();
            var keep = Download(db, "bud.jpg", Camera());
            var changed = Download(db, "flower.jpg", Camera(3));
            app.BeginPhotoSession(Bloom, plants);
            await app.AttachRecipientAsync(plants[0], keep, "Bud");
            await app.AttachRecipientAsync(plants[1], changed, "Old");
            File.WriteAllBytes(changed, Camera(6));
            Sql(db, """
                CREATE TRIGGER reject_early BEFORE INSERT ON events
                BEGIN SELECT RAISE(ABORT, 'Check every original first'); END;
                """);
            await app.RejectChangedRecipientPhotoAsync(2, changed);
            Assert.Empty(ReadEvents(db));
            Assert.Empty(Rows(db));
            Assert.Empty(ManagedFiles(db));
            app.AssertSessionDraft(Bloom);
            app.AssertRecipientPhotos(plants[0], keep);
            app.AssertRecipientPhotos(plants[1], changed);
            app.RemoveRecipientPhoto(plants[1], 0, keyboard: true);
            app.AssertRecipientPhotos(plants[1]);
            await app.AttachRecipientAsync(plants[1], changed, "New");
            Sql(db, "DROP TRIGGER reject_early;");

            await app.SaveSessionAsync(2);
            Assert.Equal(3, app.EventPhotoPickerRequests);
            await app.ReopenAsync();
            await AssertSessionPhotosAsync(app, Bloom, (plants[0], [(keep, "Bud")]), (plants[1], [(changed, "New")]));
            Assert.Equal(Camera(6), File.ReadAllBytes(changed));
            AssertNoDebris(db);
        });

    [Fact]
    public Task TheLastRemainingRecipientCanStillRemoveAndAddPictures() =>
        RunSession(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            var plants = app.VisibleOrchids.ToArray();
            var file = Download(db, "flower.jpg", Camera());
            app.BeginPhotoSession(Bloom, plants);
            await app.AttachRecipientAsync(plants[1], file, "Before");
            app.RemoveRecipient(plants[0]);
            app.AssertRecipients(plants[1]);
            app.AssertRecipientPhotos(plants[1], file);
            app.RemoveRecipientPhoto(plants[1], 0, keyboard: false);
            app.AssertRecipientPhotos(plants[1]);
            await app.AttachRecipientAsync(plants[1], file, "After", keyboard: true);
            await app.SaveSessionAsync(1);
            app.AssertSavedRecipients(Bloom.Kind, plants[1]);
            await app.ReopenAsync();
            await AssertSessionPhotosAsync(app, Bloom, (plants[1], [(file, "After")]));
            AssertOriginals(db, Camera());
        });

    [Fact]
    public Task FailedDisplayAfterCommitReloadsTheOriginalsWithoutRepeatingTheSessionOrImport() =>
        RunSession(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            var plants = app.VisibleOrchids.ToArray();
            var first = Download(db, "bud.jpg", Camera());
            var second = Download(db, "root.png", Picture());
            app.BeginPhotoSession(Bloom, plants);
            await app.AttachRecipientAsync(plants[0], first, "Bud");
            await app.AttachRecipientAsync(plants[1], second, "Root");
            var blocked = PreviewsFor(db);
            Directory.CreateDirectory(Path.GetDirectoryName(blocked)!);
            File.WriteAllText(blocked, "Unavailable");
            await app.SaveSessionAsync(2);
            app.AssertSavedRecipients(Bloom.Kind, plants);
            await app.WaitForHistoryImageFailureAsync();
            var events = ReadEvents(db);
            var photos = Rows(db);
            Assert.Contains("Reload History", app.TimelineMessage);
            Assert.Equal("Unavailable", File.ReadAllText(blocked));
            File.Delete(blocked);
            await app.ReloadHistoryAsync();
            await app.AssertEventPicturesAsync(Assert.Single(app.TimelineEntries), 1);
            Assert.Equal(2, app.EventPhotoPickerRequests);
            await app.ReopenAsync();
            await AssertSessionPhotosAsync(app, Bloom, (plants[0], [(first, "Bud")]), (plants[1], [(second, "Root")]));
            Assert.Equal(events, ReadEvents(db));
            Assert.Equal(photos, Rows(db));
            AssertNoDebris(db);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task RestartWithOnePendingImportRestoresTheWholeSessionOrNothingAndRebuildsMissingPreviews(bool committed) =>
        RunSession(SeedTrio, async app =>
        {
            var db = app.DatabasePath;
            var plants = app.VisibleOrchids.ToArray();
            var first = Download(db, "bud.jpg", Camera());
            var last = Download(db, "flower.jpg", Camera(6));
            var unrelated = Path.Combine(Directory.CreateDirectory(OriginalsFor(db)).FullName, "other.jpg");
            File.Copy(first, unrelated);
            var files = ManagedFiles(db);
            var before = await File.ReadAllBytesAsync(db);

            async Task PrepareSessionAsync()
            {
                app.BeginPhotoSession(Bloom, plants);
                await app.AttachRecipientAsync(plants[0], first, "Bud");
                await app.AttachRecipientAsync(plants[2], last, "Flower");
            }

            await PrepareSessionAsync();
            var interrupted = await app.CaptureSessionImportAsync(3, 2);
            var saved = ReadEvents(db);
            var photos = Rows(db);
            await app.ReopenAsync(database =>
            {
                // Replay the actual journal and original files with either SQLite outcome, before preview creation.
                Directory.Delete(database + ".files", recursive: true);
                foreach (var (path, bytes) in interrupted)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    File.WriteAllBytes(path, bytes);
                }
                if (!committed)
                    File.WriteAllBytes(database, before);
            });
            Assert.Equal(plants, app.VisibleOrchids);
            if (committed)
            {
                Assert.Equal(saved, ReadEvents(db));
                Assert.Equal(photos, Rows(db));
            }
            else
            {
                Assert.Empty(ReadEvents(db));
                Assert.Empty(Rows(db));
                Assert.Equal(files, ManagedFiles(db));
                await PrepareSessionAsync();
                await app.SaveSessionAsync(3);
            }
            await app.ReopenAsync();
            await AssertSessionPhotosAsync(app, Bloom, (plants[0], [(first, "Bud")]), (plants[1], []),
                (plants[2], [(last, "Flower")]));
            Assert.Equal(Camera(), File.ReadAllBytes(first));
            Assert.Equal(Camera(6), File.ReadAllBytes(last));
            Assert.Equal(Camera(), File.ReadAllBytes(unrelated));
            AssertNoDebris(db, unrelated);
        });
}
