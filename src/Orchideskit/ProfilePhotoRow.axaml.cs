using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Orchideskit;

internal sealed partial class ProfilePhotoRow : ListBoxItem
{
    private Image? _thumbnail;

    public ProfilePhotoRow() => InitializeComponent();

    protected override Type StyleKeyOverride => typeof(ListBoxItem);

    public required ProfilePhoto Photo
    {
        get;
        init
        {
            field = value;
            DateLabel.Text = Orchid.FormatDate(value.Date) ?? "Date unknown";
            Number.Text = value.Main ? $"Photo #{value.Id} · Main photo" : $"Photo #{value.Id}";
            AutomationProperties.SetName(this, $"{Number.Text}, {DateLabel.Text}");
        }
    }

    internal Bitmap? Picture { get; private set; }
    internal bool PictureFailed { get; private set; }
    internal event Action? PictureChanged;
    internal bool NeedsPicture => !PictureFailed && Picture is null;
    internal bool NeedsThumbnail => _thumbnail is { Source: null };

    internal Button CreateTile(int position)
    {
        _thumbnail = new Image { Width = 192, Height = 192, Stretch = Stretch.UniformToFill };
        AutomationProperties.SetAccessibilityView(_thumbnail, AccessibilityView.Raw);
        var caption = Photo.Caption.Length == 0 ? $"Photo #{Photo.Id}" : Photo.Caption;
        var label = new TextBlock
        {
            Text = $"{position} · {caption}",
            TextWrapping = TextWrapping.Wrap,
            MaxLines = 2,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(6, 4)
        };
        var tile = new Button
        {
            Classes = { "tile" },
            Content = new StackPanel { Width = 192, Children = { _thumbnail, label } }
        };
        AutomationProperties.SetName(tile, $"{Number.Text}, {DateLabel.Text}, {Photo.Caption}".TrimEnd(' ', ','));
        return tile;
    }

    internal static Bitmap DecodeThumbnail(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes, writable: false);
        return new Bitmap(stream);
    }

    internal void ShowThumbnail(byte[] bytes)
    {
        if (_thumbnail is not null)
            _thumbnail.Source = DecodeThumbnail(bytes);
    }

    internal void ClearThumbnail()
    {
        if (_thumbnail is null)
            return;
        var bitmap = _thumbnail.Source as Bitmap;
        _thumbnail.Source = null;
        _thumbnail = null;
        bitmap?.Dispose();
    }

    internal void ShowPicture(byte[] bytes) => SetPicture(bytes, failed: false);

    internal void ClearPicture(bool failed = false) => SetPicture(null, failed);

    private void SetPicture(byte[]? bytes, bool failed)
    {
        var previous = Picture;
        Picture = bytes is null ? null : DecodeThumbnail(bytes);
        PictureFailed = failed;
        // The diary and any open dialog borrow this bitmap until the notification returns.
        PictureChanged?.Invoke();
        previous?.Dispose();
    }
}
