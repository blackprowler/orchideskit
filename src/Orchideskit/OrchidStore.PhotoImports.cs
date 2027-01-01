using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;

namespace Orchideskit;

public sealed partial class OrchidStore
{
    // Imports append only. The first 32 bytes bind the operation to the previous collection
    // (including its old keys). Each remaining record is a fresh 16-byte key and 32-byte digest.
    // The operation filename checks the entire record. Never accept paths from a journal.
    private const int StateSize = 32;
    private const int EntrySize = 16 + 32;
    private const int MaxOperationBytes = 16 * 1024 * 1024;

    private string OperationPath(byte[] bytes) =>
        Path.Combine(Staging, Convert.ToHexString(SHA256.HashData(bytes)) + ".import");

    private string StagedPath(string key) => Path.Combine(Staging, key + ".part");

    private static void RequireUnused(string path)
    {
        CollectionFiles.CheckPath(path);
        if (File.Exists(path) || Directory.Exists(path))
            throw new IOException("The new photo path is already in use.");
    }

    private string RecordImport(SqliteCommand command, IncomingPhoto[] incoming)
    {
        if (incoming.Length > (MaxOperationBytes - StateSize) / EntrySize)
            throw new IOException("Choose fewer pictures at a time.");
        var bytes = new byte[StateSize + incoming.Length * EntrySize];
        CollectionState(command).CopyTo(bytes, 0);
        var offset = StateSize;
        foreach (var photo in incoming)
        {
            var key = Convert.ToHexString(photo.Key);
            RequireUnused(OriginalPath(key));
            RequireUnused(StagedPath(key));
            photo.Key.CopyTo(bytes, offset);
            photo.Digest.CopyTo(bytes, offset + 16);
            offset += EntrySize;
        }
        var path = OperationPath(bytes);
        CollectionFiles.WriteNew(path, bytes);
        return path;
    }

    private byte[] CollectionState(SqliteCommand command)
    {
        // Hash logical rows in stable order. Opening the live database as a plain file would
        // miss WAL changes and can interfere with SQLite's POSIX locks.
        command.CommandText = """
            SELECT json_array('orchid', id, name, notes, seller, purchase_price_cents,
                acquisition_date, classification, division_id) FROM orchids ORDER BY id;
            SELECT json_array('archive', id, orchid_id, reason, event_date, note, recorded_on, restored_on)
                FROM archives ORDER BY id;
            SELECT json_array('event', id, orchid_id, kind, event_date, note, fertilizer,
                recorded_at, session_id, removed_at) FROM events ORDER BY id;
            SELECT json_array('photo', id, orchid_id, event_id, profile_date, caption, main_for,
                hex(file_key), hex(sha256), crop_x, crop_y, crop_width, crop_height, quarter_turns)
                FROM photos ORDER BY id;
            """;
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(Encoding.UTF8.GetBytes(_files));
        using var rows = command.ExecuteReader();
        do
        {
            while (rows.Read())
                hash.AppendData(Encoding.UTF8.GetBytes(rows.GetString(0)));
        } while (rows.NextResult());
        return hash.GetHashAndReset();
    }

    private void TryReconcile(SqliteConnection connection, string? recovery = null)
    {
        try
        {
            ReconcilePhotoFiles(connection, recovery);
        }
        catch (Exception error) when (PhotoFailure(error))
        {
            // Keep the operation for a later open and report the original failure.
        }
    }

    private void ReconcilePhotoFiles(SqliteConnection connection, string? recovery = null)
    {
        if (!Directory.Exists(Staging))
            return;

        CollectionFiles.RequireFile(_database);
        using var transaction = connection.BeginTransaction();
        CollectionFiles.CheckPath(Staging, directory: true);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        ReconcileStaging(command, importsOnly: false, recovery);
    }

    private void ReconcileSessionImports(SqliteCommand command)
    {
        // A blocked rollback can leave originals whose ownership depends on the pre-session
        // rows. Retry under the session writer before those rows change, even on a plain save.
        CollectionFiles.CheckPath(Staging, directory: true);
        if (!Directory.Exists(Staging))
            return;

        CollectionFiles.RequireFile(_database);
        ReconcileStaging(command, importsOnly: true);
        command.Parameters.Clear();
    }

    private void ReconcileStaging(SqliteCommand command, bool importsOnly, string? recovery = null)
    {
        string[] OtherJournals(string pattern) => importsOnly ? [] : Directory.GetFiles(Staging, pattern);

        var operations = Directory.GetFiles(Staging, "*.import");
        var previews = OtherJournals("*.preview");
        var replacements = OtherJournals("*.recovery");
        var changes = OtherJournals("*.change");
        if (operations.Length == 0 && previews.Length == 0 && replacements.Length == 0 && changes.Length == 0)
            return;

        ValidateCollectionTables(command, allowPestControl: true);
        ValidateBackupIntegrity(command);
        command.CommandText = "SELECT 1 FROM orchids LIMIT 1;";
        if (command.ExecuteScalar() is null)
        {
            // Only the writer handling this operation can establish that an empty
            // collection belongs to it. Never infer ownership just from an empty reopen.
            if (recovery is not null)
                ReconcileRecovery(command, recovery);
            if (operations.Length == 0)
                return;
            throw new IOException("Keep the photo files safe. The collection for this import is unavailable.");
        }

        if (previews.Length > 0)
            DiscardStagedPreviews(command, previews);
        foreach (var operation in operations)
            ReconcileImport(command, operation);
        foreach (var replacement in replacements)
            ReconcileRecovery(command, replacement);
        foreach (var change in changes)
            TryReconcilePictureChange(command, change);
    }

    private void ReconcileImport(SqliteCommand command, string operation)
    {
        CollectionFiles.CheckPath(operation);
        if (new FileInfo(operation).Length is <= StateSize or > MaxOperationBytes)
            return;
        var bytes = CollectionFiles.Read(operation, MaxOperationBytes);
        if ((bytes.Length - StateSize) % EntrySize != 0 ||
            !operation.Equals(OperationPath(bytes), StringComparison.Ordinal))
            return;

        command.Parameters.Clear();
        command.CommandText = "SELECT hex(sha256) FROM photos WHERE file_key = $key;";
        var key = command.Parameters.Add("$key", SqliteType.Blob);
        var matches = 0;
        for (var offset = StateSize; offset < bytes.Length; offset += EntrySize)
        {
            key.Value = bytes.AsSpan(offset, 16).ToArray();
            if (command.ExecuteScalar() is not string digest)
                continue;
            if (digest != Convert.ToHexString(bytes.AsSpan(offset + 16, 32)))
                return;
            matches++;
        }
        command.Parameters.Clear();
        if (matches == (bytes.Length - StateSize) / EntrySize)
        {
            CollectionFiles.Delete(operation);
            return;
        }

        // A partial match, a different collection or a modified original proves nothing.
        if (matches != 0 || !bytes.AsSpan(0, StateSize).SequenceEqual(CollectionState(command)))
            return;
        for (var offset = StateSize; offset < bytes.Length; offset += EntrySize)
            if (!DiscardAbandoned(bytes.AsSpan(offset, EntrySize)))
                return;
        CollectionFiles.Delete(operation);
    }

    private bool DiscardAbandoned(ReadOnlySpan<byte> entry)
    {
        var key = Convert.ToHexString(entry[..16]);
        var original = OriginalPath(key);
        CollectionFiles.CheckPath(original);
        if (File.Exists(original))
        {
            var bytes = CollectionFiles.Read(original, PhotoImage.MaximumBytes);
            if (!entry[16..].SequenceEqual(SHA256.HashData(bytes)))
                return false;
            CollectionFiles.Delete(original);
        }
        // This reserved staging path was vacant when journalled. It may hold a partial write.
        CollectionFiles.Delete(StagedPath(key));
        return true;
    }
}
