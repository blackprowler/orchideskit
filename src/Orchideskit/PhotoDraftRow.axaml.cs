using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media.Imaging;

namespace Orchideskit;

public partial class PhotoDraftRow : UserControl
{
    internal ReviewedPhoto? SourcePhoto { get; }
    internal bool Included => Fields.IsVisible && (!AddAnyway.IsVisible || AddAnyway.IsChecked == true);
    internal string? Date => string.IsNullOrWhiteSpace(DateInput.Text) ? null : DateInput.Text.Trim();
    internal string Caption => CaptionInput.Text ?? "";

    public PhotoDraftRow() => InitializeComponent();

    internal PhotoDraftRow(ReviewedPhoto source, int number) : this()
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

        SetFields($"photo {number}, {name}", source.CaptureDate, "");
        if (source.Duplicate)
        {
            Problem.Text = "Duplicate in this selection or in Profile photos. Skipped unless you add it anyway.";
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
        Preview.Source = row.Picture.Source;
        SetFields($"photo #{photo.Id}", photo.Date, photo.Caption);
    }

    internal void ShowPreview()
    {
        if (SourcePhoto?.Thumbnail is { } bytes)
            Preview.Source = ProfilePhotoRow.DecodeThumbnail(bytes);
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
        var image = Preview.Source as Bitmap;
        Preview.Source = null;
        // An existing picture is borrowed from the profile until this editor closes.
        if (SourcePhoto is not null)
            image?.Dispose();
    }
}
