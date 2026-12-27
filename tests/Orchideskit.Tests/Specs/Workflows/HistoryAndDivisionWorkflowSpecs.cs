using Microsoft.Data.Sqlite;
using Orchideskit.Tests.Harness;
using Xunit;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class HistoryAndDivisionWorkflowSpecs
{
    [Fact]
    public Task TimelineRecordsEventsReordersOnDateCorrectionAndIsolatesDuplicatePlants() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var newer = app.VisibleOrchids[0];
            var older = app.VisibleOrchids[1];
            await app.SelectOrchidAsync(older.Id);

            await app.AddTimelineEventAsync("Bloom", "2024-02", "Winter spike");
            await app.AddTimelineEventAsync("Fertilizing", "2024-06", "Half dose", fertilizer: "Orchid Grow");
            await app.AddTimelineEventAsync("General note", "", "New root tip");

            Assert.Equal(["Fertilizing", "Bloom", "General note"], app.TimelineEntries.Select(e => e.Kind));
            var feedingId = CollectionAppDriver.RequireValue(app.TimelineEntries[0].EventId);
            var originalRecordedAt = ReadRecordedAt(app.DatabasePath, feedingId);

            // Backdate the Fertilizing entry before the Bloom and change type to Repotting.
            await app.EditTimelineEventAsync(0, kind: "Repotting", date: "2023-11", note: "Fresh bark");

            Assert.Equal(["Bloom", "Repotting", "General note"], app.TimelineEntries.Select(e => e.Kind));
            Assert.Equal(originalRecordedAt, ReadRecordedAt(app.DatabasePath, feedingId));
            Assert.Equal("", app.TimelineEntries[1].Fertilizer);

            // Duplicate sibling must stay untouched.
            await app.SelectOrchidAsync(newer.Id);
            Assert.Empty(app.TimelineEntries);
            Assert.Empty(app.OpenStore().History(newer.Id));
        }, "Vanda Blue", "Vanda Blue");

    [Fact]
    public Task CommittedEventSaveWithFailedTimelineRefreshConfirmsOnceWithoutDuplicateWrite() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var plant = Assert.Single(app.VisibleOrchids);
            var store = app.OpenStore();
            store.SaveEvent(plant.Id, new(null, "Bloom", "2024", "Initial flower"));
            await app.ReopenAsync();
            await app.SelectOrchidAsync(plant.Id);

            var offline = false;
            try
            {
                await app.EditTimelineEventAsync(0, note: "Updated flower", beforeSubmit: dialog =>
                {
                    dialog.Closing += (_, _) =>
                    {
                        File.Move(app.DatabasePath, app.DatabasePath + ".saved");
                        Directory.CreateDirectory(app.DatabasePath);
                        offline = true;
                    };
                });

                Assert.Empty(app.TimelineEntries);
                Assert.Contains($"#{plant.Id}", app.TimelineMessage ?? "");
                Assert.Contains("History", app.TimelineMessage ?? "");
            }
            finally
            {
                if (offline)
                {
                    Directory.Delete(app.DatabasePath);
                    File.Move(app.DatabasePath + ".saved", app.DatabasePath);
                }
            }

            var persisted = Assert.Single(app.OpenStore().History(plant.Id));
            Assert.Equal("Updated flower", persisted.Note);
        }, "Vanda Blue");

    private static string ReadRecordedAt(string databasePath, long eventId)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Pooling = false
        }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT recorded_at FROM events WHERE id = $id;";
        command.Parameters.AddWithValue("$id", eventId);
        return Assert.IsType<string>(command.ExecuteScalar());
    }
}
