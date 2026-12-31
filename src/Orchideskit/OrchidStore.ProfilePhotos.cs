using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace Orchideskit;

public sealed partial class OrchidStore
{
    private static void BindProfileTarget(SqliteCommand command, long orchidId, ProfilePhoto photo)
    {
        command.Parameters.Clear();
        command.Parameters.AddWithValue("$orchid", orchidId);
        command.Parameters.AddWithValue("$id", photo.Id);
        command.Parameters.AddWithValue("$expected", Convert.FromHexString(photo.Key));
    }

    internal bool SetMainPhoto(long orchidId, ProfilePhoto photo)
    {
        using var connection = CollectionConnection();
        connection.Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        BindProfileTarget(command, orchidId, photo);
        command.CommandText = """
            SELECT 1 FROM photos
            WHERE id = $id AND orchid_id = $orchid AND event_id IS NULL AND file_key = $expected;
            """;
        if (command.ExecuteScalar() is null)
            return false;
        command.CommandText = """
            UPDATE photos SET main_for = NULL
            WHERE main_for = $orchid AND orchid_id = $orchid AND event_id IS NULL;
            """;
        command.ExecuteNonQuery();
        if (!MarkMain(command, orchidId, photo))
            return false; // Disposing the transaction also restores the previous choice.
        transaction.Commit();
        return true;
    }

    private static bool MarkMain(SqliteCommand command, long orchidId, ProfilePhoto photo)
    {
        BindProfileTarget(command, orchidId, photo);
        command.CommandText = """
            UPDATE photos SET main_for = $orchid
            WHERE id = $id AND orchid_id = $orchid AND event_id IS NULL AND file_key = $expected;
            """;
        return command.ExecuteNonQuery() == 1;
    }

    internal (bool Saved, bool CleanupPending) ChangeProfilePicture(long orchidId, ProfilePhoto photo,
        ReviewedPhoto? replacement)
    {
        using var connection = CollectionConnection();
        connection.Open();
        string? operation = null;
        try
        {
            using var transaction = connection.BeginTransaction();
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            var album = ReadProfilePhotos(command, orchidId);
            var index = album.FindIndex(item => item.Id == photo.Id && item.Key == photo.Key);
            if (index < 0)
                return (false, false);

            var frame = ReadFrame(command, photo.Id) ?? throw new IOException("Missing profile photo.");
            var before = CollectionState(command);
            var incoming = replacement is null ? null : PrepareReplacement(replacement);
            BindProfileTarget(command, orchidId, photo);
            if (incoming is null)
                RemoveProfilePicture(command, orchidId, album, index);
            else
                ReplaceProfilePicture(command, incoming);

            // The new rows are private to this writer. Record both possible outcomes
            // before publishing any file, and leave the old original in place through COMMIT.
            CollectionFiles.RequireFile(_database);
            operation = RecordPictureChange(command, before, frame, incoming);
            if (incoming is not null)
            {
                StageOriginal(incoming);
                RequireOriginalDigest(Convert.ToHexString(incoming.Key), incoming.Digest);
            }
            CollectionFiles.RequireFile(_database);
            transaction.Commit();
        }
        catch
        {
            if (operation is not null)
                TryFinishPictureChange(connection, operation);
            throw;
        }

        return (true, !TryFinishPictureChange(connection, operation));
    }

    private static void RemoveProfilePicture(SqliteCommand command, long orchidId, List<ProfilePhoto> album, int index)
    {
        command.CommandText = """
            DELETE FROM photos
            WHERE id = $id AND orchid_id = $orchid AND event_id IS NULL AND file_key = $expected;
            """;
        if (command.ExecuteNonQuery() != 1)
            throw new IOException("Couldn’t remove the photo.");
        if (!album[index].Main || album.Count == 1)
            return;
        // The diary order and main choice were read under this same writer reservation.
        var next = album[(index + 1) % album.Count];
        if (!MarkMain(command, orchidId, next))
            throw new IOException("Couldn’t choose the next main photo.");
    }

    private IncomingPhoto PrepareReplacement(ReviewedPhoto source)
    {
        if (source.Digest is null)
            throw new IOException("Choose a readable photo.");
        var incoming = new IncomingPhoto(PhotoSource(source.Path), null, "", RandomNumberGenerator.GetBytes(16),
            Convert.FromHexString(source.Digest));
        var key = Convert.ToHexString(incoming.Key);
        RequireUnused(OriginalPath(key));
        RequireUnused(StagedPath(key));
        RequireUnused(PreviewPath(key));
        return incoming;
    }

    private static void ReplaceProfilePicture(SqliteCommand command, IncomingPhoto incoming)
    {
        command.CommandText = """
            UPDATE photos SET file_key = $key, sha256 = $digest, quarter_turns = 0,
                crop_x = NULL, crop_y = NULL, crop_width = NULL, crop_height = NULL
            WHERE id = $id AND orchid_id = $orchid AND event_id IS NULL AND file_key = $expected;
            """;
        command.Parameters.AddWithValue("$key", incoming.Key);
        command.Parameters.AddWithValue("$digest", incoming.Digest);
        if (command.ExecuteNonQuery() != 1)
            throw new IOException("Couldn’t replace the photo.");
    }

    private void RequireOriginalDigest(string key, ReadOnlySpan<byte> digest)
    {
        if (!digest.SequenceEqual(FileDigest(OriginalPath(key))))
            throw new IOException("The original has changed. Restore it and try again.");
    }
}
