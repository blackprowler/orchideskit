using System.Globalization;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Orchideskit.Tests.Specs.Persistence;

internal static class EventSessionData
{
    internal sealed record Row(long EventId, long OrchidId, string? SessionId, string? RecordedAt);

    internal static SqliteConnection Connection(string path) => new(new SqliteConnectionStringBuilder
    {
        DataSource = path,
        Pooling = false
    }.ToString());

    internal static object? Sql(string path, string sql)
    {
        using var connection = Connection(path);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }

    internal static void SeedSession(string path, DateTime recordedUtc, HistoryEntry entry, params Orchid[] plants)
    {
        Assert.Equal(DateTimeKind.Utc, recordedUtc.Kind);
        using var connection = Connection(path);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO events (orchid_id, kind, event_date, note, fertilizer, recorded_at, session_id)
            VALUES ($plant, $kind, $date, $note, $fertilizer, $time, $session);
            """;
        command.Parameters.AddWithValue("$kind", entry.Kind);
        command.Parameters.AddWithValue("$date", (object?)entry.Date ?? DBNull.Value);
        command.Parameters.AddWithValue("$note", entry.Note);
        command.Parameters.AddWithValue("$fertilizer", entry.Fertilizer);
        command.Parameters.AddWithValue("$time", recordedUtc.ToString("O", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$session", Guid.NewGuid().ToString("N"));
        var recipient = command.Parameters.Add("$plant", SqliteType.Integer);
        foreach (var plant in plants)
        {
            recipient.Value = plant.Id;
            Assert.Equal(1, command.ExecuteNonQuery());
        }
    }

    internal static Row[] ReadSessions(string path)
    {
        using var connection = Connection(path);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, orchid_id, session_id, recorded_at FROM events ORDER BY id;";
        using var reader = command.ExecuteReader();
        var rows = new List<Row>();
        while (reader.Read())
            rows.Add(new(reader.GetInt64(0), reader.GetInt64(1),
                reader.IsDBNull(2) ? null : reader.GetString(2), reader.IsDBNull(3) ? null : reader.GetString(3)));
        return [.. rows];
    }

    internal static DateTime AssertSession(Row[] rows, params long[] expectedPlants)
    {
        Assert.Equal(expectedPlants.Order(), rows.Select(row => row.OrchidId).Order());
        Assert.Distinct(rows.Select(row => row.EventId));
        var session = Assert.Single(rows.Select(row => row.SessionId).Distinct());
        Assert.True(Guid.TryParseExact(session, "N", out var id));
        Assert.NotEqual(Guid.Empty, id);
        Assert.Equal(id.ToString("N"), session);
        var recorded = Assert.Single(rows.Select(row => row.RecordedAt).Distinct());
        Assert.NotNull(recorded);
        var instant = DateTime.ParseExact(recorded, "O", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
        Assert.Equal(DateTimeKind.Utc, instant.Kind);
        return instant;
    }
}
