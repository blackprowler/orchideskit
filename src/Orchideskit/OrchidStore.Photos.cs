using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace Orchideskit;

public sealed partial class OrchidStore
{
    private sealed record IncomingPhoto(string Path, string? Date, string Caption, byte[] Key, byte[] Digest);

    private string OriginalPath(string key) => Path.Combine(_files, "Photos", "Originals", key);
    private string PreviewPath(string key) => Path.Combine(_files, "Photos", "Optimized", key + ".jpg");
    private string Staging => Path.Combine(_files, "Staging");

    private string PhotoSource(string path)
    {
        var source = CollectionFiles.External(path);
        // Never open the live database as a photo while SQLite holds a writer lock.
        if (CollectionFiles.SamePath(source, _database))
            throw new IOException("Choose a picture outside the collection.");
        return source;
    }

    private static bool PhotoFailure(Exception error) =>
        error is IOException or UnauthorizedAccessException or SqliteException or NotSupportedException;

    internal (string Path, string? CaptureDate, bool Duplicate, string? Problem)[] InspectPhotos(
        long orchidId, long? eventId, string[] paths)
    {
        using var connection = CollectionConnection();
        connection.Open();
        using var command = connection.CreateCommand();
        RequireAlbum(command, orchidId, eventId);
        // The digest covers every original byte, including metadata. Events share one album.
        command.CommandText = """
            SELECT hex(sha256) FROM photos
            WHERE orchid_id = $orchid AND (event_id IS NULL) = ($event IS NULL);
            """;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
                seen.Add(reader.GetString(0));
        }

        var review = new (string, string?, bool, string?)[paths.Length];
        for (var index = 0; index < paths.Length; index++)
        {
            var path = paths[index];
            try
            {
                var bytes = CollectionFiles.Read(PhotoSource(path), PhotoImage.MaximumBytes);
                var capture = PhotoImage.Inspect(bytes);
                var duplicate = !seen.Add(Convert.ToHexString(SHA256.HashData(bytes)));
                review[index] = (path, eventId is null ? capture : null, duplicate, null);
            }
            catch (Exception error) when (PhotoFailure(error) || error is ArgumentException or InvalidOperationException)
            {
                review[index] = (path, null, false, FileLinkException.Guidance(error) ??
                    "Couldn’t read this picture. Choose a smaller or complete JPEG, PNG or WebP file.");
            }
        }
        return review;
    }

    private static void RequireAlbum(SqliteCommand command, long orchidId, long? eventId)
    {
        command.CommandText = """
            SELECT 1 FROM orchids WHERE id = $orchid AND ($event IS NULL OR EXISTS (
                SELECT 1 FROM events WHERE id = $event AND orchid_id = $orchid AND removed_at IS NULL));
            """;
        command.Parameters.AddWithValue("$orchid", orchidId);
        command.Parameters.AddWithValue("$event", eventId.HasValue ? eventId.Value : DBNull.Value);
        if (command.ExecuteScalar() is null)
            throw new ArgumentException("Choose a saved orchid and an event belonging to it.", nameof(orchidId));
    }

    internal long[] ImportPhotos(long orchidId, long? eventId,
        (string Path, string? ProfileDate, string Caption)[] files, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var today = DateOnly.FromDateTime(DateTime.Today);
        if (files.Any(file => !Orchid.IsValidEventDate(file.ProfileDate, today) ||
            (eventId is not null && file.ProfileDate is not null)))
            throw new ArgumentException("Choose a valid date no later than today for profile photos only.", nameof(files));
        if (files.Length == 0)
            return [];

        long[] ids;
        try
        {
            ids = SavePhotos(orchidId, eventId, files, cancellationToken);
        }
        catch (Exception error) when (error is not FileLinkException && PhotoFailure(error))
        {
            throw new IOException("Couldn’t save the photos. Check the source files, folder access and free space, then try again.", error);
        }

        // COMMIT acknowledges the selection. Nothing after it should invite a second import.
        foreach (var id in ids)
        {
            try
            {
                PreparePhotoPreview(id)();
            }
            catch (Exception error) when (PhotoFailure(error) || error is ArgumentException or InvalidOperationException)
            {
                // A missing display copy is retried when the photo is next viewed.
            }
        }
        return ids;
    }

    private long[] SavePhotos(long orchidId, long? eventId,
        (string Path, string? ProfileDate, string Caption)[] files, CancellationToken cancellationToken)
    {
        using var connection = CollectionConnection();
        connection.Open();
        string? operation = null;
        var ids = new long[files.Length];
        try
        {
            // Reserve SQLite's writer through staging. Recovery checks the albums under the same lock.
            using var transaction = connection.BeginTransaction();
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            RequireAlbum(command, orchidId, eventId);
            var incoming = files.Select(file =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                var path = PhotoSource(file.Path);
                var bytes = CollectionFiles.Read(path, PhotoImage.MaximumBytes);
                PhotoImage.Inspect(bytes);
                return new IncomingPhoto(path, file.ProfileDate, file.Caption, RandomNumberGenerator.GetBytes(16), SHA256.HashData(bytes));
            }).ToArray();

            CollectionFiles.RequireFile(_database);
            operation = RecordImport(command, incoming);
            foreach (var photo in incoming)
            {
                cancellationToken.ThrowIfCancellationRequested();
                StageOriginal(photo);
            }
            CollectionFiles.RequireFile(_database);
            PreparePhotoInsert(command);
            for (var index = 0; index < incoming.Length; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ids[index] = InsertPhoto(command, incoming[index]);
            }
            cancellationToken.ThrowIfCancellationRequested();
            transaction.Commit();
        }
        catch
        {
            // Dispose the transaction first. Even a failed COMMIT must be resolved from SQLite.
            if (operation is not null)
                TryReconcile(connection);
            throw;
        }

        CollectionFiles.TryDelete(operation);
        return ids;
    }

    private void StageOriginal(IncomingPhoto photo)
    {
        var bytes = CollectionFiles.Read(photo.Path, PhotoImage.MaximumBytes);
        if (!SHA256.HashData(bytes).AsSpan().SequenceEqual(photo.Digest))
            throw new IOException("The selected picture changed during import.");
        SaveOriginal(Convert.ToHexString(photo.Key), bytes);
    }

    private void SaveOriginal(string key, byte[] bytes)
    {
        var original = OriginalPath(key);
        var temporary = StagedPath(key);
        CollectionFiles.WriteNew(temporary, bytes);
        CollectionFiles.CheckPath(original);
        Directory.CreateDirectory(Path.GetDirectoryName(original)!);
        CollectionFiles.Publish(temporary, original);
    }

    private static void PreparePhotoInsert(SqliteCommand command)
    {
        command.CommandText = """
            INSERT INTO photos (orchid_id, event_id, profile_date, caption, main_for, file_key, sha256)
            VALUES ($orchid, $event, $date, $caption,
                CASE WHEN $event IS NULL AND NOT EXISTS (
                    SELECT 1 FROM photos WHERE orchid_id = $orchid AND event_id IS NULL)
                THEN $orchid END, $key, $digest)
            RETURNING id;
            """;
        command.Parameters.Add("$date", SqliteType.Text);
        command.Parameters.Add("$caption", SqliteType.Text);
        command.Parameters.Add("$key", SqliteType.Blob);
        command.Parameters.Add("$digest", SqliteType.Blob);
    }

    private static long InsertPhoto(SqliteCommand command, IncomingPhoto photo)
    {
        command.Parameters["$date"].Value = (object?)photo.Date ?? DBNull.Value;
        command.Parameters["$caption"].Value = photo.Caption;
        command.Parameters["$key"].Value = photo.Key;
        command.Parameters["$digest"].Value = photo.Digest;
        return command.ExecuteScalar() is long saved ? saved : throw new IOException("The photo could not be saved.");
    }
}
