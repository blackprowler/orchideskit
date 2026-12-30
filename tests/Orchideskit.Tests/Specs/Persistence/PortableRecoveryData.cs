using System.Formats.Tar;
using System.IO.Compression;
using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableBackupData;

namespace Orchideskit.Tests.Specs.Persistence;

internal static class PortableRecoveryData
{
    internal static string RecoveryFolder(string database) =>
        Path.Combine(Path.GetDirectoryName(database)!, "Recovery backups");

    internal static string OriginalsFor(string database) => Path.Combine(database + ".files", "Photos", "Originals");

    internal static string PreviewsFor(string database) => Path.Combine(database + ".files", "Photos", "Optimized");

    // The source computer and all its downloads, originals and previews are gone before recovery.
    internal static (string Path, RecoveryDiary Expected) Incoming(string database, bool includePhotos = true)
    {
        using var source = new PhotoFileData();
        AddPictures(source);
        Assert.True(source.Store.Rename(5, "Léa"));
        Assert.True(source.Store.Rename(17, "Léa"));
        var second = source.Download("another/roots.png", Camera(3));
        Sql(source.Database, "UPDATE sqlite_sequence SET seq = 18 WHERE name = 'photos';");
        source.Store.Import(5, 40, [(second, null, "Later in the same bloom")]);
        // The two computers reused photo IDs 1 and 2 for opposite originals and main choices.
        Sql(source.Database, """
            UPDATE photos SET id = 8 WHERE id = 1;
            UPDATE photos SET id = 1 WHERE id = 2;
            UPDATE photos SET id = 2 WHERE id = 8;
            UPDATE photos SET crop_x = 0, crop_y = 0, crop_width = 64, crop_height = 48 WHERE main_for = 5;
            UPDATE photos SET quarter_turns = 2 WHERE event_id = 41;
            """);
        var path = Destination(database);
        var expected = new RecoveryDiary(source.Database);
        source.Store.SavePortable(path, includePhotos);
        new DiarySnapshot(source.Database).AssertPackage(path, includePhotos);
        return (path, expected);
    }

    internal static void RemoveOriginal(string path)
    {
        using var zip = ZipFile.Open(path, ZipArchiveMode.Update);
        zip.Entries.Last(e => e.FullName.StartsWith("originals/", StringComparison.Ordinal)).Delete();
    }

    internal static string AddLink(string folder, string file)
    {
        const string name = "second-name";
        using var archive = new MemoryStream();
        using (var writer = new TarWriter(archive, leaveOpen: true))
            writer.WriteEntry(new PaxTarEntry(TarEntryType.HardLink, name)
            {
                LinkName = Path.GetRelativePath(folder, file).Replace('\\', '/')
            });
        archive.Position = 0;
        TarFile.ExtractToDirectory(archive, folder, overwriteFiles: false);
        var link = Path.Combine(folder, name);
        Assert.Equal(File.ReadAllBytes(file), File.ReadAllBytes(link));
        return link;
    }

    internal static (string Name, string Digest)[] ManagedFiles(string database)
    {
        var root = database + ".files";
        return Files(root).Order(StringComparer.Ordinal)
            .Select(file => (Path.GetRelativePath(root, file), Digest(File.ReadAllBytes(file)))).ToArray();
    }

    internal static void AssertNoDebris(string database, params string[] unrelated)
    {
        var keys = RecoveryDiary.Keys(database);
        var originals = keys.Select(key => Path.Combine(OriginalsFor(database), key));
        var previews = keys.Select(key => Path.Combine(PreviewsFor(database), key + ".jpg"));
        Assert.Equal(originals.Concat(previews).Concat(unrelated).Order(StringComparer.Ordinal),
            Files(database + ".files").Order(StringComparer.Ordinal));
    }
}

// Identity, album membership, edits and bytes survive. The storage keys must be fresh.
internal sealed class RecoveryDiary
{
    private readonly string _archives;
    private readonly StoredEvent[] _events;
    private readonly string _photos;
    private readonly Dictionary<long, byte[]> _originals = [];
    internal IReadOnlyList<Orchid> Plants { get; }
    internal string[] SourceKeys { get; }

    internal RecoveryDiary(string database)
    {
        var store = new OrchidStore(database);
        Plants = store.ListAll();
        _archives = Archives(database);
        _events = ReadEvents(database);
        _photos = Photos(database);
        var rows = Pictures(database);
        SourceKeys = rows.Select(row => row.Key).ToArray();
        foreach (var (id, key) in rows)
            _originals.Add(id, File.ReadAllBytes(Path.Combine(PortableRecoveryData.OriginalsFor(database), key)));
    }

    private static string Archives(string path) => Assert.IsType<string>(Sql(path, """
        SELECT json_group_array(json_array(id, orchid_id, reason, event_date, note, recorded_on, restored_on)
            ORDER BY id) FROM archives;
        """));

    private static string Photos(string path) => Assert.IsType<string>(Sql(path, """
        SELECT json_group_array(json_array(id, orchid_id, event_id, profile_date, caption, main_for, hex(sha256),
            crop_x, crop_y, crop_width, crop_height, quarter_turns) ORDER BY id) FROM photos;
        """));

    private static (long Id, string Key)[] Pictures(string database)
    {
        using var connection = Connection(database);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, hex(file_key) FROM photos ORDER BY id;";
        using var reader = command.ExecuteReader();
        var rows = new List<(long, string)>();
        while (reader.Read())
            rows.Add((reader.GetInt64(0), reader.GetString(1)));
        return [.. rows];
    }

    internal static string[] Keys(string database) => Pictures(database).Select(row => row.Key).ToArray();

    internal void AssertPreservedForRepair(string database)
    {
        Assert.True(File.Exists(database));
        AssertRecords(database, includePhotos: true);
        Assert.Equal(SourceKeys, Keys(database));
    }

    private void AssertRecords(string database, bool includePhotos)
    {
        Assert.Equal(Plants, new OrchidStore(database).ListAll());
        Assert.Equal(_archives, Archives(database));
        Assert.Equal(_events, ReadEvents(database));
        Assert.Equal("ok", Sql(database, "PRAGMA integrity_check;"));
        Assert.Null(Sql(database, "PRAGMA foreign_key_check;"));
        Assert.Equal(includePhotos ? _photos : "[]", Photos(database));
    }

    internal void AssertRecovered(string database, bool includePhotos = true)
    {
        AssertRecords(database, includePhotos);
        var reopened = new OrchidStore(database);
        var rows = Pictures(database);
        Assert.Equal(includePhotos ? _originals.Count : 0, rows.Length);
        Assert.Distinct(rows.Select(row => row.Key));
        foreach (var (id, key) in rows)
        {
            Assert.DoesNotContain(key, SourceKeys);
            Assert.Equal(32, key.Length);
            var original = reopened.Original(id);
            Assert.Equal(Path.Combine(PortableRecoveryData.OriginalsFor(database), key), original);
            Assert.Equal(_originals[id], File.ReadAllBytes(original));
            var preview = reopened.Preview(id);
            Assert.Equal(PortableRecoveryData.PreviewsFor(database), Path.GetDirectoryName(preview));
            Assert.True(File.Exists(preview));
        }
    }
}
