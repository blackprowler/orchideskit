using System.ComponentModel;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media.Imaging;

namespace Orchideskit;

public partial class PhotoDraftRow : UserControl
{
    private readonly ProfilePhotoRow? _savedRow;
    private readonly EventPicture? _eventPicture;

    internal ReviewedPhoto? SourcePhoto { get; }
    internal bool Included => Fields.IsVisible && (!AddAnyway.IsVisible || AddAnyway.IsChecked == true);
    internal string? Date => string.IsNullOrWhiteSpace(DateInput.Text) ? null : DateInput.Text.Trim();
    internal string Caption => CaptionInput.Text ?? "";

    public PhotoDraftRow() => InitializeComponent();

    internal PhotoDraftRow(ReviewedPhoto source, int number, bool eventPhoto) : this()
    {
        SourcePhoto = source;
        var name = Path.GetFileName(source.Path);
        FileName.Text = name;
        if (source.Problem is not null)
        {
            Problem.Text = source.Problem;
            Fields.IsVisible = false;
            return;
        }

        DateField.IsVisible = !eventPhoto;
        SetFields($"photo {number}, {name}", eventPhoto ? null : source.CaptureDate, "");
        RowBorder.Padding = new Thickness(0, 10);
        Frame.VerticalAlignment = VerticalAlignment.Center;
        Details.VerticalAlignment = VerticalAlignment.Center;
        Details.Spacing = 12;
        if (source.Duplicate)
        {
            Problem.Text = eventPhoto
                ? "Duplicate in this selection, the draft or Event photos. Skipped unless you add it anyway."
                : "Duplicate in this selection or in Profile photos. Skipped unless you add it anyway.";
            AddAnyway.IsVisible = true;
            AutomationProperties.SetName(AddAnyway, $"Add anyway, photo {number}, {name}");
            Fields.IsEnabled = false;
            AddAnyway.IsCheckedChanged += (_, _) => Fields.IsEnabled = Included;
        }
    }

    internal PhotoDraftRow(ProfilePhotoRow row) : this()
    {
        var photo = row.Photo;
        FileName.Text = $"Photo #{photo.Id}";
        SetFields($"photo #{photo.Id}", photo.Date, photo.Caption);
        // The album owns the bitmap and may still be loading it when editing starts.
        _savedRow = row;
        row.PictureChanged += FollowPicture;
        FollowPicture();
    }

    internal PhotoDraftRow(EventPicture picture) : this()
    {
        _eventPicture = picture;
        DateField.IsVisible = false;
        Frame.IsVisible = true;
        FileName.Text = $"Photo #{picture.Photo.Id}";
        SetFields($"photo #{picture.Photo.Id}", null, picture.Photo.Caption);
        picture.PropertyChanged += FollowEventPicture;
        ShowEventPicture(picture);
    }

    private void FollowPicture() => Preview.Source = _savedRow?.Picture;

    private void FollowEventPicture(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is EventPicture picture)
            ShowEventPicture(picture);
    }

    private void ShowEventPicture(EventPicture picture)
    {
        Preview.Source = picture.Picture;
        Problem.Text = picture.Failed ? "Preview unavailable." : null;
    }

    internal PhotoImport Import()
    {
        var source = SourcePhoto!;
        return new PhotoImport(source.Path, Date, Caption, source.Digest);
    }

    internal Bitmap TakePreview()
    {
        var picture = (Bitmap)Preview.Source!;
        Preview.Source = null;
        return picture;
    }

    internal void ShowPreview()
    {
        if (SourcePhoto?.Thumbnail is { } bytes)
            Preview.Source = ProfilePhotoRow.DecodeThumbnail(bytes);
    }

    internal void LayoutReview(double width, bool batch)
    {
        if (SourcePhoto?.Thumbnail is null)
            return;

        var narrow = width < 680;
        Entry.ColumnSpacing = narrow ? 20 : 24;
        // Below the normal narrow size give the date and Calendar priority.
        var dateWidth = DateField.IsVisible ? Math.Max(245, 16 * FontSize) : 12 * FontSize;
        var available = width - Entry.ColumnSpacing;
        var side = Math.Clamp(available - dateWidth, 80, narrow ? 252 : 282);
        Frame.Width = side;
        Frame.Height = side;

        var inline = DateField.IsVisible && batch && !narrow && available - side >= dateWidth + 18 + 12 * FontSize;
        Fields.ColumnDefinitions[0].Width = new GridLength(inline ? dateWidth : 0);
        Fields.ColumnSpacing = inline ? 18 : 0;
        Fields.RowSpacing = inline ? 0 : 12;
        Grid.SetColumn(DateField, inline ? 0 : 1);
        Grid.SetRow(CaptionField, inline || !DateField.IsVisible ? 0 : 1);
    }

    private void SetFields(string label, string? date, string caption)
    {
        AutomationProperties.SetName(DateInput, $"Date for {label}");
        AutomationProperties.SetName(CaptionInput, $"Caption for {label}");
        CalendarAction.DateName = $"Date for {label}";
        DateInput.Text = date;
        CaptionInput.Text = caption;
    }

    internal void ReleasePreview()
    {
        var owned = SourcePhoto is null ? null : Preview.Source as Bitmap;
        if (_savedRow is not null)
            _savedRow.PictureChanged -= FollowPicture;
        if (_eventPicture is not null)
            _eventPicture.PropertyChanged -= FollowEventPicture;
        Preview.Source = null;
        owned?.Dispose();
    }
}
