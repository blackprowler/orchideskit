using Microsoft.Data.Sqlite;

namespace Orchideskit;

public sealed partial class OrchidStore
{
    private static void BindProfileTarget(SqliteCommand command, long orchidId, ProfilePhoto photo)
    {
        command.Parameters.Clear();
        command.Parameters.AddWithValue("$orchid", orchidId);
        command.Parameters.AddWithValue("$id", photo.Id);
        command.Parameters.AddWithValue("$expected", Convert.FromHexString(photo.Key));
    }

    internal bool SetMainPhoto(long orchidId, ProfilePhoto photo)
    {
        using var connection = CollectionConnection();
        connection.Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        BindProfileTarget(command, orchidId, photo);
        command.CommandText = """
            SELECT 1 FROM photos
            WHERE id = $id AND orchid_id = $orchid AND event_id IS NULL AND file_key = $expected;
            """;
        if (command.ExecuteScalar() is null)
            return false;
        command.CommandText = """
            UPDATE photos SET main_for = NULL
            WHERE main_for = $orchid AND orchid_id = $orchid AND event_id IS NULL;
            """;
        command.ExecuteNonQuery();
        if (!MarkMain(command, orchidId, photo))
            return false; // Disposing the transaction also restores the previous choice.
        transaction.Commit();
        return true;
    }

    private static bool MarkMain(SqliteCommand command, long orchidId, ProfilePhoto photo)
    {
        BindProfileTarget(command, orchidId, photo);
        command.CommandText = """
            UPDATE photos SET main_for = $orchid
            WHERE id = $id AND orchid_id = $orchid AND event_id IS NULL AND file_key = $expected;
            """;
        return command.ExecuteNonQuery() == 1;
    }

    internal (bool Saved, bool CleanupPending) ChangeProfilePicture(long orchidId, ProfilePhoto photo,
        ReviewedPhoto? replacement) =>
        ChangePicture(orchidId, null, photo.Id, photo.Key, replacement);

    private static ProfilePhoto? NextMainPhoto(SqliteCommand command, long orchidId, long photoId)
    {
        // Read the current main choice and diary order under the same writer reservation as the deletion.
        var album = ReadProfilePhotos(command, orchidId);
        var index = album.FindIndex(item => item.Id == photoId && item.Main);
        return index < 0 || album.Count == 1 ? null : album[(index + 1) % album.Count];
    }
}
