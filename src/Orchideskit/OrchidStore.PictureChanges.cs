using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace Orchideskit;

public sealed partial class OrchidStore
{
    // A null event selects only the profile album. Event photos require a live event on this orchid.
    private const string PictureTarget = """
        WHERE id = $id AND orchid_id = $orchid AND event_id IS $event AND hex(file_key) = $expected
          AND ($event IS NULL OR EXISTS (
              SELECT 1 FROM events WHERE id = $event AND orchid_id = $orchid AND removed_at IS NULL))
        """;

    private static void BindPictureTarget(SqliteCommand command, long orchidId, long? eventId, long photoId, string key)
    {
        command.Parameters.Clear();
        command.Parameters.AddWithValue("$orchid", orchidId);
        command.Parameters.AddWithValue("$event", eventId.HasValue ? eventId.Value : DBNull.Value);
        command.Parameters.AddWithValue("$id", photoId);
        command.Parameters.AddWithValue("$expected", key);
    }

    private static PhotoFrame? ReadPictureTarget(SqliteCommand command)
    {
        const string query = $"""
            SELECT hex(file_key), hex(sha256), crop_x, crop_y, crop_width, crop_height, quarter_turns
            FROM photos
            {PictureTarget};
            """;
        command.CommandText = query;
        using var row = command.ExecuteReader();
        return row.Read() ? ReadFrame(row) : null;
    }

    private (bool Saved, bool CleanupPending) ChangePicture(long orchidId, long? eventId, long photoId, string key,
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
            var nextMain = eventId is null && replacement is null ? NextMainPhoto(command, orchidId, photoId) : null;
            BindPictureTarget(command, orchidId, eventId, photoId, key);
            var frame = ReadPictureTarget(command);
            if (frame is null)
                return (false, false);

            var before = CollectionState(command);
            var incoming = replacement is null ? null : PrepareReplacement(replacement);
            if (incoming is null)
                RemovePicture(command, orchidId, nextMain);
            else
                ReplacePicture(command, incoming);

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

    private static void RemovePicture(SqliteCommand command, long orchidId, ProfilePhoto? nextMain)
    {
        const string delete = "DELETE FROM photos " + PictureTarget + ";";
        command.CommandText = delete;
        if (command.ExecuteNonQuery() != 1)
            throw new IOException("Couldn’t remove the photo.");
        if (nextMain is not null && !MarkMain(command, orchidId, nextMain))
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

    private static void ReplacePicture(SqliteCommand command, IncomingPhoto incoming)
    {
        const string update = $"""
            UPDATE photos SET file_key = $key, sha256 = $digest, quarter_turns = 0,
                crop_x = NULL, crop_y = NULL, crop_width = NULL, crop_height = NULL
            {PictureTarget};
            """;
        command.CommandText = update;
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

    // Path-bound states before and after the edit, one previous recovery entry and,
    // for replacement only, one fresh import entry. No other file is in scope.
    private const int RemovalSize = StateSize * 2 + PreviousEntry;
    private const int ReplacementSize = RemovalSize + EntrySize;

    private string PictureOperation(byte[] bytes) =>
        Path.Combine(Staging, Convert.ToHexString(SHA256.HashData(bytes)) + ".change");

    private string RecordPictureChange(SqliteCommand command, byte[] before, PhotoFrame frame, IncomingPhoto? incoming)
    {
        var bytes = new byte[incoming is null ? RemovalSize : ReplacementSize];
        before.CopyTo(bytes, 0);
        CollectionState(command).CopyTo(bytes, StateSize);
        var previous = bytes.AsSpan(StateSize * 2, PreviousEntry);
        Convert.FromHexString(frame.Key).CopyTo(previous);
        Convert.FromHexString(frame.Digest).CopyTo(previous[16..]);
        var preview = PreviewPath(frame.Key);
        CollectionFiles.CheckPath(preview);
        if (File.Exists(preview))
        {
            var cached = CollectionFiles.ReadIfValidLength(preview, PhotoImage.MaximumBytes);
            // A foreign file at the expected path is not a verified preview.
            if (cached is not null && PhotoImage.Matches(cached, frame))
                SHA256.HashData(cached, previous[EntrySize..]);
        }
        if (incoming is not null)
        {
            incoming.Key.CopyTo(bytes, RemovalSize);
            incoming.Digest.CopyTo(bytes, RemovalSize + 16);
        }
        RequireOriginalDigest(frame.Key, previous[16..EntrySize]);
        var operation = PictureOperation(bytes);
        CollectionFiles.WriteNew(operation, bytes);
        return operation;
    }

    private bool TryFinishPictureChange(SqliteConnection connection, string operation)
    {
        try
        {
            // Reserve the writer again. COMMIT released it and another row could now own a key.
            CollectionFiles.RequireFile(_database);
            using var transaction = connection.BeginTransaction();
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            return TryReconcilePictureChange(command, operation);
        }
        catch (Exception error) when (PhotoFailure(error) || error is InvalidOperationException)
        {
            return false;
        }
    }

    private bool TryReconcilePictureChange(SqliteCommand command, string operation)
    {
        try
        {
            var bytes = CollectionFiles.Read(operation, ReplacementSize);
            if (bytes.Length is not (RemovalSize or ReplacementSize) ||
                !operation.Equals(PictureOperation(bytes), StringComparison.Ordinal))
                return false;

            var state = CollectionState(command);
            var previous = bytes.AsSpan(StateSize * 2, PreviousEntry);
            var fresh = bytes.AsSpan(RemovalSize);
            if (state.AsSpan().SequenceEqual(bytes.AsSpan(StateSize, StateSize)))
            {
                if (!Unclaimed(command, previous))
                    return false;
                if (!fresh.IsEmpty)
                    RequireOriginalDigest(Convert.ToHexString(fresh[..16]), fresh[16..]);
                if (!DiscardPrevious(previous))
                    return false;
            }
            else if (!state.AsSpan().SequenceEqual(bytes.AsSpan(0, StateSize)) ||
                !DiscardRolledBackPicture(command, fresh))
                return false;

            CollectionFiles.Delete(operation);
            return true;
        }
        catch (Exception error) when (PhotoFailure(error))
        {
            // A blocked cleanup can wait for the next valid open. Never replay the edit.
            return false;
        }
    }

    private static bool Unclaimed(SqliteCommand command, ReadOnlySpan<byte> entry)
    {
        command.Parameters.Clear();
        command.CommandText = "SELECT 1 FROM photos NOT INDEXED WHERE file_key = $key LIMIT 1;";
        command.Parameters.AddWithValue("$key", entry[..16].ToArray());
        return command.ExecuteScalar() is null;
    }

    private bool DiscardRolledBackPicture(SqliteCommand command, ReadOnlySpan<byte> fresh)
    {
        if (fresh.IsEmpty)
            return true;
        var key = Convert.ToHexString(fresh[..16]);
        return Unclaimed(command, fresh) && DeleteMatchingFile(OriginalPath(key), fresh[16..]) &&
            DeleteMatchingFile(StagedPath(key), fresh[16..]);
    }
}
