using Microsoft.Data.Sqlite;

namespace Orchideskit;

public sealed partial class OrchidStore
{
    // At damaged startup there is no usable live connection. Only the temporary
    // replacement is opened read/write. Its originals belong to the final path.
    private OrchidStore(string database, string files)
    {
        _database = database;
        _files = files;
    }

    internal static string RecoverDamaged(string databasePath, RecoveryPlan review)
    {
        var database = CollectionFiles.External(databasePath);
        var damaged = new OrchidStore(database, database + ".files");
        using var snapshot = new PrivateSnapshot();
        var source = ReadRecovery(review.Path, database, snapshot.Path);
        RequireReviewedSource(source, review);
        RequireDamaged(database);
        var preserved = damaged.PreserveForRepair(missing: null);
        damaged.ReplaceDamaged(snapshot.Path, source, preserved);
        return preserved;
    }

    private static void RequireDamaged(string database)
    {
        CollectionFiles.CheckDatabaseFiles(database);
        // Even a read-only SQLite connection may create WAL sidecars. Check again
        // after closing it and never publish over a healthy collection.
        if (!IsDamaged(database) || CollectionFiles.HasJournal(database))
            throw new IOException("Cannot safely replace the current collection.");
    }

    private void ReplaceDamaged(string snapshot, RecoveryPlan source, string preserved)
    {
        CollectionFiles.CheckPath(Staging, directory: true);
        Directory.CreateDirectory(Staging);
        var temporary = Path.Combine(Staging, $"{Guid.NewGuid():N}.db");
        File.Open(temporary, FileMode.CreateNew).Dispose();
        string? operation = null;
        try
        {
            using (var connection = SnapshotConnection(temporary, SqliteOpenMode.ReadWrite))
            {
                connection.Open();
                Migrate(connection);
                AttachSnapshot(connection, snapshot);
                using var transaction = connection.BeginTransaction();
                using var command = connection.CreateCommand();
                command.Transaction = transaction;
                CopyRecoveryRows(command);
                operation = RecordRecovery(command, (new byte[StateSize], []));
                if (source.IncludePhotos)
                    StageRecovery(command, source);
                RequireStagedOriginals(command);
                transaction.Commit();
            }

            RequireDamaged(_database);
            RequireUnchangedSource(source);
            CollectionFiles.RequireFile(temporary);
            if (CollectionFiles.HasJournal(temporary) || !FileDigest(_database).AsSpan().SequenceEqual(FileDigest(preserved)))
                throw new IOException("The damaged collection changed during recovery.");
            File.Replace(temporary, _database, null);
        }
        catch
        {
            // Until the atomic swap, the old database and all its files remain in place.
            if (operation is not null && File.Exists(temporary))
                TryDiscardDamagedStaging(operation);
            throw;
        }
        finally
        {
            CollectionFiles.TryDelete(temporary);
        }
    }

    private void TryDiscardDamagedStaging(string operation)
    {
        try
        {
            var bytes = ReadRecoveryOperation(operation);
            if (bytes is not null && DiscardReplacement(bytes, RecoveryHeader))
                CollectionFiles.Delete(operation);
        }
        catch (Exception error) when (PhotoFailure(error))
        {
            // Keep the journal if the files could not be identified and removed safely.
        }
    }

    private string PreserveForRepair(string? missing)
    {
        var damaged = missing is null;
        var folder = RecoveryFolder(Path.GetDirectoryName(_database)!);
        var label = damaged ? "Damaged" : "Incomplete";
        var preserved = Path.Combine(folder, $"{label}-{Guid.NewGuid():N}.db");
        var temporary = preserved + ".part";
        var files = new List<string>();
        try
        {
            if (damaged)
                CopyForRepair(_database, temporary);
            else
                TakeSnapshot(temporary, includePhotos: true);
            CopySurvivors(preserved + ".files", files);
            if (missing is not null)
                VerifyIncompleteDiary(temporary, preserved + ".files", missing);
            CollectionFiles.Publish(temporary, preserved);
            return preserved;
        }
        catch
        {
            foreach (var file in files)
                CollectionFiles.TryDelete(file);
            throw;
        }
        finally
        {
            CollectionFiles.TryDelete(temporary);
        }
    }

    private void CopySurvivors(string destination, List<string> files)
    {
        CollectionFiles.CheckPath(_files, directory: true);
        if (!Directory.Exists(_files))
            return;

        var pending = new Stack<string>();
        pending.Push(_files);
        while (pending.TryPop(out var folder))
        {
            CollectionFiles.CheckPath(folder, directory: true);
            var target = CollectionFiles.SamePath(_files, folder)
                ? destination
                : Path.Combine(destination, Path.GetRelativePath(_files, folder));
            CollectionFiles.CheckPath(target, directory: true);
            Directory.CreateDirectory(target);
            foreach (var entry in Directory.EnumerateFileSystemEntries(folder))
            {
                if ((File.GetAttributes(entry) & FileAttributes.Directory) != 0)
                    pending.Push(entry);
                else
                {
                    var path = Path.Combine(target, Path.GetFileName(entry));
                    CopyForRepair(entry, path);
                    files.Add(path);
                }
            }
        }
    }

    private static void CopyForRepair(string source, string destination)
    {
        CollectionFiles.RequireFile(source);
        CollectionFiles.CheckPath(destination);
        using var input = File.OpenRead(source);
        var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (output)
            {
                input.CopyTo(output);
                output.Flush(flushToDisk: true);
            }
            if (!FileDigest(source).AsSpan().SequenceEqual(FileDigest(destination)))
                throw new IOException("The files changed while being preserved for repair.");
        }
        catch
        {
            CollectionFiles.TryDelete(destination);
            throw;
        }
    }

    private void VerifyIncompleteDiary(string database, string folder, string missing)
    {
        using var connection = SnapshotConnection(database, SqliteOpenMode.ReadOnly);
        connection.Open();
        using var command = connection.CreateCommand();
        ValidateSnapshot(command, true, new FileInfo(database).Length);
        var preserved = new OrchidStore(database, folder);
        if (preserved.MissingOriginals(command) != missing || MissingOriginals(command) != missing)
            throw new IOException("The missing pictures changed. Review the collection and try again.");
        foreach (var frame in BackupFrames(command))
        {
            var live = OriginalPath(frame.Key);
            CollectionFiles.CheckPath(live);
            if (File.Exists(live))
                PhotoImage.ValidateOriginal(preserved.ReadOriginal(frame), frame);
        }
    }
}
