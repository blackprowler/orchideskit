using System.Buffers.Binary;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace Orchideskit;

public sealed partial class OrchidStore
{
    // Two path-bound collection fingerprints and the length of the old inventory.
    // Old entries include the digest of the cached preview (which can predate an edit).
    // New entries use the import layout. No journal supplies a pathname.
    private const int RecoveryHeader = StateSize * 2 + sizeof(int);
    private const int PreviousEntry = EntrySize + StateSize;

    private string RecoveryOperation(byte[] bytes) =>
        Path.Combine(Staging, Convert.ToHexString(SHA256.HashData(bytes)) + ".recovery");

    private (byte[] State, byte[] Inventory) PreviousFiles(SqliteCommand command)
    {
        var state = CollectionState(command);
        using var inventory = new MemoryStream();
        foreach (var frame in BackupFrames(command))
        {
            if (inventory.Length + PreviousEntry > MaxOperationBytes)
                throw new IOException("Too many originals to replace safely.");
            inventory.Write(Convert.FromHexString(frame.Key));
            inventory.Write(Convert.FromHexString(frame.Digest));
            var preview = PreviewPath(frame.Key);
            CollectionFiles.CheckPath(preview);
            inventory.Write(File.Exists(preview) ? FileDigest(preview) : new byte[StateSize]);
        }
        return (state, inventory.ToArray());
    }

    private static byte[] FileDigest(string path)
    {
        CollectionFiles.RequireFile(path);
        using var input = File.OpenRead(path);
        return SHA256.HashData(input);
    }

    private string? RecordRecovery(SqliteCommand command, (byte[] State, byte[] Inventory) previous)
    {
        command.CommandText = "SELECT count(*) FROM main.photos;";
        var count = (long)command.ExecuteScalar()!;
        if (count == 0 && previous.Inventory.Length == 0)
            return null;
        var start = RecoveryHeader + previous.Inventory.Length;
        if (count > (MaxOperationBytes - start) / EntrySize)
            throw new IOException("Too many originals to replace safely.");
        var bytes = new byte[start + count * EntrySize];
        previous.State.CopyTo(bytes, 0);
        CollectionState(command).CopyTo(bytes, StateSize);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(2 * StateSize), previous.Inventory.Length);
        previous.Inventory.CopyTo(bytes, RecoveryHeader);
        foreach (var frame in BackupFrames(command))
        {
            RequireUnused(OriginalPath(frame.Key));
            RequireUnused(StagedPath(frame.Key));
            RequireUnused(PreviewPath(frame.Key));
            Convert.FromHexString(frame.Key).CopyTo(bytes, start);
            Convert.FromHexString(frame.Digest).CopyTo(bytes, start + 16);
            start += EntrySize;
        }
        var path = RecoveryOperation(bytes);
        CollectionFiles.WriteNew(path, bytes);
        return path;
    }

    private void StageRecovery(SqliteCommand command, RecoveryPlan source)
    {
        CollectionFiles.RequireFile(source.Path);
        using var stream = File.OpenRead(source.Path);
        using var zip = BackupArchive.Open(stream);
        command.CommandText = """
            SELECT hex(saved.photos.file_key), hex(saved.photos.sha256), saved.photos.crop_x,
                saved.photos.crop_y, saved.photos.crop_width, saved.photos.crop_height, saved.photos.quarter_turns,
                hex(main.photos.file_key)
            FROM saved.photos JOIN main.photos ON main.photos.id = saved.photos.id;
            """;
        using var rows = command.ExecuteReader();
        while (rows.Read())
            SaveOriginal(rows.GetString(7), BackupArchive.ReadOriginal(zip, ReadFrame(rows)));
    }

    private void RequireStagedOriginals(SqliteCommand command)
    {
        // Check the final names under the writer reservation, including link counts.
        foreach (var frame in BackupFrames(command))
        {
            if (Convert.ToHexString(FileDigest(OriginalPath(frame.Key))) != frame.Digest)
                throw new IOException("A staged original changed. Check the collection and try again.");
        }
    }

    private void ReconcileRecovery(SqliteCommand command, string operation)
    {
        var bytes = ReadRecoveryOperation(operation);
        if (bytes is null)
            return;

        var state = CollectionState(command);
        var end = RecoveryHeader + BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(2 * StateSize));
        if (state.AsSpan().SequenceEqual(bytes.AsSpan(StateSize, StateSize)))
        {
            for (var offset = RecoveryHeader; offset < end; offset += PreviousEntry)
                if (!DiscardPrevious(bytes.AsSpan(offset, PreviousEntry)))
                    return;
        }
        else if (state.AsSpan().SequenceEqual(bytes.AsSpan(0, StateSize)))
        {
            if (!DiscardReplacement(bytes, end))
                return;
        }
        else
            return;
        CollectionFiles.Delete(operation);
    }

    private byte[]? ReadRecoveryOperation(string operation)
    {
        CollectionFiles.RequireFile(operation);
        if (new FileInfo(operation).Length is <= RecoveryHeader or > MaxOperationBytes)
            return null;
        var bytes = CollectionFiles.Read(operation, MaxOperationBytes);
        if (bytes.Length <= RecoveryHeader || !operation.Equals(RecoveryOperation(bytes), StringComparison.Ordinal))
            return null;
        var oldSize = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(2 * StateSize));
        if (oldSize < 0 || oldSize > bytes.Length - RecoveryHeader || oldSize % PreviousEntry != 0 ||
            (bytes.Length - RecoveryHeader - oldSize) % EntrySize != 0)
            return null;
        return bytes;
    }

    private bool DiscardPrevious(ReadOnlySpan<byte> entry)
    {
        var key = Convert.ToHexString(entry[..16]);
        return DeleteMatchingFile(OriginalPath(key), entry[16..EntrySize]) &&
            DeleteMatchingFile(PreviewPath(key), entry[EntrySize..]);
    }

    private static bool DeleteMatchingFile(string path, ReadOnlySpan<byte> digest)
    {
        CollectionFiles.CheckPath(path);
        if (!File.Exists(path))
            return true;
        if (!digest.SequenceEqual(FileDigest(path)))
            return false;
        CollectionFiles.Delete(path);
        return true;
    }

    private bool DiscardReplacement(byte[] bytes, int start)
    {
        for (var offset = start; offset < bytes.Length; offset += EntrySize)
            if (!DiscardAbandoned(bytes.AsSpan(offset, EntrySize)))
                return false;
        return true;
    }
}
