using System.Data.Common;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Orchideskit;

public partial class EventPhotoWindow : Window
{
    public required OrchidStore Store { get; init; }

    public EventPhotoWindow()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            FocusFirst(Photos);
            // AlwaysSelected can already have selected the first row without raising SelectionChanged.
            UpdateActionNames();
        };
    }

    internal async Task<string?> ShowManager(MainWindow owner, Orchid plant, HistoryEntry entry,
        EventPicture[] pictures, HistoryEntry[] destinations)
    {
        DataContext = plant;
        SourceEvent.Content = entry;
        RequestedThemeVariant = owner.RequestedThemeVariant;
        Width = Math.Min(Width, owner.ClientSize.Width - 16);
        Height = Math.Min(Height, owner.ClientSize.Height - 32);
        Photos.ItemsSource = pictures;
        Destinations.ItemsSource = destinations;
        MoveAction.IsEnabled = destinations.Length > 0;
        if (!MoveAction.IsEnabled)
            MoveHint.Text = "To move a photo, add another event to this orchid first.";
        try
        {
            return await ShowDialog<string?>(owner);
        }
        finally
        {
            // Release the rows before History replaces its borrowed previews.
            Photos.ItemsSource = null;
        }
    }

    private static void FocusFirst(ListBox list)
    {
        list.SelectedIndex = 0;
        list.UpdateLayout();
        list.ContainerFromIndex(0)?.Focus(NavigationMethod.Tab);
    }

    private void SelectPhoto(object? sender, SelectionChangedEventArgs e) => UpdateActionNames();

    private void UpdateActionNames()
    {
        if (Photos.SelectedItem is not EventPicture picture)
            return;

        foreach (var action in new[] { MoveAction, ReplaceAction, RemoveAction })
            AutomationProperties.SetName(action, $"{action.Content} #{picture.Photo.Id}");
    }

    private void ChooseDestination(object? sender, RoutedEventArgs e)
    {
        if (!MoveAction.IsEffectivelyEnabled || !MoveAction.IsEffectivelyVisible ||
            Photos.SelectedItem is not EventPicture picture)
            return;

        Message.Text = null;
        Title = "Move photo";
        MovePrompt.Text = $"{picture.Number} will use the date of the event you choose.";
        ConfirmMove.IsEnabled = true;
        MovePage.IsVisible = true;
        FocusFirst(Destinations);
    }

    private async void MovePicture(object? sender, RoutedEventArgs e)
    {
        if (!ConfirmMove.IsEffectivelyEnabled || !ConfirmMove.IsEffectivelyVisible || DataContext is not Orchid plant ||
            Photos.SelectedItem is not EventPicture picture ||
            Destinations.SelectedItem is not HistoryEntry { EventId: long id } destination)
            return;

        Editor.IsEnabled = false;
        Message.Text = "Moving photo…";
        var saved = false;
        try
        {
            var store = Store;
            var photo = picture.Photo;
            saved = await Task.Run(() => store.MoveEventPhoto(plant.Id, photo, id));
            if (!saved)
            {
                Message.Text = "The photo or an event changed. Cancel and reopen the orchid to review History.";
                ConfirmMove.IsEnabled = false;
            }
        }
        catch (Exception error) when (error is DbException or IOException or UnauthorizedAccessException or
            NotSupportedException or ArgumentException or InvalidOperationException)
        {
            Message.Text = FileLinkException.Guidance(error) ??
                "Couldn’t move the photo. Check folder access and free space, then try again.";
        }

        Editor.IsEnabled = true;
        if (saved)
        {
            MovePage.IsVisible = false;
            Close($"{picture.Number} moved to {destination.Kind} · {destination.DateText} · Event #{id}.");
        }
        else if (!ConfirmMove.Focus(NavigationMethod.Tab))
            CancelAction.Focus(NavigationMethod.Tab);
    }

    private async void ChangePicture(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { IsEffectivelyEnabled: true, IsEffectivelyVisible: true } action ||
            DataContext is not Orchid plant || SourceEvent.Content is not HistoryEntry entry ||
            Photos.SelectedItem is not EventPicture picture)
            return;

        Editor.IsEnabled = false;
        Message.Text = null;
        string? status = null;
        try
        {
            status = await ReviewPicture(plant, entry, picture, action == ReplaceAction);
        }
        catch (Exception error) when (error is DbException or IOException or UnauthorizedAccessException or
            NotSupportedException or ArgumentException or InvalidOperationException)
        {
            Message.Text = FileLinkException.Guidance(error) ??
                "Couldn’t open the photo. Check file access or reopen the orchid and try again.";
        }

        Editor.IsEnabled = true;
        if (status is null)
            RestoreCommand(action);
        else
            Close(status);
    }

    private async Task<string?> ReviewPicture(Orchid plant, HistoryEntry entry, EventPicture picture, bool replace)
    {
        ReviewedPhoto? replacement = null;
        if (replace)
        {
            Message.Text = "Choosing a replacement…";
            var paths = await PhotoPicker.Choose(this, (Owner as MainWindow)?.PickPhotoPaths,
                "Replace event photo", replace: true);
            Message.Text = null;
            if (paths.Length == 0)
                return null;

            Message.Text = "Checking photo…";
            var store = Store;
            replacement = await Task.Run(() => store.ReviewPhotos(plant.Id, entry.EventId, paths).Single());
            Message.Text = null;
        }

        var change = new PhotoChangeWindow { Store = Store };
        if (!await change.ShowEventChange(this, plant, entry, picture, replacement))
            return null;

        // ShowDialog can resume before the child leaves OwnedWindows. Keep the manager
        // disabled until the child can no longer veto its owner's close.
        await Task.Yield();
        var result = replace ? "replaced in" : "removed from";
        var status = $"{picture.Number} {result} Event #{entry.EventId}.";
        return change.CleanupPending
            ? $"{status} Private files may remain. Reopen the collection to retry cleanup."
            : status;
    }

    private void RestoreCommand(Button action)
    {
        UpdateLayout();
        Photos.ScrollIntoView(Photos.SelectedIndex);
        action.Focus(NavigationMethod.Tab);
    }

    private void Cancel(object? sender, RoutedEventArgs e)
    {
        if (!CancelAction.IsEffectivelyEnabled)
            return;
        if (MovePage.IsVisible)
            BackToPhotos();
        else
            Close();
    }

    private void BackToPhotos()
    {
        MovePage.IsVisible = false;
        Message.Text = null;
        Title = "Manage photos";
        RestoreCommand(MoveAction);
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (!Editor.IsEnabled || e.CloseReason == WindowCloseReason.OwnerWindowClosing)
            e.Cancel = true;
        else if (MovePage.IsVisible)
        {
            e.Cancel = true;
            BackToPhotos();
        }
    }
}
