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
public sealed class EventSessionPhotoRegressionSpecs
{
    [Fact]
    public Task TabbingToRemoveRevealsTheWholeRecipientIncludingAddPhotosAndTheEmptyCount() =>
        RunSession(db =>
        {
            var store = new OrchidStore(db);
            for (var index = 0; index < 12; index++)
                store.Add("Vanda Blue");
        }, async app =>
        {
            app.EnlargeProfileText();
            var plants = app.VisibleOrchids.ToArray();
            app.BeginPhotoSession(Bloom, plants, keyboard: true);
            app.TabToRemoveAndAssertWholeRecipientVisible(plants[^2]);
            await app.CancelEventAsync();
        }, new(720, 600));

    [Fact]
    public Task RetryingTheOpenDraftCleansUpTheAbandonedImportBeforeTheSessionChangesTheCollection() =>
        RunSession(SeedPair, async app =>
        {
            var db = app.DatabasePath;
            var plants = app.VisibleOrchids.ToArray();
            var bud = Download(db, "bud.jpg", Camera());
            var flower = Download(db, "flower.png", Picture());

            async Task PrepareAsync()
            {
                app.BeginPhotoSession(Bloom, plants);
                await app.AttachRecipientAsync(plants[0], bud, "Bud");
                await app.AttachRecipientAsync(plants[1], flower, "Flower");
            }

            // Capture the real journal for this path and restore the two-plant fixture while closed.
            await PrepareAsync();
            var pending = await app.CaptureSessionImportAsync(2, 2);
            await app.ReopenAsync(database =>
            {
                Sql(database, "DELETE FROM photos; DELETE FROM events;");
                Directory.Delete(database + ".files", recursive: true);
            });

            await PrepareAsync();
            Sql(db, """
                CREATE TRIGGER reject_photo BEFORE INSERT ON photos
                BEGIN SELECT RAISE(ABORT, 'Import failed'); END;
                """);
            Assert.Contains("try again", await app.AttemptRejectedSessionAsync(2), StringComparison.OrdinalIgnoreCase);
            Sql(db, "DROP TRIGGER reject_photo;");
            Assert.Empty(ReadEvents(db));
            Assert.Empty(Rows(db));

            // Replay what blocked cleanup left behind. Keep this editor and its store open for retry.
            foreach (var (path, bytes) in pending)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllBytes(path, bytes);
            }
            var unrelated = Path.Combine(OriginalsFor(db), "other.jpg");
            File.Copy(bud, unrelated);
            var requests = app.EventPhotoPickerRequests;
            await app.SaveSessionAsync(2);
            app.AssertSavedRecipients(Bloom.Kind, plants);
            Assert.Equal(requests, app.EventPhotoPickerRequests);
            var abandoned = pending.Select(file => file.Path).Where(File.Exists).ToArray();
            await app.ReopenAsync();
            await AssertSessionPhotosAsync(app, Bloom, (plants[0], [(bud, "Bud")]), (plants[1], [(flower, "Flower")]));
            Assert.Equal(Camera(), File.ReadAllBytes(bud));
            Assert.Equal(Picture(), File.ReadAllBytes(flower));
            Assert.Equal(Camera(), File.ReadAllBytes(unrelated));
            Assert.Empty(abandoned);
            AssertNoDebris(db, unrelated);
        });
}
