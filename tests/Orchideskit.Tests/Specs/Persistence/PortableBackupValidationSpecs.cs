using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableBackupData;

namespace Orchideskit.Tests.Specs.Persistence;

public sealed class PortableBackupValidationSpecs
{
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void AnIndependentPackageCanBeVerifiedOfflineWithoutTouchingTheSource(bool includePhotos, bool hasPhoto)
    {
        using var diary = new PhotoFileData();
        var example = new Example(diary, includePhotos, hasPhoto);
        var bytes = File.ReadAllBytes(example.Path);
        if (hasPhoto)
            Directory.Delete(diary.Root, recursive: true);
        var other = new OrchidStore(diary.Backup);

        other.VerifyPortable(example.Path, includePhotos);
        Assert.ThrowsAny<IOException>(() => other.VerifyPortable(example.Path, !includePhotos));

        Assert.Equal(bytes, File.ReadAllBytes(example.Path));
        Assert.Empty(other.ListAll());
        Assert.False(Directory.Exists(diary.Backup + ".files"));
    }

    [Theory]
    [InlineData("unknown version")]
    [InlineData("missing mode")]
    [InlineData("wrong mode")]
    [InlineData("omitted inventory item")]
    [InlineData("duplicate inventory item")]
    [InlineData("wrong original length")]
    [InlineData("wrong original digest")]
    [InlineData("wrong database digest")]
    [InlineData("oversized manifest")]
    public void IncorrectModeOrInventoryCannotCertifyAnOtherwiseCompleteZip(string damage)
    {
        using var diary = new PhotoFileData();
        var example = new Example(diary);
        var entries = example.Description["entries"]!.AsArray();
        switch (damage)
        {
            case "unknown version":
                example.Description["version"] = 2;
                break;
            case "missing mode":
                Assert.True(example.Description.Remove("includePhotos"));
                break;
            case "wrong mode":
                example.Description["includePhotos"] = false;
                break;
            case "omitted inventory item":
                entries.RemoveAt(1);
                break;
            case "duplicate inventory item":
                entries.Add(entries[1]!.DeepClone());
                break;
            case "wrong original length":
                entries[1]!["size"] = Camera().Length + 1;
                break;
            case "wrong original digest":
                entries[1]!["sha256"] = Digest(Camera(3));
                break;
            case "wrong database digest":
                entries[0]!["sha256"] = Digest(Camera());
                break;
            case "oversized manifest":
                example.Padding = ManifestLimit;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(damage));
        }
        example.AssertRejected(diary);
    }

    [Theory]
    [InlineData("missing original")]
    [InlineData("missing database")]
    [InlineData("missing manifest")]
    [InlineData("duplicate original")]
    [InlineData("duplicate database")]
    [InlineData("duplicate manifest")]
    [InlineData("extra preview")]
    [InlineData("traversal")]
    [InlineData("alternate separator")]
    [InlineData("wrong key")]
    public void ZipEntriesMustMatchTheInventoryAndEachUniqueDatabaseKeyExactly(string damage)
    {
        using var diary = new PhotoFileData();
        var example = new Example(diary);
        switch (damage)
        {
            case "missing original":
                example.Files.RemoveAt(1);
                break;
            case "missing database":
                example.Files.RemoveAt(0);
                break;
            case "missing manifest":
                example.ManifestCopies = 0;
                break;
            case "duplicate original":
                example.Files.Add(example.Files[1]);
                break;
            case "duplicate database":
                example.Files.Add(example.Files[0]);
                break;
            case "duplicate manifest":
                example.ManifestCopies = 2;
                break;
            case "extra preview":
                example.Files.Add(("previews/flower.jpg", Camera()));
                break;
            case "traversal":
                example.ReplaceOriginal("../escaped.jpg", Camera());
                break;
            case "alternate separator":
                example.ReplaceOriginal(example.Files[1].Name.Replace('/', '\\'), Camera());
                break;
            case "wrong key":
                example.ReplaceOriginal("originals/00000000000000000000000000000000", Camera());
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(damage));
        }
        example.AssertRejected(diary);
        Assert.False(File.Exists(Path.Combine(diary.Folder, "escaped.jpg")));
    }

    [Theory]
    [InlineData("bare photo rows")]
    [InlineData("missing row")]
    [InlineData("foreign event")]
    [InlineData("unknown schema")]
    [InlineData("wrong digest")]
    [InlineData("broken image")]
    [InlineData("excessive dimensions")]
    public void MatchingManifestSizesAndHashesDoNotExcuseAnInvalidSnapshotOrOriginal(string damage)
    {
        using var diary = new PhotoFileData();
        var example = new Example(diary);
        switch (damage)
        {
            case "bare photo rows":
                example.Files.RemoveAt(1);
                example.Description["entries"]!.AsArray().RemoveAt(1);
                example.Description["includePhotos"] = false;
                break;
            case "missing row":
                Sql(diary.Database, "DELETE FROM photos;");
                break;
            case "foreign event":
                Sql(diary.Database, "PRAGMA foreign_keys = OFF; UPDATE photos SET event_id = 42;");
                Assert.NotNull(Sql(diary.Database, "PRAGMA foreign_key_check;"));
                break;
            case "unknown schema":
                Sql(diary.Database, "PRAGMA user_version = 14;");
                break;
            case "wrong digest":
                example.ReplaceOriginal(example.Files[1].Name, Camera(3));
                break;
            case "broken image":
            case "excessive dimensions":
                var bytes = damage == "broken image" ? Camera()[..100] : ExcessiveDimensions();
                example.ReplaceOriginal(example.Files[1].Name, bytes);
                SetDigest(diary.Database, bytes);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(damage));
        }

        example.ReplaceDatabase(File.ReadAllBytes(diary.Database));
        example.AssertRejected(diary, includePhotos: damage != "bare photo rows");
    }

    private static void SetDigest(string database, byte[] bytes)
    {
        using var connection = Connection(database);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE photos SET sha256 = $digest;";
        command.Parameters.AddWithValue("$digest", SHA256.HashData(bytes));
        Assert.Equal(1, command.ExecuteNonQuery());
    }

    // One independently prepared v1 specimen. Its inventory and actual members can be
    // changed separately. Check the intact specimen before introducing each defect.
    private sealed class Example
    {
        internal string Path { get; }
        internal JsonObject Description { get; }
        internal List<(string Name, byte[] Bytes)> Files { get; } = [];
        internal int ManifestCopies { get; set; } = 1;
        internal int Padding { get; set; }

        internal Example(PhotoFileData diary, bool includePhotos = true, bool hasPhoto = true)
        {
            Path = Destination(diary.Database);
            if (hasPhoto)
            {
                var source = diary.Download("phone.jpg", Camera());
                diary.Store.Import(5, 40, [(source, null, PrivateCaption)]);
                File.Delete(source);
            }
            Files.Add((DatabaseEntry, File.ReadAllBytes(diary.Database)));
            if (hasPhoto)
                Files.Add(("originals/" + Assert.Single(diary.Rows()).Key.ToLowerInvariant(), Camera()));
            Description = new JsonObject
            {
                ["version"] = 1,
                ["includePhotos"] = includePhotos,
                ["entries"] = new JsonArray(Files.Select(f => Describe(f.Name, f.Bytes)).ToArray<JsonNode>())
            };
            Write();
            new DiarySnapshot(diary.Database).AssertPackage(Path, includePhotos);
        }

        private static JsonObject Describe(string name, byte[] bytes) => new()
        {
            ["name"] = name,
            ["size"] = bytes.Length,
            ["sha256"] = Digest(bytes)
        };

        internal void ReplaceOriginal(string name, byte[] bytes)
        {
            Files[1] = (name, bytes);
            Description["entries"]![1] = Describe(name, bytes);
        }

        internal void ReplaceDatabase(byte[] bytes)
        {
            Files[0] = (DatabaseEntry, bytes);
            Description["entries"]![0] = Describe(DatabaseEntry, bytes);
        }

        internal void AssertRejected(PhotoFileData diary, bool includePhotos = true)
        {
            var valid = File.ReadAllBytes(Path);
            File.Delete(Path);
            Write();
            var malformed = File.ReadAllBytes(Path);
            Assert.NotEqual(valid, malformed);
            var other = new OrchidStore(diary.Backup);
            var before = LiveFiles(diary.Backup);

            Assert.ThrowsAny<IOException>(() => other.VerifyPortable(Path, includePhotos));

            Assert.Equal(malformed, File.ReadAllBytes(Path));
            Assert.Equal(before, LiveFiles(diary.Backup));
        }

        private void Write()
        {
            using var zip = ZipFile.Open(Path, ZipArchiveMode.Create);
            for (var index = 0; index < ManifestCopies; index++)
            {
                using var output = zip.CreateEntry(Manifest).Open();
                output.Write(Encoding.UTF8.GetBytes(Description.ToJsonString()));
                if (Padding > 0)
                {
                    var padding = new byte[Padding];
                    Array.Fill(padding, (byte)' ');
                    output.Write(padding);
                }
            }
            foreach (var (name, bytes) in Files)
            {
                using var output = zip.CreateEntry(name).Open();
                output.Write(bytes);
            }
        }
    }
}
