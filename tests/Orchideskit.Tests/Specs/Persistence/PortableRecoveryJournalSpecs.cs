using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableBackupData;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;

namespace Orchideskit.Tests.Specs.Persistence;

public sealed class PortableRecoveryJournalSpecs
{
    // Both systems inspect the path before the native link check. Only Windows
    // holds a handle between opening the journal and reading its link count.
    public static TheoryData<bool, bool> WriterTimings
    {
        get
        {
            var cases = new TheoryData<bool, bool> { { true, false }, { false, false } };
            if (OperatingSystem.IsWindows())
            {
                cases.Add(true, true);
                cases.Add(false, true);
            }
            return cases;
        }
    }

    [Theory]
    [MemberData(nameof(WriterTimings))]
    public void UndoRestoresTheResolvedWriteWhenSqliteRemovesItsJournalDuringRecovery(bool commit, bool afterOpen)
    {
        using var live = new PhotoFileData();
        AddPictures(live);
        var (source, incoming) = Incoming(live.Database);
        var rows = live.Rows();
        var flower = Assert.Single(rows, row => row.Event == 40);
        var originals = rows.ToDictionary(row => row.Id, row => File.ReadAllBytes(live.Store.Original(row.Id)));
        var replacement = Camera();
        Assert.NotEqual(originals[flower.Id], replacement);
        const string notes = "SELECT notes FROM orchids WHERE id = 5;";
        var previous = Assert.IsType<string>(Sql(live.Database, notes));
        Assert.Equal("delete", Sql(live.Database, "PRAGMA journal_mode;"));
        using var writer = Connection(live.Database);
        writer.Open();
        using var transaction = writer.BeginTransaction();
        using var command = writer.CreateCommand();
        command.Transaction = transaction;
        var digest = SHA256.HashData(replacement);
        var key = StageReplacement(command, flower.Id, digest);
        var fresh = Path.Combine(live.Originals, key);
        File.WriteAllBytes(fresh, replacement);
        Assert.True(File.Exists(live.Database + "-journal"));

        var safety = live.Store.RecoverDuringJournalCheck(source, afterOpen, () =>
        {
            if (commit)
                transaction.Commit();
            else
                transaction.Rollback();
            File.Delete(commit ? Path.Combine(live.Originals, flower.Key) : fresh);
        });

        incoming.AssertRecovered(live.Database);
        var expectedNotes = commit ? "Changed with the flower" : previous;
        var expected = rows.Select(row => commit && row == flower
            ? row with { Key = key, Digest = Convert.ToHexString(digest) } : row).ToArray();
        var snapshot = PortableBackupDriver.ExtractDatabase(safety);
        Assert.Equal(expectedNotes, Sql(snapshot, notes));
        Assert.Equal(expected, PhotoFileData.Rows(snapshot));

        var undo = new OrchidStore(live.Backup);
        undo.Recover(safety);
        Assert.Equal(expectedNotes, Sql(live.Backup, notes));
        var restored = PhotoFileData.Rows(live.Backup);
        Assert.Equal(expected.Select(row => row.Id), restored.Select(row => row.Id));
        foreach (var (stored, row) in expected.Zip(restored))
        {
            Assert.NotEqual(stored.Key, row.Key);
            Assert.Equal(stored with { Key = row.Key }, row);
            var bytes = commit && row.Id == flower.Id ? replacement : originals[row.Id];
            Assert.Equal(bytes, File.ReadAllBytes(undo.Original(row.Id)));
        }
    }

    private static string StageReplacement(SqliteCommand command, long id, byte[] digest)
    {
        command.CommandText = "UPDATE orchids SET notes = 'Changed with the flower' WHERE id = 5;";
        Assert.Equal(1, command.ExecuteNonQuery());
        command.CommandText = """
            UPDATE photos SET file_key = randomblob(16), sha256 = $digest
            WHERE id = $id RETURNING hex(file_key);
            """;
        command.Parameters.AddWithValue("$digest", digest);
        command.Parameters.AddWithValue("$id", id);
        return Assert.IsType<string>(command.ExecuteScalar());
    }

    public static TheoryData<bool> BlockedJournals
    {
        get
        {
            var cases = new TheoryData<bool> { false };
            if (OperatingSystem.IsWindows())
                cases.Add(true);
            return cases;
        }
    }

    [Theory]
    [MemberData(nameof(BlockedJournals))]
    public void ALinkedOrExclusivelyHeldJournalStopsRecoveryBeforeSafetyAndAllowsRetry(bool exclusive)
    {
        using var live = new PhotoFileData();
        AddPictures(live);
        var (source, incoming) = Incoming(live.Database);
        var archive = File.ReadAllBytes(source);
        var previous = new DiarySnapshot(live.Database);
        var before = LiveFiles(live.Database);
        var journal = live.Database + "-journal";
        File.WriteAllText(journal, "Keep this journal");
        var bytes = File.ReadAllBytes(journal);
        var alias = exclusive ? null : AddLink(live.Folder, journal);

        IOException error;
        using (exclusive ? File.Open(journal, FileMode.Open, FileAccess.Read, FileShare.None) : null)
            error = Assert.ThrowsAny<IOException>(() => live.Store.Recover(source, replace: true));

        PhotoFileData.AssertRetry(error);
        Assert.Contains(Path.GetFileName(journal), error.Message, StringComparison.Ordinal);
        Assert.Contains("independent", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(before, LiveFiles(live.Database));
        Assert.Equal(archive, File.ReadAllBytes(source));
        Assert.False(Directory.Exists(RecoveryFolder(live.Database)));
        Assert.Equal(bytes, File.ReadAllBytes(journal));
        if (alias is not null)
            Assert.Equal(bytes, File.ReadAllBytes(alias));

        var saved = Path.Combine(live.Folder, "preserved-journal");
        File.Move(journal, saved);
        var (_, safety) = live.Store.Recover(source, replace: true);
        Assert.NotNull(safety);
        previous.AssertPackage(safety);
        incoming.AssertRecovered(live.Database);
        Assert.Equal(bytes, File.ReadAllBytes(saved));
        if (alias is not null)
            Assert.Equal(bytes, File.ReadAllBytes(alias));
    }
}
