using System.Security.Cryptography;
using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;

namespace Orchideskit.Tests.Specs.Persistence;

internal sealed class PhotoFileData : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("orchideskit-photos-");
    internal string Folder => _folder.FullName;
    internal string Database => Path.Combine(Folder, "collection.db");
    internal string Root => Database + ".files";
    internal string Originals => Path.Combine(Root, "Photos", "Originals");
    internal string Optimized => Path.Combine(Root, "Photos", "Optimized");
    internal string Backup => Path.Combine(Folder, "earlier.db");
    internal OrchidStore Store { get; }

    internal PhotoFileData()
    {
        Store = new OrchidStore(Database);
        Sql(Database, """
            INSERT INTO orchids (id, name, notes) VALUES (5, 'Vanda', 'Blue'), (17, 'Vanda', 'White');
            INSERT INTO events (id, orchid_id, kind, event_date, note, fertilizer) VALUES
                (40, 5, 'Bloom', '2022-05', 'Bud', ''),
                (41, 5, 'Bloom', '2022-05', 'Bud', ''),
                (42, 17, 'Bloom', '2022-05', 'Bud', ''),
                (43, 5, 'Bloom', NULL, 'White', ''),
                (44, 5, 'Bloom', '2021', 'Pink', '');
            """);
    }

    internal string Download(string name, byte[] bytes)
    {
        var path = Path.Combine(Folder, "Downloads", name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    internal sealed record Row(long Id, long Orchid, long? Event, string? Date, string Caption, long? Main,
        string Key, string Digest);

    internal Row[] Rows() => Rows(Database);

    internal static Row[] Rows(string database)
    {
        using var connection = Connection(database);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, orchid_id, event_id, profile_date, caption, main_for, hex(file_key), hex(sha256)
            FROM photos ORDER BY id;
            """;
        using var reader = command.ExecuteReader();
        var rows = new List<Row>();
        while (reader.Read())
        {
            rows.Add(new(reader.GetInt64(0), reader.GetInt64(1), reader.IsDBNull(2) ? null : reader.GetInt64(2),
                reader.IsDBNull(3) ? null : reader.GetString(3), reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetInt64(5), reader.GetString(6), reader.GetString(7)));
        }
        return [.. rows];
    }

    internal void AssertCopies(OrchidStore store, Row row, byte[] bytes)
    {
        var original = store.Original(row.Id);
        var preview = store.Preview(row.Id);
        Assert.Equal(Originals, Path.GetDirectoryName(original));
        Assert.Equal(Optimized, Path.GetDirectoryName(preview));
        Assert.Equal(bytes, File.ReadAllBytes(original));
        Assert.Equal(Convert.ToHexString(SHA256.HashData(bytes)), row.Digest);
        Assert.Equal(32, row.Key.Length);
        PhotoFileImages.AssertPicture(preview);
    }

    internal static string[] Files(string directory) => Directory.Exists(directory)
        ? Directory.GetFiles(directory, "*", SearchOption.AllDirectories)
        : [];

    internal static void AssertRetry(IOException error) =>
        Assert.True(error.Message.Contains("try again", StringComparison.OrdinalIgnoreCase) ||
            error.Message.Contains("retry", StringComparison.OrdinalIgnoreCase), error.Message);

    public void Dispose() => _folder.Delete(recursive: true);
}
