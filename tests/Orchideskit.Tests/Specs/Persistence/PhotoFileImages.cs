using System.Text;
using SkiaSharp;
using Xunit;

namespace Orchideskit.Tests.Specs.Persistence;

internal static class PhotoFileImages
{
    // Four solid quadrants make mirrors, quarter turns and crop coordinates distinguishable
    // even after lossy compression. Sample the centres, away from the colour boundaries.
    internal static byte[] Picture(SKEncodedImageFormat format = SKEncodedImageFormat.Png,
        int width = 96, int height = 64)
    {
        using var bitmap = new SKBitmap(width, height);
        using var canvas = new SKCanvas(bitmap);
        using var paint = new SKPaint();
        var halfWidth = width / 2;
        var halfHeight = height / 2;
        canvas.Clear(SKColors.Red);
        paint.Color = SKColors.Lime;
        canvas.DrawRect(halfWidth, 0, halfWidth, halfHeight, paint);
        paint.Color = SKColors.Blue;
        canvas.DrawRect(0, halfHeight, halfWidth, halfHeight, paint);
        paint.Color = SKColors.Yellow;
        canvas.DrawRect(halfWidth, halfHeight, halfWidth, halfHeight, paint);
        using var image = SKImage.FromBitmap(bitmap);
        using var encoded = image.Encode(format, 100);
        return encoded.ToArray();
    }

    internal static byte[] Camera(byte orientation = 1, string capture = "2024:02:29 23:59:58")
    {
        var jpeg = Picture(SKEncodedImageFormat.Jpeg);
        // APP1 with little-endian TIFF. IFD0 has Orientation and the ExifIFD pointer.
        // DateTimeOriginal is at TIFF offset 56, including a terminating NUL.
        byte[] app1 =
        [
            0xff, 0xe1, 0, 84, 0x45, 0x78, 0x69, 0x66, 0, 0,
            0x49, 0x49, 42, 0, 8, 0, 0, 0,
            2, 0,
            0x12, 1, 3, 0, 1, 0, 0, 0, orientation, 0, 0, 0,
            0x69, 0x87, 4, 0, 1, 0, 0, 0, 38, 0, 0, 0,
            0, 0, 0, 0,
            1, 0,
            3, 0x90, 2, 0, 20, 0, 0, 0, 56, 0, 0, 0,
            0, 0, 0, 0,
            .. Encoding.ASCII.GetBytes(capture), 0
        ];
        return [.. jpeg[..2], .. app1, .. jpeg[2..]];
    }

    internal static byte[] ExcessiveDimensions()
    {
        var jpeg = Picture(SKEncodedImageFormat.Jpeg);
        // Give the tiny JPEG a 65,500 x 65,500 frame without allocating that many pixels.
        var frame = jpeg.AsSpan().IndexOf((ReadOnlySpan<byte>)[0xff, 0xc0]);
        Assert.True(frame > 0);
        ReadOnlySpan<byte> dimensions = [0xff, 0xdc, 0xff, 0xdc];
        dimensions.CopyTo(jpeg.AsSpan(frame + 5));
        return jpeg;
    }

    internal static byte[] BrokenExifPointer()
    {
        var jpeg = Camera();
        // The value of the second IFD0 entry starts 30 bytes into the TIFF data.
        // Point outside APP1 while leaving both the image and the date text intact.
        jpeg.AsSpan(12 + 30, 4).Fill(0xff);
        return jpeg;
    }

    internal static void AssertPicture(string path, int width = 96, int height = 64, string quadrants = "RGBY")
    {
        using var image = SKBitmap.Decode(path);
        Assert.NotNull(image);
        Assert.Equal((width, height), (image.Width, image.Height));
        char[] actual =
        [
            Colour(image.GetPixel(width / 4, height / 4)), Colour(image.GetPixel(3 * width / 4, height / 4)),
            Colour(image.GetPixel(width / 4, 3 * height / 4)), Colour(image.GetPixel(3 * width / 4, 3 * height / 4))
        ];
        Assert.Equal(quadrants, new string(actual));
    }

    private static char Colour(SKColor pixel) => pixel switch
    {
        { Red: > 180, Green: < 80, Blue: < 80 } => 'R',
        { Red: < 80, Green: > 180, Blue: < 80 } => 'G',
        { Red: < 80, Green: < 80, Blue: > 180 } => 'B',
        { Red: > 180, Green: > 180, Blue: < 80 } => 'Y',
        _ => '?'
    };
}
