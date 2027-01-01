using System.ComponentModel;
using Avalonia.Media.Imaging;

namespace Orchideskit;

// The owning view supplies a History thumbnail or fitted diary image. Dialogs can borrow it while it loads.
internal sealed class EventPicture(EventPhoto photo) : INotifyPropertyChanged
{
    internal EventPhoto Photo => photo;
    public string Number => $"Photo #{photo.Id}";
    public string Caption => photo.Caption;
    public string Label => Caption.Length == 0 ? Number : $"{Number}, {Caption}";
    public Bitmap? Picture { get; private set; }
    public bool Failed { get; private set; }
    public string? PreviewStatus
    {
        get
        {
            if (Failed)
                return "No preview";
            return Picture is null ? "Loading…" : null;
        }
    }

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
