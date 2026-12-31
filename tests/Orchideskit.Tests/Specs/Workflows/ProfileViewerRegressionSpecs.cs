using System.Buffers.Binary;
using Orchideskit.Tests.Harness;
using SkiaSharp;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class ProfileViewerRegressionSpecs
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task EscapeFromTheGridLeavesFullScreenThenReturnsToTheProfileWithoutDismissingAHiddenOriginal(
        bool fullScreen) =>
        CollectionAppDriver.RunWithSetupAsync(db =>
        {
            SeedAlbum(db);
            var notes = string.Concat(Enumerable.Repeat("Check for new roots.\n", 45));
            Assert.True(new OrchidStore(db).SaveNotes(5, notes));
        }, async app =>
        {
            app.Search("Vanda");
            await app.SelectOrchidAsync(5);
            await app.WaitForMainPreviewAsync();
            var offset = await app.OpenViewerFromProfileAsync();
            app.StepInViewer(next: true, keyboard: true);
            await app.AssertDiaryPhotoAsync(1, 2, 2, "2021", "Blue pot", main: true);
            await app.InspectOriginalAsync(keyboard: true);
            await app.OpenDiaryGridAsync(keyboard: true);
            if (fullScreen)
            {
                app.EnterFullScreen(keyboard: true);
                app.ExitFullScreen(escape: true);
            }
            app.EscapeFromViewerGrid();
            app.AssertViewerReturn(offset);
        }, new(720, 600));

    [Fact]
    public Task CameraOrientationTurnsTheOriginalWithoutChangingItsPixels() =>
        MainPhotoSkia.RunAsync(CompareOriginalsAsync);

    private static Task CompareOriginalsAsync() =>
        CollectionAppDriver.RunWithSetupAsync(db =>
        {
            SeedPair(db);
            var pixels = TwoPixelWebp();
            var plain = Download(db, "plain.webp", pixels);
            var turned = Download(db, "turned.webp", WithCameraOrientation(pixels));
            new OrchidStore(db).Import(5, null, [(plain, "2024", "Plain"), (turned, "2023", "Turned")]);
        }, async app =>
        {
            await app.OpenPhotoProfileByKeyboardAsync(5);
            await app.WaitForMainPreviewAsync();
            await app.EnterProfileAlbumAsync(keyboard: true);
            await app.InspectOriginalAsync(keyboard: true);
            var plain = app.DisplayedOriginalPixels(2, 1);
            Assert.Equal((byte)128, plain[0].Alpha);
            Assert.Equal(SKColors.Blue, plain[1]);
            app.StepInViewer(next: true, keyboard: true);
            await app.InspectOriginalAsync(keyboard: true);
            // A clockwise quarter turn maps left-to-right to top-to-bottom.
            var turned = app.DisplayedOriginalPixels(1, 2);
            Assert.Equal(plain[0].Alpha, turned[0].Alpha);
            Assert.Equal(plain, turned);
        }, entryPoint: typeof(SkiaPhotoReview));

    private static byte[] TwoPixelWebp()
    {
        using var bitmap = new SKBitmap(2, 1);
        bitmap.Erase(SKColors.Transparent);
        bitmap.SetPixel(0, 0, new SKColor(255, 0, 0, 128));
        bitmap.SetPixel(1, 0, SKColors.Blue);
        using var pixels = bitmap.PeekPixels();
        Assert.NotNull(pixels);
        using var encoded = pixels.Encode(new SKWebpEncoderOptions(SKWebpEncoderCompression.Lossless, 100));
        Assert.NotNull(encoded);
        return encoded.ToArray();
    }

    private static byte[] WithCameraOrientation(byte[] plain)
    {
        // Keep the entire lossless bitstream. WebP stores the camera's TIFF directory
        // directly in EXIF, without the JPEG marker, length or six-byte Exif prefix.
        Assert.True(plain.AsSpan(12).StartsWith("VP8L"u8));
        var camera = Camera(6);
        var length = BinaryPrimitives.ReadUInt16BigEndian(camera.AsSpan(4)) - 8;
        var tiff = camera.AsSpan(12, length);
        byte[] turned =
        [
            .. plain[..12], .. "VP8X"u8, 10, 0, 0, 0,
            0x18, 0, 0, 0, 1, 0, 0, 0, 0, 0, // Alpha and EXIF, 2 × 1 canvas.
            .. plain[12..], .. "EXIF"u8, checked((byte)length), 0, 0, 0, .. tiff
        ];
        BinaryPrimitives.WriteInt32LittleEndian(turned.AsSpan(4), turned.Length - 8);
        using var data = SKData.CreateCopy(turned);
        using var codec = SKCodec.Create(data);
        Assert.NotNull(codec);
        Assert.Equal(SKEncodedOrigin.RightTop, codec.EncodedOrigin);
        return turned;
    }
}
