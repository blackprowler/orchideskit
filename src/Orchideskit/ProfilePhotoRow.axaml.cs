using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media.Imaging;

namespace Orchideskit;

public partial class ProfilePhotoRow : UserControl
{
    public ProfilePhotoRow() => InitializeComponent();

    internal ProfilePhoto Photo => (ProfilePhoto)DataContext!;

    internal void ShowPhoto(ProfilePhoto photo)
    {
        DataContext = photo;
        DateLabel.Text = Orchid.FormatDate(photo.Date) ?? "Date unknown";
        Caption.Text = photo.Caption;
        AutomationProperties.SetName(EditAction, $"Edit photo #{photo.Id}, {DateLabel.Text}");
    }

    internal static Bitmap DecodeThumbnail(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes, writable: false);
        return new Bitmap(stream);
    }

    internal void ClearPicture()
    {
        var bitmap = Picture.Source as Bitmap;
        Picture.Source = null;
        bitmap?.Dispose();
    }
}
