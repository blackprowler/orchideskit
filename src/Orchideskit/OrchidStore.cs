using Microsoft.Data.Sqlite;

namespace Orchideskit;

public sealed class OrchidStore
{
    private readonly string _connectionString;

    public OrchidStore(string databasePath)
    {
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Pooling = false
        }.ToString();

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS orchids (
                id   INTEGER PRIMARY KEY,
                name TEXT NOT NULL CHECK (length(trim(name)) > 0)
            );
            """;
        command.ExecuteNonQuery();
    }

    public Orchid Add(string? name)
    {
        var normalized = Orchid.NormalizeName(name);
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO orchids (name) VALUES ($name) RETURNING id;";
        command.Parameters.AddWithValue("$name", normalized);
        return new Orchid((long)command.ExecuteScalar()!, normalized);
    }

    public bool Rename(long id, string? name)
    {
        var normalized = Orchid.NormalizeName(name);
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE orchids SET name = $name WHERE id = $id;";
        command.Parameters.AddWithValue("$name", normalized);
        command.Parameters.AddWithValue("$id", id);
        return command.ExecuteNonQuery() == 1;
    }

    public IReadOnlyList<Orchid> List()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, name FROM orchids ORDER BY id DESC;";
        using var reader = command.ExecuteReader();
        var orchids = new List<Orchid>();
        while (reader.Read())
            orchids.Add(new Orchid(reader.GetInt64(0), reader.GetString(1)));

        return orchids;
    }
}
