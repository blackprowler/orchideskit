using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableBackupData;

namespace Orchideskit.Tests.Specs.Persistence;

public sealed class PortableBackupConcurrencySpecs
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
    public async Task BackupStartedDuringAWriteCapturesTheResolvedRowsAndTheirOwnOriginals(string change, bool commit)
    {
        using var diary = new PhotoFileData();
        AddPictures(diary);
        var destination = Destination(diary.Database);
        var original = diary.Store.Original(Assert.Single(diary.Rows(), p => p.Main == 5).Id);
        using var writer = Connection(diary.Database);
        await writer.OpenAsync();
        using var transaction = (SqliteTransaction)await writer.BeginTransactionAsync();
        using var command = writer.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "UPDATE orchids SET notes = 'After the change' WHERE id = 5;";
        Assert.Equal(1, await command.ExecuteNonQueryAsync());
        var fresh = StageChange(command, diary, change);
        Assert.True(File.Exists(diary.Database + "-journal"));
        Assert.True(File.Exists(original));

        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var backup = Task.Run(() =>
        {
            started.SetResult();
            diary.Store.SavePortable(destination);
        });
        await started.Task;
        if (commit)
        {
            await transaction.CommitAsync();
            if (change is "replace" or "remove")
                File.Delete(original);
        }
        else
        {
            await transaction.RollbackAsync();
            if (fresh is not null)
                File.Delete(fresh);
        }
        await backup;

        var resolved = new DiarySnapshot(diary.Database);
        resolved.AssertPackage(destination);
        var notes = Sql(diary.Database, "SELECT notes FROM orchids WHERE id = 5;");
        Assert.Equal(commit ? "After the change" : "Blue", notes);
    }

    // Imports stage a new key before commit. Model the later edit, replace and remove
    // workflows at that same boundary, keeping the previous original until commit.
    private static string? StageChange(SqliteCommand command, PhotoFileData diary, string change)
    {
        command.CommandText = change switch
        {
            "import" => """
                INSERT INTO photos (orchid_id, event_id, caption, file_key, sha256)
                VALUES (5, 40, 'New picture', randomblob(16), $digest) RETURNING hex(file_key);
                """,
            "replace" => """
                UPDATE photos SET file_key = randomblob(16), sha256 = $digest, quarter_turns = 0,
                    crop_x = NULL, crop_y = NULL, crop_width = NULL, crop_height = NULL
                WHERE main_for = 5 RETURNING hex(file_key);
                """,
            "edit" => "UPDATE photos SET caption = 'Edited', quarter_turns = 3 WHERE main_for = 5;",
            "remove" => "DELETE FROM photos WHERE main_for = 5;",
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
        var path = Path.Combine(diary.Originals, key);
        Assert.False(File.Exists(path));
        File.WriteAllBytes(path, bytes);
        return path;
    }

    [Fact]
    public void ASecondWriterCannotCommitBetweenTheOnlineSnapshotAndOriginalCapture()
    {
        using var diary = new PhotoFileData();
        AddPictures(diary);
        var destination = Destination(diary.Database);
        var before = new DiarySnapshot(diary.Database);
        using var writer = Connection(diary.Database);
        writer.Open();
        using var edit = writer.CreateCommand();
        edit.CommandTimeout = 1;
        edit.CommandText = "UPDATE photos SET caption = 'Next version' WHERE main_for = 5;";
        var attempted = false;

        diary.Store.ObserveSnapshot(destination, () =>
        {
            Assert.False(File.Exists(destination));
            var busy = Assert.Throws<SqliteException>(() => edit.ExecuteNonQuery());
            Assert.Equal(5, busy.SqliteErrorCode);
            attempted = true;
        });

        Assert.True(attempted);
        Assert.Equal(1, edit.ExecuteNonQuery());
        before.AssertPackage(destination);
        var after = new DiarySnapshot(diary.Database);
        diary.Store.SavePortable(destination, overwrite: true);
        after.AssertPackage(destination);
    }
}
