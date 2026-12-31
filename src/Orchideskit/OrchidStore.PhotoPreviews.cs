using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace Orchideskit;

public sealed partial class OrchidStore
{
    private static PhotoFrame? ReadFrame(SqliteCommand command, long id)
    {
        command.CommandText = """
            SELECT hex(file_key), hex(sha256), crop_x, crop_y, crop_width, crop_height, quarter_turns
            FROM photos WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", id);
        using var row = command.ExecuteReader();
        return row.Read() ? ReadFrame(row) : null;
    }

    private static PhotoFrame ReadFrame(SqliteDataReader row)
    {
        var key = row.GetString(0);
        var digest = row.GetString(1);
        if (key.Length != 32 || digest.Length != 64)
            throw new IOException("The original has an invalid file reference. Check the collection and try again.");
        var crop = row.IsDBNull(2) ? null : new PhotoCrop(row.GetInt64(2), row.GetInt64(3), row.GetInt64(4), row.GetInt64(5));
        return new PhotoFrame(key, digest, crop, row.GetInt32(6));
    }

    private PhotoFrame? CurrentFrame(long id)
    {
        using var connection = CollectionConnection();
        connection.Open();
        using var command = connection.CreateCommand();
        return ReadFrame(command, id);
    }

    internal string PhotoOriginal(long id)
    {
        var frame = CurrentFrame(id) ?? throw new IOException("Can’t find the original. Refresh and try again.");
        ReadOriginal(frame);
        return OriginalPath(frame.Key);
    }

    internal byte[] ProfileOriginal(long orchidId, ProfilePhoto photo)
    {
        using var connection = CollectionConnection();
        connection.Open();
        using var command = connection.CreateCommand();
        BindProfileTarget(command, orchidId, photo);
        command.CommandText = """
            SELECT hex(file_key), hex(sha256), crop_x, crop_y, crop_width, crop_height, quarter_turns
            FROM photos
            WHERE id = $id AND orchid_id = $orchid AND event_id IS NULL AND file_key = $expected;
            """;
        using var row = command.ExecuteReader();
        if (!row.Read())
            throw new IOException("The profile photo is no longer available as shown.");
        return ReadOriginal(ReadFrame(row));
    }

    private byte[] ReadOriginal(PhotoFrame frame)
    {
        try
        {
            var bytes = CollectionFiles.Read(OriginalPath(frame.Key), PhotoImage.MaximumBytes);
            if (Convert.ToHexString(SHA256.HashData(bytes)) != frame.Digest)
                throw new IOException("The original has changed.");
            return bytes;
        }
        catch (Exception error) when (error is not FileLinkException && PhotoFailure(error))
        {
            throw new IOException("The original is missing, inaccessible or changed. Restore it and try again.", error);
        }
    }

    internal Func<string?> PreparePhotoPreview(long id)
    {
        var frame = CurrentFrame(id);
        return () => frame is null || CurrentFrame(id) != frame ? null : LoadPreview(id, frame)?.Path;
    }

    internal byte[] ProfilePicture(ProfilePhoto photo, bool thumbnail)
    {
        var frame = CurrentFrame(photo.Id);
        if (frame is null || frame.Key != photo.Key || LoadPreview(photo.Id, frame) is not { } preview)
            throw new IOException("The photo is no longer available as shown.");
        // A 384-pixel long edge gives a 2:1 photo 192 pixels across the album square.
        return thumbnail ? PhotoImage.Inspect(preview.Bytes, thumbnailEdge: 384).Thumbnail! : preview.Bytes;
    }

    private (string Path, byte[] Bytes)? LoadPreview(long id, PhotoFrame frame)
    {
        try
        {
            var path = PreviewPath(frame.Key);
            CollectionFiles.CheckPath(path);
            if (new FileInfo(path) is { Exists: true, Length: > 0 and <= PhotoImage.MaximumBytes })
            {
                var cached = CollectionFiles.Read(path, PhotoImage.MaximumBytes);
                if (PhotoImage.Matches(cached, frame))
                    return CurrentFrame(id) == frame ? (path, cached) : null;
            }

            var bytes = PhotoImage.Preview(ReadOriginal(frame), frame);
            return PublishPreview(id, frame, path, bytes) is null ? null : (path, bytes);
        }
        catch (Exception error) when (error is not FileLinkException &&
            (PhotoFailure(error) || error is ArgumentException or InvalidOperationException))
        {
            throw new IOException("Couldn’t open the preview. Check the original, folder access and free space, then try again.", error);
        }
    }

    // The SQLite writer reserves one staging slot per original, even across edits.
    // A crash may leave a partial JPEG, so its identity must survive outside the pixels.
    private string StagedPreview(string key, string digest) => Path.Combine(Staging, $"{key}-{digest}.preview");

    private void DiscardStagedPreviews(SqliteCommand command, string[] paths)
    {
        var pending = paths.ToHashSet(StringComparer.Ordinal);
        command.CommandText = "SELECT hex(file_key), hex(sha256) FROM photos;";
        using var rows = command.ExecuteReader();
        while (pending.Count > 0 && rows.Read())
        {
            var path = StagedPreview(rows.GetString(0), rows.GetString(1));
            if (pending.Remove(path))
                CollectionFiles.TryDelete(path);
        }
    }

    private string? PublishPreview(long id, PhotoFrame frame, string path, byte[] bytes)
    {
        // Decode without a writer lock. Serialize the final check and atomic publish with
        // changes to the key or framing, including replacement that reuses the photo ID.
        using var connection = CollectionConnection();
        connection.Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        if (ReadFrame(command, id) != frame)
            return null;

        CollectionFiles.RequireFile(OriginalPath(frame.Key));
        var temporary = StagedPreview(frame.Key, frame.Digest);
        CollectionFiles.WriteNew(temporary, bytes);
        try
        {
            CollectionFiles.CheckPath(path);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            CollectionFiles.Publish(temporary, path, overwrite: true);
            return path;
        }
        catch
        {
            CollectionFiles.TryDelete(temporary);
            throw;
        }
    }
}
