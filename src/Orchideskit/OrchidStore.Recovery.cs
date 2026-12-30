using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Orchideskit;

internal sealed record RecoveryPlan(string Path, string Digest, bool IncludePhotos,
    string? SnapshotDigest = null, string? Missing = null);

public sealed partial class OrchidStore
{
    internal static RecoveryPlan InspectRecovery(string path, OrchidStore? store, string? damagedPath)
    {
        using var snapshot = new PrivateSnapshot();
        var input = ReadRecovery(path, store?._database ?? damagedPath!, snapshot.Path);
        if (store is null)
            return input;

        using var connection = store.CollectionConnection(SqliteOpenMode.ReadOnly);
        connection.Open();
        using var command = connection.CreateCommand();
        return input with { Missing = store.MissingOriginals(command) };
    }

    private static RecoveryPlan ReadRecovery(string path, string database, string target)
    {
        path = CollectionFiles.External(path);
        if (CollectionFiles.SamePath(path, database))
            throw new IOException("Choose a backup separate from the current collection.");
        try
        {
            CollectionFiles.RequireFile(path);
            using var input = File.OpenRead(path);
            Span<byte> signature = stackalloc byte[4];
            input.ReadExactly(signature);
            input.Position = 0;
            var digest = Convert.ToHexString(SHA256.HashData(input));
            if (signature.SequenceEqual("PK\x03\x04"u8))
            {
                var photos = ReadArchive(input, target, expectedMode: null, captured: null);
                return new(path, digest, photos);
            }

            // Only a private online snapshot is migrated. Include committed WAL data in
            // the identity reviewed by the collector, even if the main file is unchanged.
            CollectionFiles.CheckDatabaseFiles(path);
            File.Open(target, FileMode.CreateNew).Dispose();
            using (var snapshot = SnapshotConnection(target, SqliteOpenMode.ReadWrite))
            {
                snapshot.Open();
                LoadBackup(path, snapshot, database);
            }
            using var copy = File.OpenRead(target);
            return new(path, digest, false, Convert.ToHexString(SHA256.HashData(copy)));
        }
        catch (Exception error) when (error is not FileLinkException && (PhotoFailure(error) ||
            error is InvalidDataException or JsonException or ArgumentException or InvalidOperationException or OverflowException))
        {
            throw new IOException("Cannot read this collection backup. Check the file and try again.", error);
        }
    }

    private string? MissingOriginals(SqliteCommand command)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var missing = false;
        foreach (var key in BackupFrames(command).Select(frame => frame.Key))
        {
            var path = OriginalPath(key);
            // Check every ancestor, even when the last component does not exist. An
            // inaccessible or redirected folder must never count as a missing original.
            CollectionFiles.CheckPath(path);
            try
            {
                CollectionFiles.RequireFile(path);
            }
            catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
            {
                missing = true;
                hash.AppendData(Convert.FromHexString(key));
            }
        }
        return missing ? Convert.ToHexString(hash.GetHashAndReset()) : null;
    }

    public (IReadOnlyList<Orchid> Plants, string? SafetyPath) Recover(string path, bool replace = false) =>
        Recover(path, replace, null, null);

    internal (IReadOnlyList<Orchid> Plants, string? SafetyPath) Recover(string path, bool replace,
        Action<string>? safetyStaged, Action? originalsStaged) =>
        ReplaceCollection(path, replace, null, (safetyStaged, originalsStaged));

    internal (IReadOnlyList<Orchid> Plants, string? SafetyPath) Recover(string path,
        Action? beforeJournalLookup, Action? journalOpened) =>
        ReplaceCollection(path, true, null, journal: new(beforeJournalLookup, journalOpened));

    internal (IReadOnlyList<Orchid> Plants, string? SafetyPath) RecoverReviewed(RecoveryPlan review) =>
        ReplaceCollection(review.Path, true, review);

    private (IReadOnlyList<Orchid> Plants, string? SafetyPath) ReplaceCollection(string path, bool replace,
        RecoveryPlan? review, (Action<string>? Safety, Action? Originals) staged = default,
        JournalCheck journal = default)
    {
        using var snapshot = new PrivateSnapshot();
        var source = ReadRecovery(path, _database, snapshot.Path);
        RequireReviewedSource(source, review);
        CollectionFiles.CheckDatabaseFiles(_database,
            journal with { AllowDisappearance = replace && review?.Missing is null });
        using var connection = CollectionConnection();
        connection.Open();
        AttachSnapshot(connection, snapshot.Path);
        string? operation = null;
        try
        {
            // Reserve the writer before inspecting the live albums and keep it through
            // verification, staging and commit. Safety capture uses a separate reader.
            using var transaction = connection.BeginTransaction();
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            CollectionFiles.RequireFile(source.Path);
            CollectionFiles.RequireFile(_database);
            var safety = ProtectCollection(command, replace, review?.Missing, staged.Safety);
            var previous = PreviousFiles(command);
            CopyRecoveryRows(command);
            operation = RecordRecovery(command, previous);
            if (source.IncludePhotos)
                StageRecovery(command, source);
            staged.Originals?.Invoke();
            RequireStagedOriginals(command);
            RequireUnchangedSource(source);
            CollectionFiles.RequireFile(_database);
            if (safety is not null)
                CollectionFiles.RequireFile(safety);
            var plants = ListAll(connection, transaction);
            transaction.Commit();
            return (plants, safety);
        }
        finally
        {
            // Resolve even an ambiguous COMMIT from the database, after disposing the
            // transaction. A cleanup failure cannot turn a committed save into a retry.
            if (operation is not null)
                TryReconcile(connection, operation);
        }
    }

    private static void RequireReviewedSource(RecoveryPlan source, RecoveryPlan? review)
    {
        if (review is not null && source != (review with { Missing = null }))
            throw new IOException("The backup changed. Review it and try again.");
    }

    private static void RequireUnchangedSource(RecoveryPlan source)
    {
        // Reopen by name to catch replacement of the path while a reader held the old file.
        if (Convert.ToHexString(FileDigest(source.Path)) != source.Digest)
            throw new IOException("The backup changed. Review it and try again.");
    }

    private string? ProtectCollection(SqliteCommand command, bool replace, string? missing, Action<string>? safetyStaged)
    {
        command.CommandText = "SELECT EXISTS (SELECT 1 FROM main.orchids);";
        if ((long)command.ExecuteScalar()! == 0)
        {
            RequireEmptyAlbums(command);
            return null;
        }
        if (!replace)
            throw new IOException("The collection is not empty.");
        if (missing is not null)
        {
            if (MissingOriginals(command) != missing)
                throw new IOException("The missing pictures changed. Review the collection and try again.");
            return PreserveForRepair(missing);
        }

        var folder = RecoveryFolder(Path.GetDirectoryName(_database)!);
        var safety = Path.Combine(folder, $"Orchideskit-{DateTime.Now:yyyy-MM-dd-HHmmss}-{Guid.NewGuid():N}.zip");
        PublishBackup(safety, true, false, safetyStaged, output => WriteBackup(output, true, null));
        return safety;
    }

    private static void AttachSnapshot(SqliteConnection connection, string database)
    {
        CollectionFiles.CheckDatabaseFiles(database);
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA trusted_schema = OFF; ATTACH DATABASE $database AS saved;";
        command.Parameters.AddWithValue("$database", database);
        command.ExecuteNonQuery();
    }

    private static void CopyRecoveryRows(SqliteCommand command)
    {
        CopyCollectionRows(command);
        // Keep photo IDs and order but allocate fresh file identities. Even a backup of
        // this very collection must invalidate previously prepared display copies.
        command.CommandText = """
            DELETE FROM main.sqlite_sequence WHERE name = 'photos';
            INSERT INTO main.photos (id, orchid_id, event_id, profile_date, caption, main_for, file_key,
                sha256, crop_x, crop_y, crop_width, crop_height, quarter_turns)
                SELECT id, orchid_id, event_id, profile_date, caption, main_for, randomblob(16),
                    sha256, crop_x, crop_y, crop_width, crop_height, quarter_turns FROM saved.photos;
            UPDATE main.sqlite_sequence SET seq = max(seq, coalesce(
                (SELECT seq FROM saved.sqlite_sequence WHERE name = 'photos' AND typeof(seq) = 'integer'), 0))
                WHERE name = 'photos';
            """;
        command.ExecuteNonQuery();
    }
}
