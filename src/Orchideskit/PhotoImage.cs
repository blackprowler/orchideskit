using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using SkiaSharp;

namespace Orchideskit;

internal sealed record PhotoCrop(long X, long Y, long Width, long Height);

internal sealed record PhotoFrame(string Key, string Digest, PhotoCrop? Crop, int Turns);

internal static class PhotoImage
{
    // One picture at a time. Bound both compressed input and the allocation before decoding.
    internal const int MaximumBytes = 128 * 1024 * 1024;
    private const int LongEdge = 2048;
    private const int SidebarEdge = 128; // Fill a 32 DIP square at 2× even for a 2:1 photo.

    internal static (string? CaptureDate, byte[]? Thumbnail) Inspect(byte[] bytes, int? thumbnailEdge = null)
    {
        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data);
        using var bitmap = Decode(codec, bytes);
        var date = PhotoMetadata.CaptureDate(bytes, codec.EncodedFormat);
        return (date, thumbnailEdge is int edge ? Thumbnail(bitmap, codec, edge) : null);
    }

    private static byte[] Thumbnail(SKBitmap bitmap, SKCodec codec, int longEdge)
    {
        using var image = SKImage.FromBitmap(bitmap) ?? throw new IOException("Could not prepare the picture.");
        using var small = Render(image, codec, null, longEdge, SKColors.White);
        using var encoded = small.Encode(SKEncodedImageFormat.Jpeg, 90)
            ?? throw new IOException("Could not encode the thumbnail.");
        return encoded.ToArray();
    }

    internal static SKImage Sidebar(byte[] bytes, PhotoFrame? edits)
    {
        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data);
        using var bitmap = Decode(codec, bytes, SidebarEdge, edits);
        using var image = SKImage.FromBitmap(bitmap) ?? throw new IOException("Could not prepare the picture.");
        return Render(image, codec, edits, SidebarEdge, SKColors.White);
    }

    internal static SKImage ForEditing(byte[] bytes, PhotoFrame frame, out PhotoSelection selection)
    {
        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data);
        using var bitmap = Decode(codec, bytes, LongEdge);
        var (width, height, crop) = OrientedCrop(codec.Info.Width, codec.Info.Height, codec.EncodedOrigin, frame);
        selection = PhotoSelection.Open(width, height, crop, frame.Turns);
        using var image = SKImage.FromBitmap(bitmap) ?? throw new IOException("Could not prepare the picture.");
        // Keep the entire camera-oriented picture. The view rotates this bounded raster in place.
        return Render(image, codec, null, LongEdge, SKColors.White);
    }

    private static SKSizeI DecodeSize(SKCodec codec, int longEdge, PhotoFrame? edits)
    {
        // A tightly cropped original needs enough decoded pixels for the crop itself.
        var source = codec.Info;
        var crop = OrientedCrop(source.Width, source.Height, codec.EncodedOrigin, edits).Crop;
        var edge = Math.Max(crop.Width, crop.Height);
        return edge > longEdge ? codec.GetScaledDimensions((float)longEdge / edge) : source.Size;
    }

    private static SKBitmap Decode([NotNull] SKCodec? codec, ReadOnlySpan<byte> bytes,
        int? longEdge = null, PhotoFrame? edits = null)
    {
        if (codec is null || !CompleteImage(bytes, codec.EncodedFormat))
            throw new IOException("Choose a complete JPEG, PNG or WebP picture.");
        var info = codec.Info;
        if (info.Width is <= 0 or > 32768 || info.Height is <= 0 or > 32768 ||
            (long)info.Width * info.Height > 64_000_000)
            throw new IOException("The picture is too large to open safely.");

        // Apply the source limits before asking the codec for a supported smaller raster.
        var size = longEdge is int edge ? DecodeSize(codec, edge, edits) : info.Size;
        var bitmap = new SKBitmap();
        try
        {
            var pixels = new SKImageInfo(size.Width, size.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
            if (!bitmap.TryAllocPixels(pixels) || codec.GetPixels(pixels, bitmap.GetPixels()) != SKCodecResult.Success)
                throw new IOException("The picture could not be fully decoded.");
            bitmap.SetImmutable();
            return bitmap;
        }
        catch
        {
            bitmap.Dispose();
            throw;
        }
    }

    private static bool CompleteImage(ReadOnlySpan<byte> bytes, SKEncodedImageFormat format) => format switch
    {
        SKEncodedImageFormat.Jpeg => bytes.IndexOf((ReadOnlySpan<byte>)[0xff, 0xd9]) >= 0,
        SKEncodedImageFormat.Png => bytes.IndexOf((ReadOnlySpan<byte>)[0x49, 0x45, 0x4e, 0x44, 0xae, 0x42, 0x60, 0x82]) >= 0,
        SKEncodedImageFormat.Webp => bytes.Length >= 12 && BinaryPrimitives.ReadUInt32LittleEndian(bytes[4..]) <= bytes.Length - 8,
        _ => false
    };

    internal static byte[] Preview(byte[] bytes, PhotoFrame frame)
    {
        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data);
        using var bitmap = Decode(codec, bytes);
        using var image = SKImage.FromBitmap(bitmap) ?? throw new IOException("Could not prepare the picture.");
        using var preview = Render(image, codec, frame, LongEdge, SKColors.White);
        using var jpeg = preview.Encode(SKEncodedImageFormat.Jpeg, 88)
            ?? throw new IOException("Could not encode the display copy.");

        // One cache file per key. A JPEG comment binds these pixels to the exact framing
        // and original, so checking the cache needs neither a directory scan nor a decode.
        var encoded = jpeg.ToArray();
        return [0xff, 0xd8, 0xff, 0xfe, 0, 34, .. Stamp(frame, encoded.AsSpan(2)), .. encoded.AsSpan(2)];
    }

    internal static SKImage Original(byte[] bytes)
    {
        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data);
        using var bitmap = Decode(codec, bytes);
        var image = SKImage.FromBitmap(bitmap) ?? throw new IOException("Could not open the original.");
        if (codec.EncodedOrigin == SKEncodedOrigin.TopLeft)
            return image;

        using (image)
            return Render(image, codec, null, Math.Max(image.Width, image.Height), SKColors.Transparent);
    }

    internal static bool Matches(ReadOnlySpan<byte> bytes, PhotoFrame frame) =>
        bytes.Length > 38 && bytes.StartsWith((ReadOnlySpan<byte>)[0xff, 0xd8, 0xff, 0xfe, 0, 34]) &&
        bytes.Slice(6, 32).SequenceEqual(Stamp(frame, bytes[38..]));

    private static byte[] Stamp(PhotoFrame frame, ReadOnlySpan<byte> jpeg)
    {
        var crop = frame.Crop;
        var edits = string.Create(CultureInfo.InvariantCulture,
            $"{frame.Key}/{frame.Digest}/{crop?.X}/{crop?.Y}/{crop?.Width}/{crop?.Height}/{frame.Turns}/{LongEdge}");
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(System.Text.Encoding.UTF8.GetBytes(edits));
        hash.AppendData(jpeg);
        return hash.GetHashAndReset();
    }

    internal static void ValidateOriginal(byte[] bytes, PhotoFrame frame)
    {
        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data);
        using var bitmap = Decode(codec, bytes);
        OrientedCrop(bitmap.Width, bitmap.Height, codec.EncodedOrigin, frame);
    }

    private static (int Width, int Height, PhotoCrop Crop) OrientedCrop(
        int sourceWidth, int sourceHeight, SKEncodedOrigin origin, PhotoFrame? frame)
    {
        var (width, height) = (int)origin >= 5 ? (sourceHeight, sourceWidth) : (sourceWidth, sourceHeight);
        var crop = frame?.Crop ?? new PhotoCrop(0, 0, width, height);
        if (crop.Width <= 0 || crop.Height <= 0 || crop.X < 0 || crop.Y < 0 ||
            crop.X > width - crop.Width || crop.Y > height - crop.Height)
            throw new IOException("The saved crop is outside this picture.");
        return (width, height, crop);
    }

    private static SKImage Render(SKImage image, SKCodec codec, PhotoFrame? frame, int longEdge, SKColor background)
    {
        var source = codec.Info;
        var (width, height, crop) = OrientedCrop(source.Width, source.Height, codec.EncodedOrigin, frame);
        var turns = frame?.Turns ?? 0;
        var (w, h) = turns % 2 == 0 ? (crop.Width, crop.Height) : (crop.Height, crop.Width);
        var scale = Math.Min(1, (double)longEdge / Math.Max(w, h));
        using var target = new SKBitmap(Math.Max(1, (int)Math.Round(w * scale)), Math.Max(1, (int)Math.Round(h * scale)));
        using var canvas = new SKCanvas(target);
        canvas.Clear(background);
        // Work from the output centre back to the source. The clip is the oriented crop.
        canvas.Translate(target.Width / 2f, target.Height / 2f);
        canvas.Scale((float)target.Width / w, (float)target.Height / h);
        canvas.RotateDegrees(turns * 90);
        canvas.Translate((width - crop.Width) / 2f - crop.X, (height - crop.Height) / 2f - crop.Y);
        ApplyOrigin(canvas, codec.EncodedOrigin);
        // Saved edits use original coordinates even when the codec downsampled during decode.
        canvas.Scale((float)source.Width / image.Width, (float)source.Height / image.Height);
        canvas.DrawImage(image, -image.Width / 2f, -image.Height / 2f, new SKSamplingOptions(SKFilterMode.Linear));
        // Share the completed pixels with SKImage, including for a full-size camera rotation.
        target.SetImmutable();
        return SKImage.FromBitmap(target) ?? throw new IOException("Could not render the display copy.");
    }

    private static void ApplyOrigin(SKCanvas canvas, SKEncodedOrigin origin)
    {
        switch (origin)
        {
            case SKEncodedOrigin.TopRight: canvas.Scale(-1, 1); break;
            case SKEncodedOrigin.BottomRight: canvas.RotateDegrees(180); break;
            case SKEncodedOrigin.BottomLeft: canvas.Scale(1, -1); break;
            case SKEncodedOrigin.LeftTop: canvas.RotateDegrees(90); canvas.Scale(1, -1); break;
            case SKEncodedOrigin.RightTop: canvas.RotateDegrees(90); break;
            case SKEncodedOrigin.RightBottom: canvas.RotateDegrees(90); canvas.Scale(-1, 1); break;
            case SKEncodedOrigin.LeftBottom: canvas.RotateDegrees(270); break;
        }
    }
}
