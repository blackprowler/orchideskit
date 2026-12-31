using Microsoft.Data.Sqlite;

namespace Orchideskit;

public sealed partial class OrchidStore
{
    internal (long? Id, IReadOnlyList<Orchid> Children) SaveEventWithChildren(
        long orchidId, HistoryEntry entry, string[] childNames)
    {
        var names = DivisionNames(entry, childNames);
        using var connection = CollectionConnection();
        connection.Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        var saved = WriteEvent(command, orchidId, entry, names);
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
        if (files.Any(file => file.ProfileDate is not null || file.Digest is not { Length: 64 }))
            throw new ArgumentException("Choose reviewed photos without profile dates.", nameof(files));

        var names = DivisionNames(entry, childNames);
        var saved = SavePhotos(orchidId, null, files, CancellationToken.None, (entry, names));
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
