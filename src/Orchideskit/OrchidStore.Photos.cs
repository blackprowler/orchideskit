using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace Orchideskit;

internal sealed record ReviewedPhoto(string Path, string? CaptureDate, bool Duplicate, string? Problem, string? Digest)
{
    internal byte[]? Thumbnail { get; init; }
}

internal sealed record PhotoImport(string Path, string? ProfileDate, string Caption, string? Digest);

internal sealed record ProfilePhoto(long Id, string? Date, string Caption, string Key, bool Main);

internal sealed class PhotoChangedException(string path, byte[] digest)
    : IOException($"“{Path.GetFileName(path)}” changed after review. Cancel and choose the photos again.")
{
    internal string SourcePath { get; } = path;
    internal string ReviewedDigest { get; } = Convert.ToHexString(digest);
}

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

    internal List<ProfilePhoto> ProfilePhotos(long orchidId)
    {
        using var connection = CollectionConnection();
        connection.Open();
        using var command = connection.CreateCommand();
        return ReadProfilePhotos(command, orchidId);
    }

    private static List<ProfilePhoto> ReadProfilePhotos(SqliteCommand command, long orchidId)
    {
        command.CommandText = """
            SELECT id, profile_date, caption, hex(file_key), main_for IS NOT NULL FROM photos
            WHERE orchid_id = $orchid AND event_id IS NULL
            ORDER BY profile_date DESC, id;
            """;
        command.Parameters.AddWithValue("$orchid", orchidId);
        using var rows = command.ExecuteReader();
        var photos = new List<ProfilePhoto>();
        while (rows.Read())
            photos.Add(new(rows.GetInt64(0), rows.IsDBNull(1) ? null : rows.GetString(1), rows.GetString(2),
                rows.GetString(3), rows.GetBoolean(4)));
        return photos;
    }

    internal bool SaveProfilePhoto(long orchidId, ProfilePhoto photo)
    {
        if (!Orchid.IsValidEventDate(photo.Date, DateOnly.FromDateTime(DateTime.Today)))
            throw new ArgumentException("Choose a valid date no later than today.", nameof(photo));

        using var connection = CollectionConnection();
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE photos SET profile_date = $date, caption = $caption
            WHERE id = $id AND orchid_id = $orchid AND event_id IS NULL AND file_key = $expected;
            """;
        BindProfileTarget(command, orchidId, photo);
        command.Parameters.AddWithValue("$date", (object?)photo.Date ?? DBNull.Value);
        command.Parameters.AddWithValue("$caption", photo.Caption);
        return command.ExecuteNonQuery() == 1;
    }

    internal (string Path, string? CaptureDate, bool Duplicate, string? Problem)[] InspectPhotos(
        long orchidId, long? eventId, string[] paths) =>
        ReviewPhotos(orchidId, eventId, paths, thumbnails: false)
            .Select(photo => (photo.Path, photo.CaptureDate, photo.Duplicate, photo.Problem)).ToArray();

    internal ReviewedPhoto[] ReviewPhotos(long orchidId, long? eventId, string[] paths, bool thumbnails = true)
    {
        var profile = eventId is null;
        var seen = AlbumDigests(orchidId, eventId, profile);
        return ReviewSelection(paths, seen, profile, thumbnails);
    }

    internal ReviewedPhoto[] ReviewEventPhotos(long orchidId, string[] paths, string[] pendingDigests)
    {
        var seen = AlbumDigests(orchidId, null, profile: false);
        seen.UnionWith(pendingDigests);
        return ReviewSelection(paths, seen, profile: false, thumbnails: true);
    }

    private HashSet<string> AlbumDigests(long orchidId, long? eventId, bool profile)
    {
        using var connection = CollectionConnection();
        connection.Open();
        using var command = connection.CreateCommand();
        RequireAlbum(command, orchidId, eventId);
        // All events share one album, including a draft without an event ID.
        command.CommandText = """
            SELECT hex(sha256) FROM photos
            WHERE orchid_id = $orchid AND (event_id IS NULL) = $profile;
            """;
        command.Parameters.AddWithValue("$profile", profile);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        using var reader = command.ExecuteReader();
        while (reader.Read())
            seen.Add(reader.GetString(0));
        return seen;
    }

    private ReviewedPhoto[] ReviewSelection(string[] paths, HashSet<string> seen, bool profile, bool thumbnails)
    {
        var review = new ReviewedPhoto[paths.Length];
        for (var index = 0; index < paths.Length; index++)
        {
            var path = paths[index];
            try
            {
                var bytes = CollectionFiles.Read(PhotoSource(path), PhotoImage.MaximumBytes);
                // Cover the 282 DIP review square at 150% display scaling.
                var (capture, thumbnail) = PhotoImage.Inspect(bytes, thumbnailEdge: thumbnails ? 424 : null);
                var digest = Convert.ToHexString(SHA256.HashData(bytes));
                review[index] = new(path, profile ? capture : null, !seen.Add(digest), null, digest)
                {
                    Thumbnail = thumbnail
                };
            }
            catch (Exception error) when (PhotoFailure(error) || error is ArgumentException or InvalidOperationException)
            {
                review[index] = new(path, null, false, FileLinkException.Guidance(error) ??
                    "Couldn’t read this picture. Choose a smaller or complete JPEG, PNG or WebP file.", null);
            }
        }
        return review;
    }

    private static void RequireAlbum(SqliteCommand command, long orchidId, long? eventId)
    {
        if (!AlbumExists(command, orchidId, eventId))
            throw new ArgumentException("Choose a saved orchid and an event belonging to it.", nameof(orchidId));
    }

    private static bool AlbumExists(SqliteCommand command, long orchidId, long? eventId)
    {
        command.Parameters.Clear();
        command.CommandText = """
            SELECT 1 FROM orchids WHERE id = $orchid AND ($event IS NULL OR EXISTS (
                SELECT 1 FROM events WHERE id = $event AND orchid_id = $orchid AND removed_at IS NULL));
            """;
        command.Parameters.AddWithValue("$orchid", orchidId);
        command.Parameters.AddWithValue("$event", eventId.HasValue ? eventId.Value : DBNull.Value);
        return command.ExecuteScalar() is not null;
    }

    internal long[] ImportPhotos(long orchidId, long? eventId,
        (string Path, string? ProfileDate, string Caption)[] files, CancellationToken cancellationToken) =>
        ImportSelection(orchidId, eventId, files.Select(file =>
            new PhotoImport(file.Path, file.ProfileDate, file.Caption, null)).ToArray(), cancellationToken);

    internal long[] ImportSelection(long orchidId, long? eventId, PhotoImport[] files, CancellationToken cancellationToken)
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
            ids = SavePhotos([(orchidId, files)], eventId, cancellationToken).PhotoIds;
        }
        catch (Exception error) when (error is not (FileLinkException or PhotoChangedException) && PhotoFailure(error))
        {
            throw new IOException("Couldn’t save the photos. Check the source files, folder access and free space, then try again.", error);
        }
        PreparePhotoPreviews(ids);
        return ids;
    }

    // COMMIT acknowledges the selection. Nothing after it should invite a second import.
    private void PreparePhotoPreviews(long[] ids)
    {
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
    }

    private (long[] PhotoIds, long? EventId, IReadOnlyList<Orchid> Children) SavePhotos(
        (long OrchidId, PhotoImport[] Photos)[] recipients, long? eventId, CancellationToken cancellationToken,
        (HistoryEntry Entry, string[] Names, bool Session)? draft = null)
    {
        using var connection = CollectionConnection();
        connection.Open();
        string? operation = null;
        long[] ids;
        IReadOnlyList<Orchid> children = [];
        try
        {
            // Reserve SQLite's writer through staging. Recovery checks the albums under the same lock.
            using var transaction = connection.BeginTransaction();
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            if (draft is { Session: true })
                ReconcileSessionImports(command);
            if (draft is null)
                RequireAlbum(command, recipients[0].OrchidId, eventId);
            else if (recipients.Any(plant => !AlbumExists(command, plant.OrchidId, null)))
                return ([], null, []);

            var albums = recipients.ToDictionary(plant => plant.OrchidId,
                plant => plant.Photos.Select(file => PrepareIncoming(file, cancellationToken)).ToArray());
            // Journal all originals against the state before any event or child is inserted.
            var incoming = albums.Values.SelectMany(photos => photos).ToArray();
            CollectionFiles.RequireFile(_database);
            operation = RecordImport(command, incoming);
            foreach (var photo in incoming)
            {
                cancellationToken.ThrowIfCancellationRequested();
                StageOriginal(photo);
            }
            CollectionFiles.RequireFile(_database);
            Dictionary<long, long>? events = null;
            if (draft is { } pending)
            {
                command.Parameters.Clear();
                events = WriteSession(command, recipients, pending.Entry)
                    ?? throw new IOException("Couldn’t save every event. Check the recipients and try again.");
                var first = recipients[0].OrchidId;
                (eventId, children) = WriteChildren(command, first, pending.Entry, pending.Names, events[first]);
                if (eventId is null)
                    throw new IOException("Couldn’t save the event and its photos. Reload History and try again.");
            }
            ids = InsertPhotos(command, albums, events, eventId, cancellationToken);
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
        return (ids, eventId, children);
    }

    private static long[] InsertPhotos(SqliteCommand command, Dictionary<long, IncomingPhoto[]> albums,
        Dictionary<long, long>? events, long? eventId, CancellationToken cancellationToken)
    {
        var ids = new List<long>();
        foreach (var (orchidId, photos) in albums)
        {
            if (photos.Length == 0)
                continue;
            PreparePhotoInsert(command, orchidId, events is null ? eventId : events[orchidId]);
            foreach (var photo in photos)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ids.Add(InsertPhoto(command, photo));
            }
        }
        return ids.ToArray();
    }

    private IncomingPhoto PrepareIncoming(PhotoImport file, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var path = PhotoSource(file.Path);
        var digest = file.Digest is null ? InspectOriginal(path) : Convert.FromHexString(file.Digest);
        return new IncomingPhoto(path, file.ProfileDate, file.Caption, RandomNumberGenerator.GetBytes(16), digest);
    }

    private static byte[] InspectOriginal(string path)
    {
        var bytes = CollectionFiles.Read(path, PhotoImage.MaximumBytes);
        PhotoImage.Inspect(bytes);
        return SHA256.HashData(bytes);
    }

    private void StageOriginal(IncomingPhoto photo)
    {
        // Compare the reviewed digest with the exact bytes we will publish, including metadata.
        var bytes = CollectionFiles.ReadIfValidLength(photo.Path, PhotoImage.MaximumBytes);
        if (bytes is null || !SHA256.HashData(bytes).AsSpan().SequenceEqual(photo.Digest))
            throw new PhotoChangedException(photo.Path, photo.Digest);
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

    private static void PreparePhotoInsert(SqliteCommand command, long orchidId, long? eventId)
    {
        command.Parameters.Clear();
        command.CommandText = """
            INSERT INTO photos (orchid_id, event_id, profile_date, caption, main_for, file_key, sha256)
            VALUES ($orchid, $event, $date, $caption,
                CASE WHEN $event IS NULL AND NOT EXISTS (
                    SELECT 1 FROM photos WHERE orchid_id = $orchid AND event_id IS NULL)
                THEN $orchid END, $key, $digest)
            RETURNING id;
            """;
        command.Parameters.AddWithValue("$orchid", orchidId);
        command.Parameters.AddWithValue("$event", eventId.HasValue ? eventId.Value : DBNull.Value);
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
