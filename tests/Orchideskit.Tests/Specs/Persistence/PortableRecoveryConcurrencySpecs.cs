using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableBackupData;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;

namespace Orchideskit.Tests.Specs.Persistence;

public sealed class PortableRecoveryConcurrencySpecs
{
    [Theory]
    [InlineData("import", true)]
    [InlineData("import", false)]
    [InlineData("replace", true)]
    [InlineData("replace", false)]
    [InlineData("edit", true)]
    [InlineData("edit", false)]
    [InlineData("remove", true)]
    [InlineData("remove", false)]
    public async Task UndoRecoversTheResolvedWriteAndItsMatchingOriginalsWhenReplacementStartsDuringAnEdit(
        string change, bool commit)
    {
        using var live = new PhotoFileData();
        AddPictures(live);
        var (source, incoming) = Incoming(live.Database);
        var old = live.Store.Original(1);
        var before = Sql(live.Database, ReadDiary);
        using var writer = Connection(live.Database);
        await writer.OpenAsync();
        using var transaction = (SqliteTransaction)await writer.BeginTransactionAsync();
        using var command = writer.CreateCommand();
        command.Transaction = transaction;
        var fresh = StageWrite(command, live, change);
        command.CommandText = ReadDiary;
        var after = await command.ExecuteScalarAsync();
        Assert.NotEqual(before, after);

        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var recovery = Task.Run(() =>
        {
            started.SetResult();
            return live.Store.Recover(source, replace: true);
        });
        await started.Task;
        if (commit)
        {
            await transaction.CommitAsync();
            if (change is "replace" or "remove")
                File.Delete(old);
        }
        else
        {
            await transaction.RollbackAsync();
            if (fresh is not null)
                File.Delete(fresh);
        }

        var (_, safety) = await recovery;
        Assert.NotNull(safety);
        incoming.AssertRecovered(live.Database);
        var undo = new OrchidStore(live.Backup);
        undo.Recover(safety);
        Assert.Equal(commit ? after : before, Sql(live.Backup, ReadDiary));
        AssertRestoredFiles(undo, live.Backup);
    }

    // Include a record change in the same transaction. The new keys on undo differ by design.
    private const string ReadDiary = """
        SELECT json_array((SELECT notes FROM orchids WHERE id = 5),
            json_group_array(json_array(id, orchid_id, event_id, profile_date, caption, main_for, hex(sha256),
                crop_x, crop_y, crop_width, crop_height, quarter_turns) ORDER BY id)) FROM photos;
        """;

    private static string? StageWrite(SqliteCommand command, PhotoFileData live, string change)
    {
        command.CommandText = "UPDATE orchids SET notes = 'Changed with the photo' WHERE id = 5;";
        Assert.Equal(1, command.ExecuteNonQuery());
        command.CommandText = change switch
        {
            "import" => """
                INSERT INTO photos (orchid_id, event_id, caption, file_key, sha256)
                VALUES (5, 40, 'Another flower', randomblob(16), $digest) RETURNING hex(file_key);
                """,
            "replace" => """
                UPDATE photos SET file_key = randomblob(16), sha256 = $digest, quarter_turns = 0,
                    crop_x = NULL, crop_y = NULL, crop_width = NULL, crop_height = NULL
                WHERE id = 1 RETURNING hex(file_key);
                """,
            "edit" => "UPDATE photos SET caption = 'Turned again', quarter_turns = 3 WHERE id = 1;",
            "remove" => "DELETE FROM photos WHERE id = 1;",
            _ => throw new ArgumentOutOfRangeException(nameof(change))
        };
        if (change is "edit" or "remove")
        {
            Assert.Equal(1, command.ExecuteNonQuery());
            return null;
        }
        var bytes = Camera(3);
        command.Parameters.AddWithValue("$digest", SHA256.HashData(bytes));
        var key = Assert.IsType<string>(command.ExecuteScalar());
        command.Parameters.Clear();
        var path = Path.Combine(live.Originals, key);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    private static void AssertRestoredFiles(OrchidStore store, string path)
    {
        using var connection = Connection(path);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, hex(sha256) FROM photos;";
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var bytes = File.ReadAllBytes(store.Original(reader.GetInt64(0)));
            Assert.Equal(reader.GetString(1), Convert.ToHexString(SHA256.HashData(bytes)));
        }
    }

    [Fact]
    public void NoSecondWriterCanSlipAnEditBetweenCapturingTheUndoAndCommittingTheReplacement()
    {
        using var live = new PhotoFileData();
        AddPictures(live);
        var before = new DiarySnapshot(live.Database);
        var (source, incoming) = Incoming(live.Database);
        using var writer = Connection(live.Database);
        writer.Open();
        using var edit = writer.CreateCommand();
        edit.CommandTimeout = 1;
        edit.CommandText = "UPDATE photos SET caption = 'Unprotected change' WHERE id = 1;";
        var observations = new List<string>();
        void TryWrite(string phase)
        {
            var error = Assert.Throws<SqliteException>(() => edit.ExecuteNonQuery());
            Assert.Equal(5, error.SqliteErrorCode);
            observations.Add(phase);
        }

        var safety = live.Store.RecoverObserved(source, _ => TryWrite("safety"), () => TryWrite("replacement"));

        Assert.Equal(["safety", "replacement"], observations);
        before.AssertPackage(safety);
        incoming.AssertRecovered(live.Database);
        Assert.Equal(1, edit.ExecuteNonQuery());
    }
}
