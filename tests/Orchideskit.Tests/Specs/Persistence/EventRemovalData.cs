using System.Globalization;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;

namespace Orchideskit.Tests.Specs.Persistence;

internal static class EventRemovalData
{
    internal sealed record StoredEvent(long OrchidId, HistoryEntry Entry, string? RecordedAt, string? SessionId,
        string? RemovedAt);

    internal static StoredEvent[] ReadEvents(string path)
    {
        using var connection = Connection(path);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT orchid_id, id, kind, event_date, note, fertilizer, recorded_at, session_id, removed_at
            FROM events ORDER BY id;
            """;
        using var reader = command.ExecuteReader();
        string? Optional(int index) => reader.IsDBNull(index) ? null : reader.GetString(index);
        var rows = new List<StoredEvent>();
        while (reader.Read())
        {
            var entry = new HistoryEntry(reader.GetInt64(1), reader.GetString(2), Optional(3),
                reader.GetString(4), reader.GetString(5));
            rows.Add(new(reader.GetInt64(0), entry, Optional(6), Optional(7), Optional(8)));
        }
        return [.. rows];
    }

    internal static void AssertRemovalTime(string? removedAt, DateTime before, DateTime after)
    {
        Assert.NotNull(removedAt);
        var instant = DateTime.ParseExact(removedAt, "O", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
        Assert.Equal(DateTimeKind.Utc, instant.Kind);
        Assert.InRange(instant, before, after);
    }
}
