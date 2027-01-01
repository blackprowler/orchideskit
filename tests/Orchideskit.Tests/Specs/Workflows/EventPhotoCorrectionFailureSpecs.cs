using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;
using static Orchideskit.Tests.Specs.Workflows.EventPhotoCorrectionScenario;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class EventPhotoCorrectionFailureSpecs
{
    [Theory]
    [InlineData("Move")]
    [InlineData("Replace")]
    [InlineData("Remove")]
    public Task AnInterruptedSaveKeepsTheReviewForRetryAndBusyCommandsCannotRepeatOrCloseIt(string command) =>
        Run(SeedHistory, async app =>
        {
            var db = app.DatabasePath;
            var source = await ManageMiddleAsync(app);
            var saved = Rows(db);
            var events = ReadEvents(db);
            var files = ManagedFiles(db);
            await ReviewAsync(app, source, command);
            Sql(db, """
                CREATE TRIGGER reject_update AFTER UPDATE ON photos
                    BEGIN SELECT RAISE(ABORT, 'Interrupted update'); END;
                CREATE TRIGGER reject_delete AFTER DELETE ON photos
                    BEGIN SELECT RAISE(ABORT, 'Interrupted removal'); END;
                """);
            await app.RejectEventCorrectionAsync(command, "try again");
            Sql(db, "DROP TRIGGER reject_update; DROP TRIGGER reject_delete;");
            Assert.Equal(saved, Rows(db));
            Assert.Equal(files, ManagedFiles(db));

            await app.SaveEventCorrectionAsync(command, keyboard: true, holdWrite: true);
            var result = command switch { "Move" => "moved", "Replace" => "replaced", _ => "removed" };
            await app.AssertEventCorrectionAsync(source, command == "Replace" ? 3 : 2, result,
                command == "Move" ? Entry(app, 41) : null);
            Assert.Equal(command == "Replace" ? 1 : 0, app.EventPhotoPickerRequests);
            await app.ReopenAsync(_ => Assert.False(app.HoldsCollectionLease));
            Assert.Equal(events, ReadEvents(db));
            var rows = Rows(db);
            Assert.Equal(saved.Where(row => row.Id != 5), rows.Where(row => row.Id != 5));
            if (command == "Remove")
                Assert.DoesNotContain(rows, row => row.Id == 5);
            else if (command == "Move")
                Assert.Equal(saved[4] with { Event = 41 }, rows[4]);
            else
                Assert.Equal(Camera(6), File.ReadAllBytes(app.OpenStore().Original(5)));
            AssertNoDebris(db);
        });

    [Theory]
    [InlineData("Move")]
    [InlineData("Replace")]
    [InlineData("Remove")]
    public Task ARemovedDestinationOrAReassignedSourceCannotBeConfirmedFromAnOldReview(string command) =>
        Run(SeedHistory, async app =>
        {
            var db = app.DatabasePath;
            var source = await ManageMiddleAsync(app);
            await ReviewAsync(app, source, command);
            var store = app.OpenStore();
            if (command == "Move")
                store.ChangeActivityRemoval(41, restore: false);
            else
            {
                var target = Assert.Single(store.EventPictures(5), picture => picture.Id == 5);
                Assert.True(store.MovePicture(5, target, 44));
            }
            var changed = Rows(db);
            var events = ReadEvents(db);
            var files = ManagedFiles(db);
            await app.RejectEventCorrectionAsync(command, "stale");
            await app.CancelEventCorrectionAsync(command, 5, keyboard: true);
            await app.CancelPhotoManagerAsync(source);
            Assert.Equal(changed, Rows(db));
            Assert.Equal(events, ReadEvents(db));
            Assert.Equal(files, ManagedFiles(db));
        });

    private static Task ReviewAsync(CollectionAppDriver app, HistoryEntry source, string command) => command switch
    {
        "Move" => app.ChooseMoveDestinationAsync(source, Entry(app, 41), keyboard: true),
        "Replace" => app.ReviewEventReplacementAsync(5, Download(app.DatabasePath, "next.jpg", Camera(6))),
        _ => app.ReviewEventRemovalAsync(5)
    };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ACommittedReplacementReportsPendingCleanupOrReloadsHistoryWithoutRepeatingTheSave(bool cleanup) =>
        Run(SeedHistory, async app =>
        {
            var db = app.DatabasePath;
            var source = await ManageMiddleAsync(app);
            var old = Rows(db)[4];
            var path = Download(db, "fresh.jpg", Camera(6));
            await app.ReviewEventReplacementAsync(5, path);
            var blocked = await app.InterruptEventReplacementAsync(old.Key, cleanup);
            var saved = Rows(db);
            Assert.NotEqual(old.Key, saved[4].Key);
            Assert.Equal(old with { Key = saved[4].Key, Digest = saved[4].Digest }, saved[4]);
            Assert.Equal(Camera(6), File.ReadAllBytes(Path.Combine(OriginalsFor(db), saved[4].Key)));
            File.Delete(path);
            if (cleanup)
            {
                Assert.Equal(Camera(), File.ReadAllBytes(blocked));
                await app.AssertEventPicturesAsync(source, 3);
                await app.ReopenAsync(_ => File.Delete(blocked));
            }
            else
            {
                Directory.Delete(blocked);
                await app.ReloadHistoryAsync();
                await app.AssertEventPicturesAsync(source, 3);
                await app.ReopenAsync();
            }
            await app.SelectOrchidAsync(5);
            await app.AssertEventPicturesAsync(source, 3);
            Assert.Equal(1, app.EventPhotoPickerRequests);
            Assert.Equal(saved, Rows(db));
            AssertNoDebris(db);
        });
}
