using Avalonia.Controls;
using Avalonia.Media.Imaging;

namespace Orchideskit;

internal sealed partial class SidebarThumbnail : Border
{
    public SidebarThumbnail() => InitializeComponent();

    internal void Show(Bitmap? picture)
    {
        Picture.Source = picture;
        Sprout.IsVisible = picture is null;
    }

    internal void Clear()
    {
        var bitmap = Picture.Source as Bitmap;
        Picture.Source = null;
        Sprout.IsVisible = false;
        bitmap?.Dispose();
    }
}
