using System.Security.Cryptography;
using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableBackupData;

namespace Orchideskit.Tests.Specs.Persistence;

public sealed class PortableBackupContentsSpecs
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SameNamePlantsArchivedMainAndRemovedEventKeepTheirExactRecordsAndOnlyRequestedOriginals(bool includePhotos)
    {
        using var diary = new PhotoFileData();
        AddPictures(diary);
        var destination = Destination(diary.Database);
        var expected = new DiarySnapshot(diary.Database);
        File.Copy(diary.Store.Original(diary.Rows()[0].Id), Path.Combine(diary.Originals, "unrelated"));
        Directory.Delete(Path.Combine(diary.Folder, "Downloads"), recursive: true);
        var before = LiveFiles(diary.Database);

        diary.Store.SavePortable(destination, includePhotos);

        expected.AssertPackage(destination, includePhotos);
        Assert.Equal(before, LiveFiles(diary.Database));
        Assert.Equal(destination, Assert.Single(Files(Path.GetDirectoryName(destination)!)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EvenWithEmptyAlbumsTheManifestDistinguishesTheChoiceAndIncludesCommittedWalChanges(bool includePhotos)
    {
        using var diary = new PhotoFileData();
        // Close this handle after SQLite to avoid dropping its process locks on Linux.
        using var baseFile = File.Open(diary.Database, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var connection = Connection(diary.Database);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA journal_mode = WAL;";
        Assert.Equal("wal", command.ExecuteScalar());

        // Setting the mode alone does not pin a WAL reader. Read the old state and
        // hold it through backup so Add's separate writer cannot checkpoint its commit.
        using var reader = connection.BeginTransaction(deferred: true);
        command.Transaction = reader;
        command.CommandText = "SELECT count(*) FROM orchids;";
        Assert.Equal(2L, command.ExecuteScalar());
        var before = SHA256.HashData(baseFile);
        var wal = diary.Database + "-wal";
        var previousLength = File.Exists(wal) ? new FileInfo(wal).Length : 0;
        var plant = diary.Store.Add("Saved only in the log");
        Assert.True(File.Exists(wal));
        Assert.True(new FileInfo(wal).Length > previousLength);
        baseFile.Position = 0;
        Assert.Equal(before, SHA256.HashData(baseFile));
        Assert.Equal(2L, command.ExecuteScalar());
        Assert.Contains(plant, diary.Store.ListAll());
        var expected = new DiarySnapshot(diary.Database);
        var destination = Destination(diary.Database);

        diary.Store.SavePortable(destination, includePhotos);

        expected.AssertPackage(destination, includePhotos);
        baseFile.Position = 0;
        Assert.Equal(before, SHA256.HashData(baseFile));
        Assert.Contains(plant, diary.Store.ListAll());
        Assert.Empty(diary.Rows());
    }

    [Fact]
    public void DeliberateOmissionWorksOfflineAndDoesNotCarryDeletedCaptionsInUnusedDatabasePages()
    {
        using var diary = new PhotoFileData();
        AddPictures(diary);
        var expected = new DiarySnapshot(diary.Database);
        // Keep a recognisable value on free pages so deleting current rows alone cannot pass.
        Sql(diary.Database, """
            PRAGMA secure_delete = OFF;
            UPDATE photos SET caption = replace(hex(zeroblob(12000)), '00', 'OldPhotoOnly') WHERE main_for = 5;
            UPDATE photos SET caption = 'Saved crop' WHERE main_for = 5;
            """);
        Assert.True(File.ReadAllBytes(diary.Database).AsSpan().IndexOf("OldPhotoOnly"u8) >= 0);
        Directory.Delete(diary.Originals, recursive: true);
        var before = LiveFiles(diary.Database);
        var destination = Destination(diary.Database);

        diary.Store.SavePortable(destination, includePhotos: false);

        expected.AssertPackage(destination, includePhotos: false);
        Assert.Equal(before, LiveFiles(diary.Database));
    }

    [Theory]
    [InlineData("archived main")]
    [InlineData("removed event")]
    [InlineData("digest mismatch")]
    [InlineData("undecodable")]
    [InlineData("excessive dimensions")]
    [InlineData("oversized file")]
    [InlineData("invalid crop")]
    public void BrokenOriginalOrEditNeverSilentlyOmitsPhotosAndRepairAllowsOneCompleteRetry(string damage)
    {
        using var diary = new PhotoFileData();
        AddPictures(diary);
        var snapshot = new DiarySnapshot(diary.Database);
        var destination = Destination(diary.Database);
        var previous = PreviousBackup(destination);
        var row = damage switch
        {
            "archived main" => Assert.Single(diary.Rows(), p => p.Main == 17),
            "removed event" => Assert.Single(diary.Rows(), p => p.Event == 41),
            _ => Assert.Single(diary.Rows(), p => p.Main == 5)
        };
        var original = diary.Store.Original(row.Id);
        var bytes = File.ReadAllBytes(original);
        var database = File.ReadAllBytes(diary.Database);
        Damage(diary.Database, original, damage);
        var damaged = LiveFiles(diary.Database);

        AssertRetry(Assert.ThrowsAny<IOException>(() => diary.Store.SavePortable(destination, overwrite: true)));
        Assert.Equal(previous, File.ReadAllBytes(destination));
        Assert.Equal(damaged, LiveFiles(diary.Database));
        Assert.Equal(destination, Assert.Single(Files(Path.GetDirectoryName(destination)!)));

        File.WriteAllBytes(original, bytes);
        File.WriteAllBytes(diary.Database, database);
        new OrchidStore(diary.Database).SavePortable(destination, overwrite: true);
        snapshot.AssertPackage(destination);
        Assert.Equal(7, diary.Rows().Length);
    }

    private static void Damage(string database, string original, string damage)
    {
        switch (damage)
        {
            case "archived main":
            case "removed event":
                File.Delete(original);
                return;
            case "digest mismatch":
                File.WriteAllBytes(original, Camera(3));
                return;
            case "invalid crop":
                Sql(database, "UPDATE photos SET crop_width = 1000 WHERE main_for = 5;");
                return;
            case "oversized file":
                using (var file = File.OpenWrite(original))
                    file.SetLength(128L * 1024 * 1024 + 1);
                break;
            case "undecodable":
                File.WriteAllBytes(original, Camera()[..100]);
                break;
            case "excessive dimensions":
                File.WriteAllBytes(original, ExcessiveDimensions());
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(damage));
        }

        // Even a matching SHA-256 must not excuse a decoder or resource-limit failure.
        using var input = File.OpenRead(original);
        using var connection = Connection(database);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE photos SET sha256 = $digest WHERE main_for = 5;";
        command.Parameters.AddWithValue("$digest", SHA256.HashData(input));
        Assert.Equal(1, command.ExecuteNonQuery());
    }
}
