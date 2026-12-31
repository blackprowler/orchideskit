using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace Orchideskit;

public sealed partial class OrchidStore
{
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
