using System.Diagnostics;
using Microsoft.Data.Sqlite;
using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;

namespace Orchideskit.Tests.Specs.Performance;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class CollectionScaleSpecs : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("orchideskit-scale-");
    private string DatabasePath => Path.Combine(_directory.FullName, "collection.db");

    [Theory]
    [InlineData(720, 600)]
    [InlineData(1280, 800)]
    public Task KeyboardReachesActivityAndTheLastGroupAndReturnsToTheSameOrchidWithoutTabbingThroughRows(
        int width, int height) =>
        CollectionAppDriver.RunWithSetupAsync(path =>
        {
            var store = new OrchidStore(path);
            SeedLargeCollection(path, orchidCount: 130, heavyEventCount: 100, remainingEventCount: 2400);
            // Put the expandable group beyond 2,500 individual records.
            SeedSession(path, new DateTime(2023, 12, 19, 15, 0, 0, DateTimeKind.Utc),
                new(null, "Division", "2023", "Split"), store.List().Take(2).ToArray());
        }, async app =>
        {
            var plants = app.VisibleOrchids;
            Assert.Equal(117, plants.Count);
            var last = plants[^1];
            await app.GoToLastOrchidByKeyboardAsync();
            Assert.Equal(100, app.TimelineEntries.Count);
            await app.OpenActivityAsync(byKeyboard: true);
            Assert.Equal(2501, app.ActivityCount);
            app.GoToLastActivityGroupByKeyboard();
            app.AssertCollapsedGroup(2500, "Division", 2);
            app.ToggleFocusedActivityGroup();
            app.AssertActivityMembers(2500, plants[0], plants[1]);
            app.ToggleFocusedActivityGroup();
            app.AssertCollapsedGroup(2500, "Division", 2);
            await app.ReturnToOrchidByKeyboardAsync(last);
            Assert.Equal(100, app.TimelineEntries.Count);
        }, new(width, height));

    [Fact]
    public void StoreQueriesBackupAndRecoveryScaleCleanlyFor500OrchidsAnd5000Events()
    {
        var store = new OrchidStore(DatabasePath);
        SeedLargeCollection(DatabasePath, orchidCount: 500, heavyEventCount: 200, remainingEventCount: 4800);

        var listWatch = Stopwatch.StartNew();
        var all = store.ListAll();
        listWatch.Stop();
        Assert.Equal(500, all.Count);
        Assert.Equal(450, store.List().Count);
        Assert.True(listWatch.ElapsedMilliseconds < 1500, $"ListAll took {listWatch.ElapsedMilliseconds} ms.");

        var historyWatch = Stopwatch.StartNew();
        var heavyHistory = store.History(1);
        historyWatch.Stop();
        Assert.Equal(200, heavyHistory.Count);
        Assert.True(historyWatch.ElapsedMilliseconds < 500, $"History(200) took {historyWatch.ElapsedMilliseconds} ms.");

        var backupPath = Path.Combine(_directory.FullName, "large-backup.db");
        var backupWatch = Stopwatch.StartNew();
        store.Backup(backupPath);
        backupWatch.Stop();
        Assert.True(backupWatch.ElapsedMilliseconds < 4000, $"Backup took {backupWatch.ElapsedMilliseconds} ms.");

        var targetPath = Path.Combine(_directory.FullName, "recovered.db");
        var targetStore = new OrchidStore(targetPath);
        var recoverWatch = Stopwatch.StartNew();
        var (recovered, _) = targetStore.Recover(backupPath);
        recoverWatch.Stop();
        Assert.Equal(500, recovered.Count);
        Assert.Equal(200, targetStore.History(1).Count);
        Assert.True(recoverWatch.ElapsedMilliseconds < 5000, $"Recover took {recoverWatch.ElapsedMilliseconds} ms.");
    }

    internal static void SeedLargeCollection(string databasePath, int orchidCount, int heavyEventCount, int remainingEventCount)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Pooling = false
        }.ToString());
        connection.Open();
        using var transaction = connection.BeginTransaction();
        InsertOrchids(connection, transaction, orchidCount);
        InsertEvents(connection, transaction, heavyEventCount, remainingEventCount, orchidCount);
        transaction.Commit();
    }

    private static void InsertOrchids(SqliteConnection connection, SqliteTransaction transaction, int orchidCount)
    {
        using var insertOrchid = connection.CreateCommand();
        insertOrchid.Transaction = transaction;
        insertOrchid.CommandText = "INSERT INTO orchids (id, name, seller) VALUES ($id, $name, $seller);";
        var idParam = insertOrchid.Parameters.Add("$id", SqliteType.Integer);
        var nameParam = insertOrchid.Parameters.Add("$name", SqliteType.Text);
        var sellerParam = insertOrchid.Parameters.Add("$seller", SqliteType.Text);

        using var insertArchive = connection.CreateCommand();
        insertArchive.Transaction = transaction;
        insertArchive.CommandText = "INSERT INTO archives (orchid_id, reason, event_date, note, recorded_on) VALUES ($id, 'Sold', '2024-06', 'Sale', '2024-06-15');";
        var archiveId = insertArchive.Parameters.Add("$id", SqliteType.Integer);

        for (var i = 1; i <= orchidCount; i++)
        {
            idParam.Value = i;
            nameParam.Value = i % 5 == 0 ? "Vanda Blue" : $"Orchid {i}";
            sellerParam.Value = $"Nursery {i % 12}";
            insertOrchid.ExecuteNonQuery();
            if (i % 10 == 0)
            {
                archiveId.Value = i;
                insertArchive.ExecuteNonQuery();
            }
        }
    }

    private static void InsertEvents(SqliteConnection connection, SqliteTransaction transaction,
        int heavyEventCount, int remainingEventCount, int orchidCount)
    {
        using var insertEvent = connection.CreateCommand();
        insertEvent.Transaction = transaction;
        insertEvent.CommandText = "INSERT INTO events (orchid_id, kind, event_date, note, fertilizer, recorded_at) VALUES ($orchid, $kind, $date, $note, $fert, '2024-05-01T12:00:00.0000000Z');";
        var orchidParam = insertEvent.Parameters.Add("$orchid", SqliteType.Integer);
        var kindParam = insertEvent.Parameters.Add("$kind", SqliteType.Text);
        var dateParam = insertEvent.Parameters.Add("$date", SqliteType.Text);
        var noteParam = insertEvent.Parameters.Add("$note", SqliteType.Text);
        var fertParam = insertEvent.Parameters.Add("$fert", SqliteType.Text);

        for (var i = 1; i <= heavyEventCount; i++)
        {
            orchidParam.Value = 1;
            kindParam.Value = "Bloom";
            dateParam.Value = "2024";
            noteParam.Value = $"Heavy spike {i}";
            fertParam.Value = "";
            insertEvent.ExecuteNonQuery();
        }
        for (var i = 0; i < remainingEventCount; i++)
        {
            orchidParam.Value = (i % (orchidCount - 1)) + 2;
            kindParam.Value = "Fertilizing";
            dateParam.Value = "2024-05";
            noteParam.Value = $"Batch {i}";
            fertParam.Value = "Orchid Grow";
            insertEvent.ExecuteNonQuery();
        }
    }

    public void Dispose() => _directory.Delete(recursive: true);
}
