using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    internal void AssertAlbumSquare(int index, int side)
    {
        var picture = AlbumPicture(index);
        picture.BringIntoView();
        Window.UpdateLayout();
        Assert.Equal(new Size(side, side), picture.Bounds.Size);
        AssertFullyVisible(picture, AlbumViewer);
    }

    internal PixelSize AlbumPreviewPixels(int index)
    {
        var picture = AlbumPicture(index);
        Assert.True(picture.Stretch is Stretch.Uniform or Stretch.UniformToFill);
        return Assert.IsAssignableFrom<Bitmap>(picture.Source).PixelSize;
    }
}
