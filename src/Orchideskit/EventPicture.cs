using System.ComponentModel;
using Avalonia.Media.Imaging;

namespace Orchideskit;

// History owns the preview. An open caption editor can borrow it, even while it loads.
internal sealed class EventPicture(EventPhoto photo) : INotifyPropertyChanged
{
    internal EventPhoto Photo => photo;
    public string Label => photo.Caption.Length == 0 ? $"Photo #{photo.Id}" : $"Photo #{photo.Id}, {photo.Caption}";
    public Bitmap? Picture { get; private set; }
    public bool Failed { get; private set; }
    public event PropertyChangedEventHandler? PropertyChanged;

    internal void Show(byte[] bytes) => SetPicture(bytes, false);

    internal void Clear(bool failed = false) => SetPicture(null, failed);

    private void SetPicture(byte[]? bytes, bool failed)
    {
        var previous = Picture;
        Picture = bytes is null ? null : ProfilePhotoRow.DecodeThumbnail(bytes);
        Failed = failed;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
        previous?.Dispose();
    }
}
