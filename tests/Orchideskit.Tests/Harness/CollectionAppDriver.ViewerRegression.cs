using Avalonia.Input;
using Avalonia.Media.Imaging;
using SkiaSharp;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    internal void EscapeFromViewerGrid()
    {
        Assert.True(DiaryButton(ShowSelected).IsEffectivelyEnabled);
        Assert.Empty(DiaryButtons(BackToPreview));
        Press(Window, PhysicalKey.Escape);
        Assert.Empty(DiaryButtons(ShowSelected));
        AssertFullyVisible(Assert.Single(ViewPhotoButtons), ProfileViewer);
    }

    internal SKColor[] DisplayedOriginalPixels(int width, int height)
    {
        Assert.True(ViewerCommand(BackToPreview).IsEffectivelyEnabled);
        var displayed = Assert.IsAssignableFrom<Bitmap>(SelectedPicture.Source);
        using var stream = new MemoryStream();
        displayed.Save(stream, PngBitmapEncoderOptions.Default);
        using var bitmap = SKBitmap.Decode(stream.ToArray());
        Assert.NotNull(bitmap);
        Assert.Equal((width, height), (bitmap.Width, bitmap.Height));
        return bitmap.Pixels;
    }
}
