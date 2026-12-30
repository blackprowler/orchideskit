using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableBackupData;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;

namespace Orchideskit.Tests.Specs.Persistence;

public sealed class PortableRecoveryValidationSpecs
{
    [Theory]
    [InlineData("missing original")]
    [InlineData("changed original")]
    [InlineData("duplicate original")]
    [InlineData("duplicate manifest")]
    [InlineData("extra preview")]
    [InlineData("traversal")]
    [InlineData("linked entry")]
    [InlineData("false omission")]
    [InlineData("oversized manifest")]
    [InlineData("wrong event owner")]
    [InlineData("invalid crop")]
    [InlineData("unknown schema")]
    [InlineData("excessive dimensions")]
    [InlineData("broken image")]
    public void TheEntirePackageMustPassBeforeSafetyOrReplacementAndAnIntactRetryWorks(string defect)
    {
        using var live = new PhotoFileData();
        AddPictures(live);
        var (source, expected) = Incoming(live.Database);
        var intact = File.ReadAllBytes(source);
        DamagePackage(source, defect, live.Backup);
        var damaged = File.ReadAllBytes(source);
        Assert.NotEqual(intact, damaged);
        var before = LiveFiles(live.Database);
        var paths = Files(live.Folder).Order(StringComparer.Ordinal).ToArray();

        Assert.ThrowsAny<IOException>(() => live.Store.Recover(source, replace: true));

        Assert.Equal(before, LiveFiles(live.Database));
        Assert.Equal(damaged, File.ReadAllBytes(source));
        Assert.Equal(paths, Files(live.Folder).Order(StringComparer.Ordinal));
        Assert.False(Directory.Exists(RecoveryFolder(live.Database)));
        File.WriteAllBytes(source, intact);
        live.Store.Recover(source, replace: true);
        expected.AssertRecovered(live.Database);
        Assert.Equal(intact, File.ReadAllBytes(source));
    }

    private static void DamagePackage(string source, string defect, string database)
    {
        using var zip = ZipFile.Open(source, ZipArchiveMode.Update);
        var original = zip.Entries.Last(e => e.FullName.StartsWith("originals/", StringComparison.Ordinal));
        switch (defect)
        {
            case "missing original":
                original.Delete();
                break;
            case "changed original":
                Replace(original, Camera(1));
                break;
            case "duplicate original":
                Add(zip, original.FullName, Read(original));
                break;
            case "duplicate manifest":
                Add(zip, Manifest, Read(zip.GetEntry(Manifest)!));
                break;
            case "extra preview":
                Add(zip, "previews/bloom.jpg", Camera());
                break;
            case "traversal":
                Add(zip, "../escaped.jpg", Read(original));
                original.Delete();
                break;
            case "linked entry":
                original.ExternalAttributes = unchecked((int)0xa1ff0000);
                break;
            case "false omission":
                var manifest = zip.GetEntry(Manifest)!;
                var description = JsonNode.Parse(Read(manifest))!;
                description["includePhotos"] = false;
                Replace(manifest, Encoding.UTF8.GetBytes(description.ToJsonString()));
                break;
            case "oversized manifest":
                var padded = zip.GetEntry(Manifest)!;
                Replace(padded, [.. Read(padded), .. Enumerable.Repeat((byte)' ', ManifestLimit)]);
                break;
            default:
                ChangeSnapshot(zip, original, database, defect);
                break;
        }
    }

    // Update both levels of integrity data so semantic checks must reject this specimen.
    private static void ChangeSnapshot(ZipArchive zip, ZipArchiveEntry original, string database, string defect)
    {
        var snapshot = zip.GetEntry(DatabaseEntry)!;
        var manifest = zip.GetEntry(Manifest)!;
        var description = JsonNode.Parse(Read(manifest))!;
        File.WriteAllBytes(database, Read(snapshot));
        switch (defect)
        {
            case "wrong event owner":
                Sql(database, "PRAGMA foreign_keys = OFF; UPDATE photos SET event_id = 42 WHERE event_id = 41;");
                Assert.NotNull(Sql(database, "PRAGMA foreign_key_check;"));
                break;
            case "invalid crop":
                Sql(database, "UPDATE photos SET crop_width = 1000 WHERE main_for = 5;");
                break;
            case "unknown schema":
                Sql(database, "PRAGMA user_version = 14;");
                break;
            case "excessive dimensions":
            case "broken image":
                var bytes = defect == "broken image" ? Camera()[..100] : ExcessiveDimensions();
                UpdateDigest(database, original.Name, bytes);
                ReplacePayload(description, original, bytes);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(defect));
        }
        ReplacePayload(description, snapshot, File.ReadAllBytes(database));
        Replace(manifest, Encoding.UTF8.GetBytes(description.ToJsonString()));
        File.Delete(database);
    }

    private static void UpdateDigest(string path, string key, byte[] bytes)
    {
        using var connection = Connection(path);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE photos SET sha256 = $digest WHERE file_key = $key;";
        command.Parameters.AddWithValue("$digest", Convert.FromHexString(Digest(bytes)));
        command.Parameters.AddWithValue("$key", Convert.FromHexString(key));
        Assert.Equal(1, command.ExecuteNonQuery());
    }

    private static void ReplacePayload(JsonNode manifest, ZipArchiveEntry member, byte[] bytes)
    {
        var item = Assert.Single(manifest["entries"]!.AsArray(), e => (string?)e!["name"] == member.FullName)!;
        item["size"] = bytes.Length;
        item["sha256"] = Digest(bytes);
        Replace(member, bytes);
    }

    private static byte[] Read(ZipArchiveEntry entry)
    {
        using var input = entry.Open();
        using var data = new MemoryStream();
        input.CopyTo(data);
        return data.ToArray();
    }

    private static void Add(ZipArchive zip, string name, byte[] bytes)
    {
        using var output = zip.CreateEntry(name).Open();
        output.Write(bytes);
    }

    private static void Replace(ZipArchiveEntry entry, byte[] bytes)
    {
        var zip = entry.Archive;
        var name = entry.FullName;
        entry.Delete();
        Add(zip, name, bytes);
    }

    [Theory]
    [InlineData("originals")]
    [InlineData("sibling collection")]
    [InlineData("parent traversal")]
    [InlineData("alias")]
    public void EvenACompletePackageMustComeFromAnIndependentPath(string location)
    {
        using var live = new PhotoFileData();
        AddPictures(live);
        var (source, expected) = Incoming(live.Database);
        var unsafePath = location switch
        {
            "originals" => Path.Combine(live.Originals, "backup.zip"),
            "sibling collection" => Path.Combine(OriginalsFor(live.Backup), "backup.zip"),
            "parent traversal" => Path.Combine(live.Folder, "Copies", "..", "Copies", Path.GetFileName(source)),
            "alias" => Alias(live, source),
            _ => throw new ArgumentOutOfRangeException(nameof(location))
        };
        if (!File.Exists(unsafePath))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(unsafePath)!);
            File.Copy(source, unsafePath);
        }
        var before = LiveFiles(live.Database);
        var original = File.ReadAllBytes(source);

        Assert.ThrowsAny<IOException>(() => live.Store.Recover(unsafePath, replace: true));
        Assert.Equal(original, File.ReadAllBytes(unsafePath));
        Assert.Equal(before, LiveFiles(live.Database));
        Assert.Empty(Files(RecoveryFolder(live.Database)));
        live.Store.Recover(source, replace: true);
        expected.AssertRecovered(live.Database);
        Assert.Equal(original, File.ReadAllBytes(unsafePath));
    }

    private static string Alias(PhotoFileData live, string source)
    {
        if (OperatingSystem.IsWindows())
            return Path.Combine(live.Folder, "COLLECTION.DB.FILES", "backup.zip");
        var link = Path.Combine(live.Folder, "alias.zip");
        File.CreateSymbolicLink(link, source);
        return link;
    }

    [Theory]
    [InlineData("source")]
    [InlineData("database")]
    [InlineData("original")]
    public void AnExtraNameBlocksRecoveryUntilTheFileIsIndependentAgain(string linked)
    {
        using var live = new PhotoFileData();
        AddPictures(live);
        var (source, expected) = Incoming(live.Database);
        var path = linked switch
        {
            "source" => source,
            "database" => live.Database,
            "original" => live.Store.Original(5),
            _ => throw new ArgumentOutOfRangeException(nameof(linked))
        };
        var alias = AddLink(live.Folder, path);
        var bytes = File.ReadAllBytes(path);
        var before = LiveFiles(live.Database);

        var error = Assert.ThrowsAny<IOException>(() => live.Store.Recover(source, replace: true));

        AssertRetry(error);
        Assert.Equal(bytes, File.ReadAllBytes(alias));
        Assert.Equal(bytes, File.ReadAllBytes(path));
        Assert.Equal(before, LiveFiles(live.Database));
        Assert.Empty(Files(RecoveryFolder(live.Database)));
        File.Delete(alias);
        live.Store.Recover(source, replace: true);
        expected.AssertRecovered(live.Database);
    }
}
