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

    internal (bool Saved, IReadOnlyList<(long Id, string Name)> Children) ChangeRemoval(ActivityEntry[] targets)
    {
        if (targets.Length == 0 || targets.Any(t => t.Event.EventId is null) ||
            targets.DistinctBy(t => t.Event.EventId).Count() != targets.Length)
            return (false, []);

        var restoring = targets[0].RemovedUtc.HasValue;
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        // Reserve the writer until every preview and link has been checked and every update has succeeded.
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        var eventId = command.Parameters.Add("$event", SqliteType.Integer);
        var orchidId = command.Parameters.Add("$orchid", SqliteType.Integer);
        command.CommandText = PreviewQuery;
        foreach (var target in targets)
        {
            eventId.Value = target.Event.EventId!.Value;
            orchidId.Value = target.OrchidId;
            using var reader = command.ExecuteReader();
            if (target.RemovedUtc.HasValue != restoring || !reader.Read() || ReadActivityEntry(reader) != target)
                return (false, []);
        }

        if (!restoring)
        {
            var children = LinkedChildren(command, targets);
            if (children.Count > 0)
                return (false, children);
        }

        command.CommandText = "UPDATE events SET removed_at = $time WHERE id = $event AND orchid_id = $orchid;";
        command.Parameters.AddWithValue("$time", restoring
            ? DBNull.Value : DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        foreach (var target in targets)
        {
            eventId.Value = target.Event.EventId!.Value;
            orchidId.Value = target.OrchidId;
            if (command.ExecuteNonQuery() != 1)
                return (false, []);
        }
        transaction.Commit();
        return (true, []);
    }

    private static List<(long Id, string Name)> LinkedChildren(SqliteCommand command, ActivityEntry[] targets)
    {
        // Archived children protect their division too. Return every link so the selection can be adjusted once.
        var children = new List<(long, string)>();
        command.CommandText = "SELECT id, name FROM orchids WHERE division_id = $event ORDER BY id DESC;";
        foreach (var target in targets)
        {
            command.Parameters["$event"].Value = target.Event.EventId!.Value;
            using var reader = command.ExecuteReader();
            while (reader.Read())
                children.Add((reader.GetInt64(0), reader.GetString(1)));
        }
        return children;
    }
}
