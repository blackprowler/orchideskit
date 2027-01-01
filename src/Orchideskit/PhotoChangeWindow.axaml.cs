using System.ComponentModel;
using System.Data.Common;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;

namespace Orchideskit;

public partial class PhotoChangeWindow : Window
{
    private Func<(bool Saved, bool CleanupPending)>? _save;
    private bool _forEvent;
    private string _missingPreview = "Couldn’t display this picture. Choose Cancel, then Reload photos and try again.";

    public required OrchidStore Store { get; init; }
    internal bool CleanupPending { get; private set; }

    public PhotoChangeWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => Cancel.Focus(NavigationMethod.Tab);
        Cancel.Click += (_, _) => Close(false);
    }

    internal async Task<bool> ShowChange(Window owner, Orchid plant, ProfilePhotoRow row, ProfilePhoto target,
        ReviewedPhoto? replacement)
    {
        var store = Store;
        _save = () => store.ChangeProfilePicture(plant.Id, target, replacement);
        PhotoLabel.Text = target.Main ? $"Main photo #{target.Id}" : $"Photo #{target.Id}";
        DateLabel.Text = row.DateLabel.Text;
        Caption.Text = target.Caption;
        Prepare(owner, plant, replacement);
        if (replacement is not null)
            return await ReviewReplacement(owner, replacement);

        void UpdatePreview()
        {
            var matches = row.Photo == target;
            ShowRemovalPreview(matches ? row.Picture : null, !matches || row.PictureFailed);
        }

        UpdatePreview();
        row.PictureChanged += UpdatePreview;
        try
        {
            return await ShowDialog<bool>(owner);
        }
        finally
        {
            row.PictureChanged -= UpdatePreview;
            Picture.Source = null;
        }
    }

    internal async Task<bool> ShowEventChange(Window owner, Orchid plant, HistoryEntry entry, EventPicture picture,
        ReviewedPhoto? replacement)
    {
        var store = Store;
        var target = picture.Photo;
        _forEvent = true;
        _missingPreview = owner is EventPhotoWindow
            ? "Couldn’t display this picture. Close both dialogs, then choose Reload History and try again."
            : "Couldn’t display this picture. Choose Cancel, then Reload History and try again.";
        _save = () => store.ChangeEventPicture(plant.Id, target, replacement);
        PhotoLabel.Text = picture.Number;
        DateLabel.Text = $"{entry.Kind} · {entry.DateText} · Event #{target.EventId}";
        Caption.Text = target.Caption;
        Prepare(owner, plant, replacement);
        if (replacement is not null)
            return await ReviewReplacement(owner, replacement);

        // Each preview belongs to one immutable event, photo ID and file key.
        void UpdatePreview(object? sender, PropertyChangedEventArgs e) =>
            ShowRemovalPreview(picture.Picture, picture.Failed);

        ShowRemovalPreview(picture.Picture, picture.Failed);
        picture.PropertyChanged += UpdatePreview;
        try
        {
            return await ShowDialog<bool>(owner);
        }
        finally
        {
            picture.PropertyChanged -= UpdatePreview;
            Picture.Source = null;
        }
    }

    private void Prepare(Window owner, Orchid plant, ReviewedPhoto? replacement)
    {
        DataContext = plant;
        RequestedThemeVariant = owner.RequestedThemeVariant;
        Width = Math.Min(Width, owner.ClientSize.Width - 16);
        Frame.Width = Width < 740 ? 252 : 282;
        Frame.Height = Frame.Width;
        if (replacement is null)
        {
            Title = "Remove photo?";
            ApplyAction.Content = "Remove";
            Prompt.Text = _forEvent
                ? "Permanently remove this picture and its edits from Event photos? " +
                    "You can’t undo this. The event and the source file on disk will stay untouched."
                : "Permanently remove this picture and its edits from Profile photos? " +
                    "You can’t undo this. The source file on disk will stay untouched.";
            AutomationProperties.SetName(Picture, PhotoLabel.Text);
        }
    }

    private async Task<bool> ReviewReplacement(Window owner, ReviewedPhoto replacement)
    {
        Title = "Replace photo?";
        ApplyAction.Content = "Replace";
        var details = _forEvent
            ? "Replace this picture in Event photos? The event, date and caption stay the same."
            : "Replace this picture in Profile photos? The date, caption and main choice stay the same.";
        Prompt.Text = $"{details} This resets the crop and rotation. Both source files stay untouched.";
        FileName.Text = Path.GetFileName(replacement.Path);
        var album = _forEvent ? "Event photos" : "Profile photos";
        Warning.Text = replacement.Problem ?? (replacement.Duplicate
            ? $"This picture is already in {album}. Choose Replace to use it anyway."
            : null);
        AutomationProperties.SetName(Picture, $"Replacement, {FileName.Text}");
        using var bitmap = replacement.Thumbnail is { } bytes ? ProfilePhotoRow.DecodeThumbnail(bytes) : null;
        Picture.Source = bitmap;
        Frame.IsVisible = bitmap is not null;
        ApplyAction.IsEnabled = bitmap is not null;
        try
        {
            return await ShowDialog<bool>(owner);
        }
        finally
        {
            Picture.Source = null;
        }
    }

    private void ShowRemovalPreview(Bitmap? image, bool failed)
    {
        Picture.Source = image;
        ApplyAction.IsEnabled = image is not null;
        if (failed)
            Message.Text = _missingPreview;
        else
            Message.Text = image is null ? "Loading photo…" : null;
    }

    private async void ApplyChange(object? sender, RoutedEventArgs e)
    {
        if (!ApplyAction.IsEffectivelyEnabled || !IsVisible || Picture.Source is null || _save is not { } save)
            return;

        Editor.IsEnabled = false;
        Message.Text = "Saving…";
        var saved = false;
        try
        {
            (saved, CleanupPending) = await Task.Run(save);
            if (!saved)
            {
                Message.Text = _forEvent
                    ? "The photo or event changed. Cancel and reopen the orchid to review History."
                    : "This picture changed. Cancel and reopen the profile to review the current photos.";
                ApplyAction.IsEnabled = false;
            }
        }
        catch (PhotoChangedException error)
        {
            Message.Text = error.Message;
            ApplyAction.IsEnabled = false;
        }
        catch (Exception error) when (error is DbException or IOException or UnauthorizedAccessException or
            NotSupportedException or ArgumentException or InvalidOperationException)
        {
            Message.Text = FileLinkException.Guidance(error) ??
                "Couldn’t save. Check the original files, folder access and free space, then try again.";
        }

        Editor.IsEnabled = true;
        if (saved)
            Close(true);
        else if (!ApplyAction.Focus(NavigationMethod.Tab))
            Cancel.Focus(NavigationMethod.Tab);
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (!Editor.IsEnabled || e.CloseReason == WindowCloseReason.OwnerWindowClosing)
            e.Cancel = true;
    }
}
