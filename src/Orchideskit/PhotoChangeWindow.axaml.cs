using System.Data.Common;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Orchideskit;

public partial class PhotoChangeWindow : Window
{
    private ProfilePhoto? _photo;
    private ReviewedPhoto? _replacement;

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
        DataContext = plant;
        RequestedThemeVariant = owner.RequestedThemeVariant;
        Width = Math.Min(Width, owner.ClientSize.Width - 16);
        Frame.Width = Width < 740 ? 252 : 282;
        Frame.Height = Frame.Width;
        _photo = target;
        _replacement = replacement;
        PhotoLabel.Text = _photo.Main ? $"Main photo #{_photo.Id}" : $"Photo #{_photo.Id}";
        DateLabel.Text = row.DateLabel.Text;
        Caption.Text = _photo.Caption;
        if (replacement is null)
        {
            Title = "Remove photo?";
            ApplyAction.Content = "Remove";
            Prompt.Text = "Permanently remove this picture and its edits from Profile photos? " +
                "You can’t undo this. The source file on disk will stay untouched.";
            AutomationProperties.SetName(Picture, PhotoLabel.Text);
            return await ReviewRemoval(owner, row);
        }

        Title = "Replace photo?";
        ApplyAction.Content = "Replace";
        Prompt.Text = "Replace this picture in Profile photos? The date, caption and main choice stay the same. " +
            "This resets the crop and rotation. Both source files stay untouched.";
        FileName.Text = Path.GetFileName(replacement.Path);
        Warning.Text = replacement.Problem ?? (replacement.Duplicate
            ? "This picture is already in Profile photos. Choose Replace to use it anyway."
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

    private async Task<bool> ReviewRemoval(Window owner, ProfilePhotoRow row)
    {
        // The album owns the bitmap. Follow only the picture selected for this confirmation.
        void UpdatePreview()
        {
            var matches = row.Photo == _photo;
            Picture.Source = matches ? row.Picture : null;
            ApplyAction.IsEnabled = Picture.Source is not null;
            if (!matches || row.PictureFailed)
                Message.Text = "Couldn’t display this picture. Choose Cancel, then Reload photos and try again.";
            else
                Message.Text = Picture.Source is null ? "Loading photo…" : null;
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

    private async void ApplyChange(object? sender, RoutedEventArgs e)
    {
        if (!ApplyAction.IsEffectivelyEnabled || !IsVisible || Picture.Source is null ||
            _photo is not { } photo || DataContext is not Orchid plant)
            return;

        Editor.IsEnabled = false;
        Message.Text = "Saving…";
        var saved = false;
        try
        {
            var store = Store;
            var replacement = _replacement;
            (saved, CleanupPending) = await Task.Run(() => store.ChangeProfilePicture(plant.Id, photo, replacement));
            if (!saved)
            {
                Message.Text = "This picture changed. Cancel and reopen the profile to review the current photos.";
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
