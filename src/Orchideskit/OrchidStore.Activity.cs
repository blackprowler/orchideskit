using System.Globalization;
using Microsoft.Data.Sqlite;

namespace Orchideskit;

public sealed partial class OrchidStore
{
    private const string ActivityQuery = """
        SELECT e.id, e.kind, e.event_date, e.note, e.fertilizer, e.recorded_at, e.session_id,
               e.removed_at, o.id, o.name
        FROM events e JOIN orchids o ON e.orchid_id = o.id
        """;
    private const string RecordedQuery = ActivityQuery + " WHERE e.removed_at IS NULL ORDER BY e.recorded_at DESC, e.id DESC;";
    private const string RemovedQuery = ActivityQuery + " WHERE e.removed_at IS NOT NULL ORDER BY e.removed_at DESC, e.id DESC;";
    private const string PreviewQuery = ActivityQuery + " WHERE e.id = $event AND e.orchid_id = $orchid;";

    internal ActivitySession[] Activity()
    {
        // GroupBy preserves first appearance. Unidentified events each stand alone.
        return ReadActivity(removed: false)
            .GroupBy(e => (e.SessionId, Individual: e.SessionId is null ? e.Event.EventId : null))
            .Select(group => new ActivitySession(group.ToArray()))
            .ToArray();
    }

    internal ActivityEntry[] RecentlyRemoved() => ReadActivity(removed: true);

    private ActivityEntry[] ReadActivity(bool removed)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        // Canonical UTC round-trip text sorts chronologically down to the last tick, NULL last.
        command.CommandText = removed ? RemovedQuery : RecordedQuery;
        using var reader = command.ExecuteReader();
        var entries = new List<ActivityEntry>();
        while (reader.Read())
            entries.Add(ReadActivityEntry(reader));
        return [.. entries];
    }

    private static ActivityEntry ReadActivityEntry(SqliteDataReader reader)
    {
        DateTime? Time(int index) => reader.IsDBNull(index) ? null : DateTime.ParseExact(reader.GetString(index),
            "O", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
        return new ActivityEntry(reader.GetInt64(8), reader.GetString(9), ReadEvent(reader))
        {
            RecordedUtc = Time(5),
            SessionId = reader.IsDBNull(6) ? null : reader.GetString(6),
            RemovedUtc = Time(7)
        };
    }

    internal (bool Saved, IReadOnlyList<(long Id, string Name)> Children) ChangeRemoval(ActivityEntry preview)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        // Reserve the writer before rechecking the preview, including its exact removal time.
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.Parameters.AddWithValue("$event", preview.Event.EventId!.Value);
        command.Parameters.AddWithValue("$orchid", preview.OrchidId);
        command.CommandText = PreviewQuery;
        using (var reader = command.ExecuteReader())
        {
            if (!reader.Read() || ReadActivityEntry(reader) != preview)
                return (false, []);
        }

        if (preview.RemovedUtc is null)
        {
            // Archived children protect the exact same division as active children.
            command.CommandText = "SELECT id, name FROM orchids WHERE division_id = $event ORDER BY id DESC;";
            using var reader = command.ExecuteReader();
            var children = new List<(long, string)>();
            while (reader.Read())
                children.Add((reader.GetInt64(0), reader.GetString(1)));
            if (children.Count > 0)
                return (false, children);
        }

        command.CommandText = "UPDATE events SET removed_at = $time WHERE id = $event AND orchid_id = $orchid;";
        command.Parameters.AddWithValue("$time", preview.RemovedUtc is null
            ? DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture) : DBNull.Value);
        if (command.ExecuteNonQuery() != 1)
            return (false, []);
        transaction.Commit();
        return (true, []);
    }
}
