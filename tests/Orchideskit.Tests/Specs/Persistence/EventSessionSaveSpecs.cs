using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;

namespace Orchideskit.Tests.Specs.Persistence;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class EventSessionSaveSpecs
{
    private static HistoryEntry Feeding => new(null, "Fertilizing", "2024-02", "Half dose", "Grow");

    [Fact]
    public Task FailureOnTheSecondInsertRollsBackTheFirstAndTheSameDraftCanBeRetried() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var plants = app.VisibleOrchids.ToArray();
            var existing = new HistoryEntry(null, "Bloom", null, "Before");
            var id = app.OpenStore().SaveEvent(plants[0].Id, existing);
            StartFeeding(app, plants);
            Sql(app.DatabasePath, """
                CREATE TRIGGER stop_second BEFORE INSERT ON events
                WHEN (SELECT count(*) FROM events WHERE kind = 'Fertilizing') = 1
                BEGIN SELECT RAISE(ABORT, 'Second recipient failed'); END;
                """);

            Assert.Contains("try again", await app.AttemptRejectedSessionAsync(3), StringComparison.OrdinalIgnoreCase);
            app.AssertSessionDraft(Feeding);
            app.AssertRecipients(plants);
            var unchanged = app.OpenStore();
            Assert.Equal(plants, unchanged.ListAll());
            Assert.Equal(existing with { EventId = id }, Assert.Single(unchanged.History(plants[0].Id)));
            Assert.Empty(unchanged.History(plants[1].Id));
            Assert.Empty(unchanged.History(plants[2].Id));

            Sql(app.DatabasePath, "DROP TRIGGER stop_second;");
            await app.SaveSessionAsync(3);
            app.AssertSavedRecipients("Fertilizing", plants);
            await app.ReopenAsync();
            var reopened = app.OpenStore();
            var rows = ReadSessions(app.DatabasePath);
            Assert.Equal(4, rows.Length);
            Assert.Equal(id, rows[0].EventId);
            AssertSession(rows[1..], plants.Select(p => p.Id).ToArray());
            Assert.NotEqual(rows[0].SessionId, rows[1].SessionId);
            Assert.Contains(existing with { EventId = id }, reopened.History(plants[0].Id));
            Assert.All(plants, plant =>
            {
                var saved = Assert.Single(reopened.History(plant.Id), entry => entry.Kind == "Fertilizing");
                Assert.Equal(Feeding, saved with { EventId = null });
            });
        }, "Vanda", "Alba", "Snow");

    [Fact]
    public Task MissingRecipientCannotSilentlyTurnTheSaveIntoASmallerSession() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var plants = app.VisibleOrchids.ToArray();
            StartFeeding(app, plants);
            Sql(app.DatabasePath, "DELETE FROM orchids WHERE name = 'Alba';");
            var message = await app.AttemptRejectedSessionAsync(3);
            Assert.False(string.IsNullOrWhiteSpace(message));
            app.AssertRecipients(plants);
            app.AssertSessionDraft(Feeding);
            Assert.Equal(0L, Sql(app.DatabasePath, "SELECT count(*) FROM events;"));
            await app.CancelEventAsync();
            app.AssertSelectionReview(plants);
        }, "Vanda", "Alba", "Snow");

    [Fact]
    public Task ASecondSubmitAndCloseDuringTheWriteCannotDuplicateOrAbandonTheSave() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var plants = app.VisibleOrchids.ToArray();
            StartFeeding(app, plants);
            Task saving;
            using (var writer = Connection(app.DatabasePath))
            {
                writer.Open();
                using var transaction = writer.BeginTransaction();
                saving = app.SaveSessionAsync(2);
                app.RepeatSaveWhilePending(2);
                transaction.Rollback();
            }
            await saving;
            app.AssertSavedRecipients("Fertilizing", plants);
            await app.ReopenAsync();
            AssertSession(ReadSessions(app.DatabasePath), plants[0].Id, plants[1].Id);
        }, "Vanda", "Alba");

    [Fact]
    public Task AfterCommitAFailedRefreshStillConfirmsEveryRecipientAndReloadOnlyReads() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var plants = app.VisibleOrchids.ToArray();
            StartFeeding(app, plants);
            var offline = app.DatabasePath + ".offline";
            try
            {
                // The editor closes after commit, before the workspace can read History.
                await app.SaveSessionAsync(2, onClosing: () =>
                {
                    File.Move(app.DatabasePath, offline);
                    Directory.CreateDirectory(app.DatabasePath);
                });
                app.AssertSavedRecipients("Fertilizing", plants);
                Assert.Empty(app.TimelineEntries);
                Assert.Contains("Reload History", app.TimelineMessage);
            }
            finally
            {
                if (File.Exists(offline))
                {
                    Directory.Delete(app.DatabasePath);
                    File.Move(offline, app.DatabasePath);
                }
            }

            var committed = ReadSessions(app.DatabasePath);
            AssertSession(committed, plants[0].Id, plants[1].Id);
            await app.ReloadHistoryAsync();
            var plant = CollectionAppDriver.Require(app.SelectedOrchid);
            var entry = Assert.Single(app.TimelineEntries);
            Assert.Equal(Feeding, entry with { EventId = null });
            Assert.Equal(Assert.Single(committed, row => row.OrchidId == plant.Id).EventId, entry.EventId);
            await app.ReopenAsync();
            Assert.Equal(committed, ReadSessions(app.DatabasePath));
            var store = app.OpenStore();
            Assert.All(plants, p => Assert.Equal(Feeding, Assert.Single(store.History(p.Id)) with { EventId = null }));
        }, "Vanda Blue", "Vanda Blue");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task IdenticalSavesKeepSeparateMembersAndTimesThroughRecoveryEvenAfterACorrection(bool correctOne) =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var plants = app.VisibleOrchids.ToArray();
            var ids = plants.Select(p => p.Id).ToArray();
            StartFeeding(app, plants);
            var before = DateTime.UtcNow;
            await app.SaveSessionAsync(2);
            var first = ReadSessions(app.DatabasePath);
            var recorded = AssertSession(first, ids);
            Assert.InRange(recorded, before, DateTime.UtcNow);

            await app.ReopenAsync();
            StartFeeding(app, plants);
            var later = DateTime.UtcNow;
            await app.SaveSessionAsync(2);
            var both = ReadSessions(app.DatabasePath);
            Assert.Equal(first, both[..2]);
            Assert.InRange(AssertSession(both[2..], ids), later, DateTime.UtcNow);
            Assert.NotEqual(both[0].SessionId, both[2].SessionId);
            Assert.Distinct(both.Select(row => row.EventId));
            var store = app.OpenStore();
            foreach (var row in both)
                Assert.Contains(Feeding with { EventId = row.EventId }, store.History(row.OrchidId));

            var amended = new HistoryEntry(first[0].EventId, "Bloom", "2021", "Corrected");
            if (correctOne)
                Assert.Equal(amended.EventId, store.SaveEvent(first[0].OrchidId, amended));
            Assert.Equal(both, ReadSessions(app.DatabasePath));
            var backup = Path.Combine(app.DataDirectory, "sessions.db");
            store.Backup(backup);
            Assert.Equal(both, ReadSessions(backup));
            var bytes = File.ReadAllBytes(backup);
            var extra = store.SaveEvent(plants[0].Id, new(null, "Repotting", null, "After backup"));
            var beforeReplace = ReadSessions(app.DatabasePath);
            Assert.NotNull(extra);
            Assert.Equal(extra, beforeReplace[^1].EventId);

            var (_, safety) = store.Recover(backup, replace: true);
            Assert.NotNull(safety);
            Assert.Equal(beforeReplace, ReadSessions(PortableBackupDriver.ExtractDatabase(safety)));
            Assert.Equal(bytes, File.ReadAllBytes(backup));
            await app.ReopenAsync();
            Assert.Equal(both, ReadSessions(app.DatabasePath));
            var restored = app.OpenStore();
            Assert.Equal(plants, restored.ListAll());
            foreach (var row in both)
            {
                var expected = correctOne && row.EventId == amended.EventId ? amended : Feeding with { EventId = row.EventId };
                Assert.Contains(expected, restored.History(row.OrchidId));
            }
        }, "Vanda Blue", "Vanda Blue");

    private static void StartFeeding(CollectionAppDriver app, Orchid[] plants)
    {
        app.BeginOrchidSelection();
        foreach (var plant in plants)
            app.ClickChoice(plant);
        app.AssertSelectionReview(plants);
        app.OpenSelectionEvent(plants.Length);
        app.AssertRecipients(plants);
        app.FillSession(Feeding);
    }
}
