using System.IO.Compression;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Orchideskit;

public sealed partial class OrchidStore
{
    internal void CreatePortableBackup(string path, bool includePhotos, bool overwrite,
        Action? snapshotTaken = null, Action<string>? staged = null) =>
        PublishBackup(path, includePhotos, overwrite, staged, output => CaptureBackup(output, includePhotos, snapshotTaken));

    private void PublishBackup(string path, bool includePhotos, bool overwrite, Action<string>? staged,
        Func<Stream, BackupPayload> capture)
    {
        path = CollectionFiles.External(path);
        if (!overwrite && File.Exists(path))
            throw new IOException("Confirm replacement or choose another file.");

        var temporary = Path.Combine(Path.GetDirectoryName(path)!, $".orchideskit-{Guid.NewGuid():N}.part");
        var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            BackupPayload captured;
            using (output)
            {
                CollectionFiles.CheckBackupDestination(_database, path, temporary);
                captured = capture(output);
                output.Flush(flushToDisk: true);
            }

            staged?.Invoke(temporary);
            VerifyArchive(temporary, includePhotos, captured);
            CollectionFiles.RequireFile(_database);
            CollectionFiles.CheckBackupDestination(_database, path, temporary);
            CollectionFiles.Publish(temporary, path, overwrite);
        }
        catch (Exception error) when (error is not FileLinkException && PhotoFailure(error))
        {
            throw new IOException("Couldn’t back up the collection. Check the files and free space, then try again.", error);
        }
        finally
        {
            CollectionFiles.TryDelete(temporary);
        }
    }

    private BackupPayload CaptureBackup(Stream output, bool includePhotos, Action? snapshotTaken)
    {
        // Reserve the writer first. SQLite's backup API needs a separate reader while
        // this reservation blocks commits, including commits from other store instances.
        CollectionFiles.CheckDatabaseFiles(_database);
        using var writer = CollectionConnection();
        writer.Open();
        using var reservation = writer.BeginTransaction();
        return WriteBackup(output, includePhotos, snapshotTaken);
    }

    private BackupPayload WriteBackup(Stream output, bool includePhotos, Action? snapshotTaken)
    {
        using var snapshot = new PrivateSnapshot();
        TakeSnapshot(snapshot.Path, includePhotos);
        snapshotTaken?.Invoke();

        using var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
        var database = BackupArchive.WriteDatabase(zip, snapshot.Path);
        List<BackupPayload> entries = [database];
        if (includePhotos)
        {
            using var copy = SnapshotConnection(snapshot.Path, SqliteOpenMode.ReadOnly);
            copy.Open();
            using var command = copy.CreateCommand();
            foreach (var frame in BackupFrames(command))
                BackupArchive.WriteOriginal(zip, entries, frame, ReadOriginal(frame));
        }
        BackupArchive.WriteManifest(zip, includePhotos, entries);
        return database;
    }

    private void TakeSnapshot(string path, bool includePhotos)
    {
        using var source = CollectionConnection(SqliteOpenMode.ReadOnly);
        source.Open();
        using var check = source.CreateCommand();
        RequirePortableSchema(check);
        if (includePhotos)
            ValidatePhotoReferences(check);
        CollectionFiles.CheckPath(path);
        File.Open(path, FileMode.CreateNew).Dispose();
        using var copy = SnapshotConnection(path, SqliteOpenMode.ReadWrite);
        copy.Open();
        using var command = copy.CreateCommand();
        if (includePhotos)
        {
            source.BackupDatabase(copy);
            // Make the single payload self-contained even when the source uses WAL.
            command.CommandText = "PRAGMA journal_mode = DELETE;";
            if (command.ExecuteScalar() as string != "delete")
                throw new IOException("Couldn’t finish the database snapshot.");
            return;
        }

        // Take the online snapshot into SQLite's private temporary database. Only the
        // named plant and history columns ever enter the clean file sent to the ZIP.
        Migrate(copy);
        command.CommandText = "ATTACH DATABASE '' AS saved;";
        command.ExecuteNonQuery();
        source.BackupDatabase(copy, "saved", "main");
        using var transaction = copy.BeginTransaction();
        command.Transaction = transaction;
        CopyCollectionRows(command);
        transaction.Commit();
    }

    internal void ValidatePortableBackup(string path, bool includePhotos)
    {
        path = CollectionFiles.External(path);
        if (CollectionFiles.SamePath(path, _database))
            throw new IOException("Choose a backup separate from the current collection.");
        VerifyArchive(path, includePhotos, captured: null);
    }

    private static void VerifyArchive(string path, bool includePhotos, BackupPayload? captured)
    {
        try
        {
            CollectionFiles.RequireFile(path);
            using var stream = File.OpenRead(path);
            using var snapshot = new PrivateSnapshot();
            ReadArchive(stream, snapshot.Path, includePhotos, captured);
        }
        catch (Exception error) when (error is SqliteException or InvalidDataException or JsonException or
            UnauthorizedAccessException or NotSupportedException or ArgumentException or InvalidOperationException or OverflowException)
        {
            throw new IOException("Couldn’t read this portable backup. Check the file and try again.", error);
        }
    }

    private static bool ReadArchive(FileStream stream, string database, bool? expectedMode, BackupPayload? captured)
    {
        using var zip = BackupArchive.Open(stream);
        var (includePhotos, inventory) = BackupArchive.ReadManifest(zip, expectedMode);
        BackupArchive.ReadDatabase(zip, inventory, database, captured);
        using var copy = SnapshotConnection(database, SqliteOpenMode.ReadOnly);
        copy.Open();
        using var command = copy.CreateCommand();
        ValidateSnapshot(command, includePhotos, new FileInfo(database).Length);
        foreach (var frame in BackupFrames(command))
            BackupArchive.ValidateOriginal(zip, inventory, frame);
        if (inventory.Count != 0)
            throw new IOException("The backup contains unexpected files.");
        return includePhotos;
    }

    private static void RequirePortableSchema(SqliteCommand command)
    {
        command.CommandText = "PRAGMA trusted_schema = OFF;";
        command.ExecuteNonQuery();
        command.CommandText = "PRAGMA user_version;";
        if (command.ExecuteScalar() is not CurrentVersion)
            throw new IOException("Unsupported portable backup database version.");
        ValidateTableList(command, CurrentVersion);
        ValidateCollectionTables(command, allowPestControl: true);
        ValidatePhotoTable(command);
    }

    private static void ValidateSnapshot(SqliteCommand command, bool includePhotos, long length)
    {
        RequirePortableSchema(command);
        command.CommandText = "SELECT page_size * page_count FROM pragma_page_size, pragma_page_count;";
        if ((long)command.ExecuteScalar()! != length)
            throw new IOException("Unexpected database length.");
        ValidateBackupIntegrity(command);
        ValidateBackupValues(command);
        if (includePhotos)
        {
            ValidatePhotoReferences(command);
            return;
        }

        command.CommandText = """
            SELECT 1 FROM photos NOT INDEXED
            UNION ALL SELECT 1 FROM sqlite_sequence WHERE name = 'photos' AND seq > 0
            UNION ALL SELECT 1 FROM pragma_freelist_count WHERE freelist_count <> 0 LIMIT 1;
            """;
        if (command.ExecuteScalar() is not null)
            throw new IOException("A photo-free backup must have clean, empty albums.");
    }

    private static void ValidatePhotoReferences(SqliteCommand command)
    {
        // Verify the relations even if a supplied table omitted its CHECKs or foreign keys.
        command.CommandText = """
            SELECT 1 FROM photos AS p NOT INDEXED
            WHERE NOT EXISTS (SELECT 1 FROM orchids WHERE id = p.orchid_id)
               OR length(file_key) <> 16 OR length(sha256) <> 32
               OR (event_id IS NOT NULL AND (profile_date IS NOT NULL OR main_for IS NOT NULL
                   OR NOT EXISTS (SELECT 1 FROM events WHERE id = p.event_id AND orchid_id = p.orchid_id)))
               OR main_for <> orchid_id OR quarter_turns NOT BETWEEN 0 AND 3
               OR (crop_x IS NULL) <> (crop_y IS NULL) OR (crop_x IS NULL) <> (crop_width IS NULL)
               OR (crop_x IS NULL) <> (crop_height IS NULL)
            UNION ALL
            SELECT 1 FROM photos WHERE main_for IS NOT NULL GROUP BY main_for HAVING count(*) > 1
            LIMIT 1;
            """;
        if (command.ExecuteScalar() is not null)
            throw new IOException("Invalid photo details or album links.");
    }

    private static IEnumerable<PhotoFrame> BackupFrames(SqliteCommand command)
    {
        command.CommandText = """
            SELECT hex(file_key), hex(sha256), crop_x, crop_y, crop_width, crop_height, quarter_turns, profile_date
            FROM photos NOT INDEXED;
            """;
        var today = DateOnly.FromDateTime(DateTime.Today);
        using var rows = command.ExecuteReader();
        while (rows.Read())
        {
            if (!rows.IsDBNull(7) && !Orchid.IsValidEventDate(rows.GetString(7), today))
                throw new IOException("Invalid profile photo date.");
            yield return ReadFrame(rows);
        }
    }

    private static SqliteConnection SnapshotConnection(string path, SqliteOpenMode mode)
    {
        CollectionFiles.CheckDatabaseFiles(path);
        var options = new SqliteConnectionStringBuilder { DataSource = path, Mode = mode, Pooling = false };
        return new SqliteConnection(options.ToString());
    }

    private sealed class PrivateSnapshot : IDisposable
    {
        private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("orchideskit-backup-");
        internal string Path => System.IO.Path.Combine(_folder.FullName, "collection.db");

        public void Dispose()
        {
            // SQLite can create sidecars even on a read-only open of a WAL snapshot.
            CollectionFiles.Delete(Path + "-journal");
            CollectionFiles.Delete(Path + "-wal");
            CollectionFiles.Delete(Path + "-shm");
            CollectionFiles.Delete(Path);
            _folder.Delete();
        }
    }
}
