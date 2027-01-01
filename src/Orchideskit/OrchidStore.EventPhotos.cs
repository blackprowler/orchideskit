using Microsoft.Data.Sqlite;

namespace Orchideskit;

internal sealed record EventPhoto(long EventId, long Id, string Key, string Caption)
{
    internal required PhotoFrame Frame { get; init; }
}

public sealed partial class OrchidStore
{
    internal List<EventPhoto> EventPhotos(long orchidId)
    {
        using var connection = CollectionConnection(SqliteOpenMode.ReadOnly);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT hex(p.file_key), hex(p.sha256), p.crop_x, p.crop_y, p.crop_width, p.crop_height, p.quarter_turns,
                   p.event_id, p.id, p.caption FROM photos p
            JOIN events e ON e.id = p.event_id AND e.orchid_id = p.orchid_id
            WHERE p.orchid_id = $orchid AND e.removed_at IS NULL
            ORDER BY p.id;
            """;
        command.Parameters.AddWithValue("$orchid", orchidId);
        using var rows = command.ExecuteReader();
        var photos = new List<EventPhoto>();
        while (rows.Read())
        {
            var frame = ReadFrame(rows);
            photos.Add(new(rows.GetInt64(7), rows.GetInt64(8), frame.Key, rows.GetString(9)) { Frame = frame });
        }
        return photos;
    }

    internal bool MoveEventPhoto(long orchidId, EventPhoto photo, long destinationEventId)
    {
        const string move = $"""
            UPDATE photos SET event_id = $destination
            {PictureTarget}
              AND $destination <> $event
              AND EXISTS (SELECT 1 FROM events WHERE id = $destination AND orchid_id = $orchid AND removed_at IS NULL);
            """;
        using var connection = CollectionConnection();
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = move;
        BindPictureTarget(command, orchidId, photo.EventId, photo.Id, photo.Key);
        command.Parameters.AddWithValue("$destination", destinationEventId);
        return command.ExecuteNonQuery() == 1;
    }

    internal (bool Saved, bool CleanupPending) ChangeEventPicture(long orchidId, EventPhoto photo,
        ReviewedPhoto? replacement) =>
        ChangePicture(orchidId, photo.EventId, photo.Id, photo.Key, replacement);

    internal (long? Id, IReadOnlyList<Orchid> Children) SaveEventWithChildren(
        long orchidId, HistoryEntry entry, string[] childNames)
    {
        var names = DivisionNames(entry, childNames);
        using var connection = CollectionConnection();
        connection.Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        PrepareEvent(command, entry).Value = orchidId;
        if (command.ExecuteScalar() is not long id)
            return (null, []);
        var saved = WriteChildren(command, orchidId, entry, names, id);
        if (saved.Id is not null)
            transaction.Commit();
        return saved;
    }

    internal (long? Id, IReadOnlyList<Orchid> Children) SaveEventWithPhotos(
        long orchidId, HistoryEntry entry, string[] childNames, PhotoImport[] files)
    {
        if (entry.EventId is not null || !entry.IsValid(DateOnly.FromDateTime(DateTime.Today)))
            throw new ArgumentException("Choose a valid new event.", nameof(entry));
        if (files.Length == 0)
            return SaveEventWithChildren(orchidId, entry, childNames);
        return SaveEventPhotos([(orchidId, files)], entry, DivisionNames(entry, childNames));
    }

    private (long? Id, IReadOnlyList<Orchid> Children) SaveEventPhotos(
        (long OrchidId, PhotoImport[] Photos)[] recipients, HistoryEntry entry, string[] names, bool session = false)
    {
        if (recipients.SelectMany(plant => plant.Photos).Any(file =>
            file.ProfileDate is not null || file.Digest is not { Length: 64 }))
            throw new ArgumentException("Choose reviewed photos without profile dates.", nameof(recipients));
        var saved = SavePhotos(recipients, null, CancellationToken.None, (entry, names, session));
        PreparePhotoPreviews(saved.PhotoIds);
        return (saved.EventId, saved.Children);
    }

    internal bool SaveEventCaptions(long orchidId, long eventId, (long Id, string Key, string Caption)[] changes)
    {
        using var connection = CollectionConnection();
        connection.Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE photos SET caption = $caption
            WHERE id = $id AND orchid_id = $orchid AND event_id = $event AND file_key = $key
              AND EXISTS (SELECT 1 FROM events WHERE id = $event AND orchid_id = $orchid AND removed_at IS NULL);
            """;
        command.Parameters.AddWithValue("$orchid", orchidId);
        command.Parameters.AddWithValue("$event", eventId);
        var id = command.Parameters.Add("$id", SqliteType.Integer);
        var key = command.Parameters.Add("$key", SqliteType.Blob);
        var caption = command.Parameters.Add("$caption", SqliteType.Text);
        foreach (var change in changes)
        {
            id.Value = change.Id;
            key.Value = Convert.FromHexString(change.Key);
            caption.Value = change.Caption;
            if (command.ExecuteNonQuery() != 1)
                return false;
        }
        transaction.Commit();
        return true;
    }
}
