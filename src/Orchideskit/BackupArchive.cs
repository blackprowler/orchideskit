using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Orchideskit;

internal sealed record BackupPayload(string Name, long Size, string Sha256);
internal sealed record BackupManifest(int Version, bool IncludePhotos, List<BackupPayload> Entries);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    AllowDuplicateProperties = false, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    RespectRequiredConstructorParameters = true, RespectNullableAnnotations = true)]
[JsonSerializable(typeof(BackupManifest))]
internal sealed partial class BackupJson : JsonSerializerContext;

internal static class BackupArchive
{
    private const string Manifest = "manifest.json";
    private const string Database = "collection.db";
    private const int ManifestLimit = 16 * 1024 * 1024;
    private const int Version = 1;

    private static string OriginalName(PhotoFrame frame) => "originals/" + frame.Key.ToLowerInvariant();

    internal static BackupPayload WriteDatabase(ZipArchive zip, string path)
    {
        CollectionFiles.RequireFile(path);
        using var source = File.OpenRead(path);
        using var destination = zip.CreateEntry(Database, CompressionLevel.Fastest).Open();
        return CopyDatabase(source, destination, source.Length);
    }

    internal static void WriteOriginal(ZipArchive zip, List<BackupPayload> entries, PhotoFrame frame, byte[] bytes)
    {
        // Even before JSON overhead, each original needs 32 digits for the key and 64 for the digest.
        if (entries.Count > ManifestLimit / (32 + 64))
            throw new IOException("Too many originals for the backup manifest.");
        var name = OriginalName(frame);
        using var output = zip.CreateEntry(name, CompressionLevel.NoCompression).Open();
        output.Write(bytes);
        entries.Add(new(name, bytes.Length, frame.Digest.ToLowerInvariant()));
    }

    internal static void WriteManifest(ZipArchive zip, bool includePhotos, List<BackupPayload> entries)
    {
        var manifest = new BackupManifest(Version, includePhotos, entries);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(manifest, BackupJson.Default.BackupManifest);
        if (bytes.Length > ManifestLimit)
            throw new IOException("Too many originals for the backup manifest.");
        using var output = zip.CreateEntry(Manifest).Open();
        output.Write(bytes);
    }

    // ZipArchive materializes the central directory on the first lookup. Bound its metadata
    // before that allocation, even for an external ZIP with no usable manifest. The database
    // itself can be arbitrarily large, so account for ZIP64 offsets as well as entry counts.
    internal static ZipArchive Open(FileStream stream)
    {
        const int endSize = 22;
        var tail = new byte[(int)Math.Min(endSize + ushort.MaxValue, stream.Length)];
        stream.Position = stream.Length - tail.Length;
        stream.ReadExactly(tail);
        var index = tail.AsSpan().LastIndexOf("PK\x05\x06"u8);
        if (index < 0 || index + endSize > tail.Length)
            throw new IOException("Missing end of backup directory.");
        var end = tail.AsSpan(index);
        var offset = stream.Length - end.Length;
        ulong count = BinaryPrimitives.ReadUInt16LittleEndian(end[10..]);
        ulong size = BinaryPrimitives.ReadUInt32LittleEndian(end[12..]);
        ulong start = BinaryPrimitives.ReadUInt32LittleEndian(end[16..]);
        if (count == ushort.MaxValue || size == uint.MaxValue || start == uint.MaxValue)
        {
            offset = ReadZip64Directory(stream, offset);
            Span<byte> header = stackalloc byte[56];
            stream.ReadExactly(header);
            if (!header.StartsWith("PK\x06\x06"u8))
                throw new IOException("Missing ZIP64 directory.");
            count = BinaryPrimitives.ReadUInt64LittleEndian(header[32..]);
            size = BinaryPrimitives.ReadUInt64LittleEndian(header[40..]);
            start = BinaryPrimitives.ReadUInt64LittleEndian(header[48..]);
        }

        // Every original consumes at least 96 manifest bytes in just its key and digest.
        if (count > ManifestLimit / 96 + 2 || size > 2 * ManifestLimit || start > (ulong)offset ||
            size != (ulong)offset - start)
            throw new IOException("Invalid or oversized backup directory.");
        stream.Position = 0;
        return new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
    }

    private static long ReadZip64Directory(FileStream stream, long end)
    {
        Span<byte> locator = stackalloc byte[20];
        stream.Position = end - locator.Length;
        stream.ReadExactly(locator);
        var offset = BinaryPrimitives.ReadInt64LittleEndian(locator[8..]);
        if (!locator.StartsWith("PK\x06\x07"u8) || offset < 0 || offset > end - 76)
            throw new IOException("Invalid ZIP64 directory offset.");
        stream.Position = offset;
        return offset;
    }

    internal static (bool IncludePhotos, Dictionary<string, BackupPayload> Inventory) ReadManifest(
        ZipArchive zip, bool? expectedMode)
    {
        var bytes = ReadBytes(Member(zip, Manifest), ManifestLimit);
        LimitInventory(bytes, zip.Entries.Count);
        var manifest = JsonSerializer.Deserialize(bytes, BackupJson.Default.BackupManifest);
        if (manifest is null || manifest.Version != Version || (expectedMode.HasValue && manifest.IncludePhotos != expectedMode) ||
            manifest.Entries.Count + 1 != zip.Entries.Count)
            throw new IOException("The backup format, photo choice or file count does not match.");

        if (manifest.Entries.Exists(item => item is null))
            throw new IOException("Missing backup inventory item.");
        // ToDictionary rejects duplicate names. VerifyArchive reports the invalid input as an I/O failure.
        return (manifest.IncludePhotos, manifest.Entries.ToDictionary(item => item.Name, StringComparer.Ordinal));
    }

    private static void LimitInventory(ReadOnlySpan<byte> bytes, int members)
    {
        // Count before allocating the list. Even a small manifest can contain millions
        // of nulls or empty objects, but there can only be one item per payload.
        var reader = new Utf8JsonReader(bytes);
        var count = 0;
        while (reader.Read())
        {
            if (reader.CurrentDepth != 2 || reader.TokenType == JsonTokenType.EndObject)
                continue;
            count++;
            if (reader.TokenType != JsonTokenType.StartObject || count >= members)
                throw new IOException("Invalid backup inventory.");
        }
    }

    // Consume each expected name once, deriving it from the database. With the exact ZIP count
    // above, this also rejects duplicate members. No ZIP name ever becomes a filesystem path.
    private static ZipArchiveEntry Member(ZipArchive zip, string name)
    {
        var member = zip.GetEntry(name) ?? throw new IOException("Missing backup file.");
        var unixType = (member.ExternalAttributes >> 16) & 0xf000;
        const int directoryOrReparsePoint = (int)(FileAttributes.Directory | FileAttributes.ReparsePoint);
        if (member.Length <= 0 || member.IsEncrypted || unixType is not (0 or 0x8000) ||
            (member.ExternalAttributes & directoryOrReparsePoint) != 0)
            throw new IOException("Expected a regular, readable backup file.");
        return member;
    }

    private static byte[] ReadBytes(ZipArchiveEntry member, int limit)
    {
        if (member.Length > limit)
            throw new IOException("A backup file exceeds its size limit.");
        using var input = member.Open();
        var bytes = new byte[(int)member.Length];
        input.ReadExactly(bytes);
        RequireEnd(input);
        return bytes;
    }

    internal static void ReadDatabase(ZipArchive zip, Dictionary<string, BackupPayload> inventory,
        string path, BackupPayload? captured)
    {
        var member = Member(zip, Database);
        if (!inventory.Remove(Database, out var item) || item.Size != member.Length ||
            (captured is not null && captured != item))
            throw new IOException("The database does not match the backup inventory or the captured collection.");
        using var source = member.Open();
        CollectionFiles.CheckPath(path);
        using var destination = File.Open(path, FileMode.CreateNew);
        if (CopyDatabase(source, destination, item.Size) != item)
            throw new IOException("The backup database has changed.");
    }

    private static BackupPayload CopyDatabase(Stream source, Stream destination, long size)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[64 * 1024];
        var remaining = size;
        while (remaining > 0)
        {
            var chunk = buffer.AsSpan(0, (int)Math.Min(remaining, buffer.Length));
            source.ReadExactly(chunk);
            hash.AppendData(chunk);
            destination.Write(chunk);
            remaining -= chunk.Length;
        }
        RequireEnd(source);
        return new(Database, size, Convert.ToHexStringLower(hash.GetHashAndReset()));
    }

    private static void RequireEnd(Stream input)
    {
        if (input.ReadByte() != -1)
            throw new IOException("The backup file exceeds its declared size.");
    }

    internal static void ValidateOriginal(ZipArchive zip, Dictionary<string, BackupPayload> inventory, PhotoFrame frame)
    {
        var name = OriginalName(frame);
        var member = Member(zip, name);
        if (!inventory.Remove(name, out var item) || member.Length != item.Size)
            throw new IOException("The original does not match its photo record.");
        PhotoImage.ValidateOriginal(ReadOriginal(member, frame.Digest, item.Sha256), frame);
    }

    internal static byte[] ReadOriginal(ZipArchive zip, PhotoFrame frame) =>
        ReadOriginal(Member(zip, OriginalName(frame)), frame.Digest);

    private static byte[] ReadOriginal(ZipArchiveEntry member, string digest, string? manifestDigest = null)
    {
        var bytes = ReadBytes(member, PhotoImage.MaximumBytes);
        var hash = SHA256.HashData(bytes);
        // SQLite hex() returns uppercase. The manifest requires lowercase.
        if (Convert.ToHexString(hash) != digest ||
            (manifestDigest is not null && Convert.ToHexStringLower(hash) != manifestDigest))
            throw new IOException("The backed up original has changed.");
        return bytes;
    }
}
