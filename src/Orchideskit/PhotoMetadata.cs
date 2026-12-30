using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using SkiaSharp;

namespace Orchideskit;

// Only read IFD0 and its direct ExifIFD. Never follow arbitrary chains or search for
// date-like text in thumbnails, comments or image data.
internal static class PhotoMetadata
{
    internal static string? CaptureDate(ReadOnlySpan<byte> bytes, SKEncodedImageFormat format)
    {
        var tiff = format == SKEncodedImageFormat.Jpeg ? JpegExif(bytes) : ChunkExif(bytes, format);
        if (tiff.StartsWith("Exif\0\0"u8))
            tiff = tiff[6..];
        var little = tiff.StartsWith("II*\0"u8);
        if (tiff.Length < 8 || (!little && !tiff.StartsWith("MM\0*"u8)))
            return null;

        var directory = ReadOffset(tiff[4..], little);
        var exif = Find(tiff, directory, 0x8769, (4, 1), little);
        var date = Find(tiff, exif, 0x9003, (2, 20), little);
        if (date < 8 || date > tiff.Length - 20 || tiff[date + 19] != 0)
            return null;

        var text = Encoding.ASCII.GetString(tiff.Slice(date, 19));
        return DateTime.TryParseExact(text, "yyyy:MM:dd HH:mm:ss", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var capture) && capture.Date <= DateTime.Today
            ? capture.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : null;
    }

    private static int ReadOffset(ReadOnlySpan<byte> data, bool little) =>
        little ? BinaryPrimitives.ReadInt32LittleEndian(data) : BinaryPrimitives.ReadInt32BigEndian(data);

    private static ushort Short(ReadOnlySpan<byte> data, bool little) =>
        little ? BinaryPrimitives.ReadUInt16LittleEndian(data) : BinaryPrimitives.ReadUInt16BigEndian(data);

    private static int Find(ReadOnlySpan<byte> data, int offset, ushort tag, (ushort Type, int Count) shape, bool little)
    {
        if (offset < 8 || offset > data.Length - 2)
            return 0;
        var entries = Short(data[offset..], little);
        data = data[(offset + 2)..];
        if (entries * 12 > data.Length - 4)
            return 0;
        for (var index = 0; index < entries; index++, data = data[12..])
        {
            if (Short(data, little) == tag && Short(data[2..], little) == shape.Type &&
                ReadOffset(data[4..], little) == shape.Count)
                return ReadOffset(data[8..], little);
        }
        return 0;
    }

    private static ReadOnlySpan<byte> JpegExif(ReadOnlySpan<byte> bytes)
    {
        bytes = bytes[2..];
        while (bytes.Length >= 4 && bytes[0] == 0xff && bytes[1] is not (0xda or 0xd9))
        {
            if (bytes[1] == 0xff)
            {
                bytes = bytes[1..];
                continue;
            }
            var length = BinaryPrimitives.ReadUInt16BigEndian(bytes[2..]);
            if (length < 2 || length > bytes.Length - 2)
                break;
            var payload = bytes.Slice(4, length - 2);
            if (bytes[1] == 0xe1 && payload.StartsWith("Exif\0\0"u8))
                return payload;
            bytes = bytes[(length + 2)..];
        }
        return [];
    }

    private static ReadOnlySpan<byte> ChunkExif(ReadOnlySpan<byte> bytes, SKEncodedImageFormat format)
    {
        var webp = format == SKEncodedImageFormat.Webp;
        // RIFF stores type then length. PNG reverses those fields.
        var (typeOffset, lengthOffset) = webp ? (0, 4) : (4, 0);
        var tag = webp ? "EXIF"u8 : "eXIf"u8;
        bytes = bytes[(webp ? 12 : 8)..];
        while (bytes.Length >= 8)
        {
            var length = ReadOffset(bytes[lengthOffset..], webp);
            if (length < 0 || length > bytes.Length - 8)
                break;
            if (bytes[typeOffset..].StartsWith(tag))
                return bytes.Slice(8, length);
            var next = 8 + length + (webp ? length % 2 : 4);
            if (next > bytes.Length)
                break;
            bytes = bytes[next..];
        }
        return [];
    }
}
