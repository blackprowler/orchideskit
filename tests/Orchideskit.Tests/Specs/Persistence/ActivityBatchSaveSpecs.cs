using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;

namespace Orchideskit.Tests.Specs.Persistence;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class ActivityBatchSaveSpecs
{
    private static HistoryEntry Feeding => new(null, "Fertilizing", "2024-02", "After watering", "Grow");
    private const string Replacement = "Winter mix";

    [Fact]
    public Task FailureOnTheSecondUpdateRollsBackTheFirstAndTheRetainedPreviewCanBeRetriedOnce() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var plants = app.VisibleOrchids.ToArray();
            var before = await PreviewGroupAsync(app, plants);
            Sql(app.DatabasePath, """
                CREATE TRIGGER interrupt BEFORE UPDATE ON events
                WHEN (SELECT count(*) FROM writes) = 1
                BEGIN SELECT RAISE(ABORT, 'Second correction interrupted'); END;
                """);

            await app.ExpectBatchFailureAsync();
            app.AssertBatchTargets((plants[0], Feeding.Kind), (plants[1], Feeding.Kind));
            Assert.Contains(Replacement, app.BatchPreview);
            AssertUnchanged(app, before);

            Sql(app.DatabasePath, "DROP TRIGGER interrupt;");
            await app.ApplyCorrectionAsync(repeatDuringSave: true);
            await app.ReopenAsync();
            AssertCommittedOnce(app, before);
        }, "Vanda", "Vanda");

    [Fact]
    public Task ATargetLostAfterPreviewCannotSilentlyShrinkTheBatchOrRecreateTheMissingEvent() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var plants = app.VisibleOrchids.ToArray();
            var before = await PreviewGroupAsync(app, plants);
            Sql(app.DatabasePath, "DELETE FROM events WHERE id = (SELECT max(id) FROM events);");

            await app.ExpectBatchFailureAsync(missingTarget: true);
            app.AssertBatchTargets((plants[0], Feeding.Kind), (plants[1], Feeding.Kind));
            Assert.Contains(Replacement, app.BatchPreview);
            await app.CancelEventAsync();
            await app.ReopenAsync();
            AssertUnchanged(app, before[..1]);
            Assert.Empty(app.OpenStore().History(before[1].OrchidId));
        }, "Vanda", "Vanda");

    [Fact]
    public Task ReloadAfterTheCommittedBatchCannotWriteEitherCorrectionAgain() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var plants = app.VisibleOrchids.ToArray();
            var before = await PreviewGroupAsync(app, plants);
            var path = app.DatabasePath;
            var offline = path + ".saved";
            try
            {
                // Close happens after commit and before the first Activity read.
                await app.ApplyCorrectionAsync(onClosing: () =>
                {
                    File.Move(path, offline);
                    Directory.CreateDirectory(path);
                });
                app.AssertBatchSavedButRefreshFailed();
            }
            finally
            {
                if (File.Exists(offline))
                {
                    if (Directory.Exists(path))
                        Directory.Delete(path);
                    File.Move(offline, path);
                }
            }

            AssertCommittedOnce(app, before);
            await app.ReloadActivityAsync();
            app.ShowBatchMembers(0);
            foreach (var plant in plants)
                app.AssertMemberDetails(0, plant, Feeding with { Fertilizer = Replacement }, absent: Feeding.Fertilizer);
            await app.ReopenAsync();
            AssertCommittedOnce(app, before);
        }, "Vanda", "Vanda");

    private static async Task<Row[]> PreviewGroupAsync(CollectionAppDriver app, Orchid[] plants)
    {
        var recorded = new DateTime(2025, 6, 12, 14, 3, 28, DateTimeKind.Utc).AddTicks(1234567);
        SeedSession(app.DatabasePath, recorded, Feeding, plants);
        var before = ReadSessions(app.DatabasePath);
        Sql(app.DatabasePath, """
            CREATE TABLE writes (event_id INTEGER);
            CREATE TRIGGER count_writes AFTER UPDATE ON events
            BEGIN INSERT INTO writes VALUES (NEW.id); END;
            """);
        await app.OpenActivityAsync();
        app.BeginActivitySelection();
        app.CheckActivityGroup(0);
        app.EditCheckedEntries();
        app.EnterBatchValue("fertilizer", Replacement);
        app.PreviewBatch();
        app.AssertBatchTargets((plants[0], Feeding.Kind), (plants[1], Feeding.Kind));
        Assert.Contains(Replacement, app.BatchPreview);
        AssertUnchanged(app, before);
        return before;
    }

    private static void AssertUnchanged(CollectionAppDriver app, Row[] before)
    {
        Assert.Equal(0L, Sql(app.DatabasePath, "SELECT count(*) FROM writes;"));
        AssertEntries(app, before, Feeding);
    }

    private static void AssertCommittedOnce(CollectionAppDriver app, Row[] before)
    {
        Assert.Equal(2L, Sql(app.DatabasePath, "SELECT count(*) FROM writes;"));
        Assert.Equal(2L, Sql(app.DatabasePath, "SELECT count(DISTINCT event_id) FROM writes;"));
        AssertEntries(app, before, Feeding with { Fertilizer = Replacement });
    }

    private static void AssertEntries(CollectionAppDriver app, Row[] before, HistoryEntry expected)
    {
        Assert.Equal(before, ReadSessions(app.DatabasePath));
        var store = app.OpenStore();
        foreach (var row in before)
            Assert.Equal(expected with { EventId = row.EventId }, Assert.Single(store.History(row.OrchidId)));
    }
}
