using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media.Imaging;

namespace Orchideskit;

public partial class ProfilePhotoRow : UserControl
{
    private bool _fullSize;

    public ProfilePhotoRow() => InitializeComponent();

    internal ProfilePhoto Photo => (ProfilePhoto)DataContext!;
    internal bool PictureFailed { get; private set; }
    internal event Action? PictureChanged;
    internal bool NeedsPicture => !PictureFailed && (Picture.Source is null || _fullSize != Photo.Main);

    internal void ShowPhoto(ProfilePhoto photo)
    {
        // A replacement keeps its ID. Never reuse pixels from the previous key.
        if (DataContext is ProfilePhoto old && old.Key != photo.Key)
            ClearPicture();
        DataContext = photo;
        PictureFailed = false;
        DateLabel.Text = Orchid.FormatDate(photo.Date) ?? "Date unknown";
        Number.Text = $"#{photo.Id}";
        Caption.Text = photo.Caption;
        MainLabel.IsVisible = photo.Main;
        MainAction.IsVisible = !photo.Main;
        foreach (var action in new[] { EditAction, MainAction, ReplaceAction, RemoveAction })
            AutomationProperties.SetName(action, $"{action.Content} #{photo.Id}, {DateLabel.Text}");
    }

    internal static Bitmap DecodeThumbnail(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes, writable: false);
        return new Bitmap(stream);
    }

    internal void ShowPicture(byte[] bytes) => SetPicture(bytes, failed: false);

    internal void ClearPicture(bool failed = false) => SetPicture(null, failed);

    private void SetPicture(byte[]? bytes, bool failed)
    {
        var previous = Picture.Source as Bitmap;
        Picture.Source = bytes is null ? null : DecodeThumbnail(bytes);
        _fullSize = bytes is not null && Photo.Main;
        PictureFailed = failed;
        PictureChanged?.Invoke();
        previous?.Dispose();
    }
}
