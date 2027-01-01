using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using Microsoft.Win32.SafeHandles;

namespace Orchideskit;

internal sealed record PhotoTarget(long OrchidId, long? EventId, long Id, PhotoFrame Frame);

internal sealed class OversizedOriginalException()
    : IOException($"The original exceeds {PhotoImage.MaximumBytes / (1024 * 1024)} MiB. Restore the original photo and try again.")
{
}

public sealed partial class OrchidStore
{
    internal bool SavePhotoEdit(PhotoTarget target, string? date, string caption, PhotoSelection? selection)
    {
        if (!Orchid.IsValidEventDate(date, DateOnly.FromDateTime(DateTime.Today)) ||
            (target.EventId is not null && date is not null))
            throw new ArgumentException("Choose a valid date for a profile photo only.", nameof(date));

        using var connection = CollectionConnection();
        connection.Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        BindPictureTarget(command, target.OrchidId, target.EventId, target.Id, target.Frame.Key);
        // A new crop, rotation or digest can supersede this draft without changing the file key.
        if (ReadPictureTarget(command) != target.Frame)
            return false;

        const string updateDetails = "UPDATE photos SET caption = $caption, profile_date = $date " + PictureTarget + ";";
        var frame = selection?.ApplyTo(target.Frame) ?? target.Frame;
        command.Parameters.AddWithValue("$caption", caption);
        command.Parameters.AddWithValue("$date", (object?)date ?? DBNull.Value);
        if (frame == target.Frame)
            command.CommandText = updateDetails;
        else
            PrepareFrameEdit(command, frame);
        if (command.ExecuteNonQuery() != 1)
            return false;

        if (frame != target.Frame)
            VerifyEditFiles(target.Frame);
        transaction.Commit();
        return true;
    }

    private static void PrepareFrameEdit(SqliteCommand command, PhotoFrame frame)
    {
        const string update = $"""
            UPDATE photos SET caption = $caption, profile_date = $date, quarter_turns = $turns,
                crop_x = $x, crop_y = $y, crop_width = $width, crop_height = $height
            {PictureTarget};
            """;
        command.CommandText = update;
        command.Parameters.AddWithValue("$turns", frame.Turns);
        var crop = frame.Crop;
        command.Parameters.AddWithValue("$x", crop is null ? DBNull.Value : crop.X);
        command.Parameters.AddWithValue("$y", crop is null ? DBNull.Value : crop.Y);
        command.Parameters.AddWithValue("$width", crop is null ? DBNull.Value : crop.Width);
        command.Parameters.AddWithValue("$height", crop is null ? DBNull.Value : crop.Height);
    }

    private void VerifyEditFiles(PhotoFrame opening)
    {
        var path = OriginalPath(opening.Key);
        CollectionFiles.RequireFile(path);
        using var original = File.OpenHandle(path);
        // The digest binds the original dimensions and orientation used by the draft.
        var length = VerifyPhotoDigest(original, Convert.FromHexString(opening.Digest), isOriginal: true);
        InvalidatePreview(opening);
        CollectionFiles.RequireFile(path);
        if (CheckedPhotoLength(original, isOriginal: true) != length)
            throw new IOException("The original changed during the edit.");
    }

    private static long CheckedPhotoLength(SafeFileHandle file, bool isOriginal)
    {
        var length = RandomAccess.GetLength(file);
        if (isOriginal && length > PhotoImage.MaximumBytes)
            throw new OversizedOriginalException();
        if (length is <= 0 or > PhotoImage.MaximumBytes)
            throw new IOException("The photo file is empty or too large.");
        return length;
    }

    private static long VerifyPhotoDigest(SafeFileHandle file, ReadOnlySpan<byte> expected, bool isOriginal)
    {
        // Limit reads to the opening length even if another writer keeps appending.
        var length = CheckedPhotoLength(file, isOriginal);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[64 * 1024];
        long offset = 0;
        while (offset < length)
        {
            var chunk = buffer.AsSpan(0, (int)Math.Min(length - offset, buffer.Length));
            var count = RandomAccess.Read(file, chunk, offset);
            if (count == 0)
                throw new EndOfStreamException("The photo file was shortened during the edit.");
            hash.AppendData(chunk[..count]);
            offset += count;
        }
        if (CheckedPhotoLength(file, isOriginal) != length || !expected.SequenceEqual(hash.GetHashAndReset()))
            throw new IOException("The photo file changed during the edit.");
        return length;
    }

    private void InvalidatePreview(PhotoFrame opening)
    {
        // Removal can run as soon as COMMIT releases this writer. Retire only the verified
        // old display copy now. Even after a failed COMMIT the saved row can rebuild it.
        var path = PreviewPath(opening.Key);
        CollectionFiles.CheckPath(path);
        if (!File.Exists(path))
            return;

        var cached = CollectionFiles.Read(path, PhotoImage.MaximumBytes);
        if (!PhotoImage.Matches(cached, opening))
            throw new IOException("The preview changed. Check the optimized photo folder and try again.");
        CollectionFiles.RequireFile(path);
        using (var preview = File.OpenHandle(path))
            VerifyPhotoDigest(preview, SHA256.HashData(cached), isOriginal: false);
        CollectionFiles.Delete(path);
    }
}
