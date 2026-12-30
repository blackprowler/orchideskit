using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Orchideskit.Tests.Harness;
using SkiaSharp;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableBackupData;

namespace Orchideskit.Tests.Specs.Persistence;

internal static class PortableBackupData
{
    internal const string PrivateCaption = "Only in the album – roots behind the pot";
    internal const string Manifest = "manifest.json";
    internal const string DatabaseEntry = "collection.db";
    internal const int ManifestLimit = 16 * 1024 * 1024;

    internal static string Digest(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    internal static string Destination(string database)
    {
        var folder = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(database)!, "Copies"));
        return Path.Combine(folder.FullName, "Léa’s diary.zip");
    }

    internal static byte[] PreviousBackup(string destination)
    {
        var saved = new OrchidStore(destination).Add("Previous collection");
        Assert.Equal(saved, Assert.Single(new OrchidStore(destination).ListAll()));
        return File.ReadAllBytes(destination);
    }

    internal static void AddPictures(PhotoFileData diary)
    {
        var jpeg = diary.Download("first.jpg", Camera(6));
        var png = diary.Download("roots.png", Picture());
        var webp = diary.Download("flower.webp", Picture(SKEncodedImageFormat.Webp));
        var store = diary.Store;
        store.Import(5, null, [(jpeg, "2024-02", PrivateCaption), (png, null, "")]);
        store.Import(17, null, [(webp, "2021", "Archived main")]);
        store.Import(5, 40, [(png, null, "First bloom")]);
        store.Import(5, 41, [(jpeg, null, "Removed bloom")]);
        store.Import(5, 43, [(webp, null, "Undated")]);
        store.Import(5, 44, [(png, null, "Year only")]);
        Sql(diary.Database, """
            UPDATE photos SET crop_x = 2, crop_y = 3, crop_width = 48, crop_height = 32, quarter_turns = 1
                WHERE main_for = 5;
            UPDATE events SET removed_at = '2025-01-02T03:04:05.0000000Z' WHERE id = 41;
            """);
        Assert.True(store.Archive(17, "Sold", "2024", "Fair"));
        Assert.NotNull(store.SaveEvent(5, new(null, "Division", "2023", "Two shoots"), "Child"));
        var photos = diary.Rows();
        Assert.Equal(7, photos.Length);
        Assert.Equal([5L, 17L], photos.Where(p => p.Main.HasValue).Select(p => p.Main!.Value));
        Assert.Equal([40L, 41L, 43L, 44L], photos.Where(p => p.Event.HasValue).Select(p => p.Event!.Value));
        Assert.Equal(41L, Assert.Single(ReadEvents(diary.Database), e => e.RemovedAt is not null).Entry.EventId);
        Assert.Equal(7, PhotoFileData.Files(diary.Originals).Length);
        Assert.Equal(7, PhotoFileData.Files(diary.Optimized).Length);
    }

    internal static void SeedWindow(string database)
    {
        using var diary = new PhotoFileData();
        AddPictures(diary);
        File.Copy(diary.Database, database);
        foreach (var file in PhotoFileData.Files(diary.Root))
        {
            var target = Path.Combine(database + ".files", Path.GetRelativePath(diary.Root, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }

    internal static (string Path, string Hash)[] LiveFiles(string database)
    {
        var downloads = Path.Combine(Path.GetDirectoryName(database)!, "Downloads");
        var files = PhotoFileData.Files(database + ".files").Concat(PhotoFileData.Files(downloads)).Append(database);
        return files.Order(StringComparer.Ordinal).Select(path =>
        {
            using var input = File.OpenRead(path);
            return (path, Convert.ToHexString(SHA256.HashData(input)));
        }).ToArray();
    }
}

// Read the output with ZIP, JSON and SQLite independently of the application's validator.
// Keep the expected rows and bytes in memory so the live collection can change after capture.
internal sealed class DiarySnapshot
{
    private readonly string _plants;
    private readonly string _archives;
    private readonly StoredEvent[] _events;
    private readonly string _photos;
    private readonly Dictionary<string, byte[]> _originals = new(StringComparer.Ordinal);

    internal DiarySnapshot(string path)
    {
        _plants = Plants(path);
        _archives = Archives(path);
        _events = ReadEvents(path);
        _photos = Photos(path);
        using var connection = Connection(path);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT hex(file_key), hex(sha256) FROM photos ORDER BY id;";
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var key = reader.GetString(0);
            var bytes = File.ReadAllBytes(Path.Combine(path + ".files", "Photos", "Originals", key));
            Assert.Equal(reader.GetString(1), Convert.ToHexString(SHA256.HashData(bytes)));
            _originals.Add("originals/" + key.ToLowerInvariant(), bytes);
        }
    }

    private static string Plants(string path) => Assert.IsType<string>(Sql(path, """
        SELECT json_group_array(json_array(id, name, notes, seller, purchase_price_cents,
            acquisition_date, classification, division_id) ORDER BY id) FROM orchids;
        """));

    private static string Archives(string path) => Assert.IsType<string>(Sql(path, """
        SELECT json_group_array(json_array(id, orchid_id, reason, event_date, note, recorded_on,
            restored_on) ORDER BY id) FROM archives;
        """));

    private static string Photos(string path) => Assert.IsType<string>(Sql(path, """
        SELECT json_group_array(json_array(id, orchid_id, event_id, profile_date, caption, main_for,
            hex(file_key), hex(sha256), crop_x, crop_y, crop_width, crop_height, quarter_turns)
            ORDER BY id) FROM photos;
        """));

    internal void AssertPackage(string path, bool includePhotos = true)
    {
        using var zip = ZipFile.OpenRead(path);
        string[] names = includePhotos ? [DatabaseEntry, .. _originals.Keys] : [DatabaseEntry];
        Assert.Equal(names.Append(Manifest).Order(StringComparer.Ordinal),
            zip.Entries.Select(e => e.FullName).Order(StringComparer.Ordinal));
        var manifest = Read(zip, Manifest);
        Assert.InRange(manifest.Length, 1, ManifestLimit);
        using var document = JsonDocument.Parse(manifest);
        var root = document.RootElement;
        AssertFields(root, "entries", "includePhotos", "version");
        Assert.Equal(1, root.GetProperty("version").GetInt32());
        Assert.Equal(includePhotos, root.GetProperty("includePhotos").GetBoolean());
        var inventory = root.GetProperty("entries").EnumerateArray().ToArray();
        Assert.Equal(names.Order(StringComparer.Ordinal),
            inventory.Select(e => e.GetProperty("name").GetString()).Order(StringComparer.Ordinal));
        foreach (var entry in inventory)
        {
            AssertFields(entry, "name", "sha256", "size");
            var name = Assert.IsType<string>(entry.GetProperty("name").GetString());
            var bytes = Read(zip, name);
            Assert.Equal(bytes.LongLength, entry.GetProperty("size").GetInt64());
            Assert.Equal(Digest(bytes), entry.GetProperty("sha256").GetString());
            if (name == DatabaseEntry)
                AssertDatabase(bytes, includePhotos);
            else
                Assert.Equal(_originals[name], bytes);
        }
    }

    private static void AssertFields(JsonElement element, params string[] fields) =>
        Assert.Equal(fields, element.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));

    private static byte[] Read(ZipArchive zip, string name)
    {
        var entry = Assert.Single(zip.Entries, e => e.FullName == name);
        using var input = entry.Open();
        using var data = new MemoryStream();
        input.CopyTo(data);
        Assert.Equal(entry.Length, data.Length);
        return data.ToArray();
    }

    private void AssertDatabase(byte[] bytes, bool includePhotos)
    {
        var folder = Directory.CreateTempSubdirectory("orchideskit-inspect-");
        try
        {
            var path = Path.Combine(folder.FullName, DatabaseEntry);
            File.WriteAllBytes(path, bytes);
            Assert.Equal(13L, Sql(path, "PRAGMA user_version;"));
            Assert.Equal("ok", Sql(path, "PRAGMA integrity_check;"));
            Assert.Null(Sql(path, "PRAGMA foreign_key_check;"));
            Assert.Equal(_plants, Plants(path));
            Assert.Equal(_archives, Archives(path));
            Assert.Equal(_events, ReadEvents(path));
            Assert.Equal(includePhotos ? _photos : "[]", Photos(path));
            if (!includePhotos)
                AssertNoRemnants(path, bytes);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    private void AssertNoRemnants(string path, byte[] bytes)
    {
        Assert.Equal(0L, Sql(path, "PRAGMA freelist_count;"));
        Assert.Equal(0L, Sql(path, "SELECT count(*) FROM sqlite_sequence WHERE name = 'photos' AND seq > 0;"));
        Assert.Equal(-1, bytes.AsSpan().IndexOf(Encoding.UTF8.GetBytes(PrivateCaption)));
        Assert.Equal(-1, bytes.AsSpan().IndexOf("OldPhotoOnly"u8));
        foreach (var (name, original) in _originals)
        {
            Assert.Equal(-1, bytes.AsSpan().IndexOf(Convert.FromHexString(name.AsSpan("originals/".Length))));
            Assert.Equal(-1, bytes.AsSpan().IndexOf(SHA256.HashData(original)));
            Assert.Equal(-1, bytes.AsSpan().IndexOf(original));
        }
    }
}
