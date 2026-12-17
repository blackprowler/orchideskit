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
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "PRAGMA user_version;";
        var version = (long)command.ExecuteScalar()!;
        if (version is < 0 or > 5)
            throw new IOException($"Unsupported collection version: {version}.");

        if (version == 0)
        {
            // Both a fresh file and the original name-only collection have version zero.
            command.CommandText = """
                CREATE TABLE IF NOT EXISTS orchids (
                    id   INTEGER PRIMARY KEY,
                    name TEXT NOT NULL CHECK (length(trim(name)) > 0)
                );
                ALTER TABLE orchids ADD COLUMN notes TEXT NOT NULL DEFAULT '';
                PRAGMA user_version = 1;
                """;
            command.ExecuteNonQuery();
        }
        if (version < 2)
        {
            command.CommandText = """
                ALTER TABLE orchids ADD COLUMN seller TEXT NOT NULL DEFAULT '';
                PRAGMA user_version = 2;
                """;
            command.ExecuteNonQuery();
        }
        if (version < 3)
        {
            command.CommandText = """
                ALTER TABLE orchids ADD COLUMN purchase_price_cents INTEGER
                    CHECK (purchase_price_cents IS NULL OR
                           (typeof(purchase_price_cents) = 'integer' AND purchase_price_cents >= 0));
                PRAGMA user_version = 3;
                """;
            command.ExecuteNonQuery();
        }
        if (version < 4)
        {
            command.CommandText = """
                ALTER TABLE orchids ADD COLUMN acquisition_date TEXT;
                PRAGMA user_version = 4;
                """;
            command.ExecuteNonQuery();
        }
        if (version < 5)
        {
            command.CommandText = """
                ALTER TABLE orchids ADD COLUMN classification INTEGER NOT NULL DEFAULT 0
                    CHECK (classification IN (0, 1, 2));
                PRAGMA user_version = 5;
                """;
            command.ExecuteNonQuery();
        }
        transaction.Commit();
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

    public bool SaveNotes(long id, string notes)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE orchids SET notes = $notes WHERE id = $id;";
        command.Parameters.AddWithValue("$notes", notes);
        command.Parameters.AddWithValue("$id", id);
        return command.ExecuteNonQuery() == 1;
    }

    public string? SaveSeller(long id, string? seller)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE orchids SET seller = $seller WHERE id = $id RETURNING seller;";
        command.Parameters.AddWithValue("$seller", seller?.Trim() ?? "");
        command.Parameters.AddWithValue("$id", id);
        return (string?)command.ExecuteScalar();
    }

    public bool SavePurchasePrice(long id, long? cents)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE orchids SET purchase_price_cents = $cents WHERE id = $id;";
        command.Parameters.AddWithValue("$cents", (object?)cents ?? DBNull.Value);
        command.Parameters.AddWithValue("$id", id);
        return command.ExecuteNonQuery() == 1;
    }

    public bool SaveAcquisitionDate(long id, string? date)
    {
        if (!Orchid.IsValidAcquisitionDate(date, DateOnly.FromDateTime(DateTime.Today)))
            throw new ArgumentException("Expected a valid acquisition date no later than today.", nameof(date));

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE orchids SET acquisition_date = $date WHERE id = $id;";
        command.Parameters.AddWithValue("$date", (object?)date ?? DBNull.Value);
        command.Parameters.AddWithValue("$id", id);
        return command.ExecuteNonQuery() == 1;
    }

    public bool SaveClassification(long id, Classification classification)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE orchids SET classification = $classification WHERE id = $id;";
        command.Parameters.AddWithValue("$classification", (int)classification);
        command.Parameters.AddWithValue("$id", id);
        return command.ExecuteNonQuery() == 1;
    }

    public IReadOnlyList<Orchid> List()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, name, notes, seller, purchase_price_cents, acquisition_date, classification
            FROM orchids ORDER BY id DESC;
            """;
        using var reader = command.ExecuteReader();
        var orchids = new List<Orchid>();
        while (reader.Read())
            orchids.Add(new Orchid(reader.GetInt64(0), reader.GetString(1), reader.GetString(2),
                reader.GetString(3), reader.IsDBNull(4) ? null : reader.GetInt64(4),
                reader.IsDBNull(5) ? null : reader.GetString(5), (Classification)reader.GetInt32(6)));

        return orchids;
    }
}
