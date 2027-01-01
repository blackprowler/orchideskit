using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Orchideskit;

public partial class MainWindow
{
    private async Task LoadDiaryPicture(OrchidStore store, int request, long orchidId, EventPicture picture)
    {
        bool StillSelected() => CurrentPicture(request) && _store == store &&
            OrchidList.SelectedItem is Orchid plant && plant.Id == orchidId &&
            PhotoAlbum.ShowingEvents && PhotoAlbum.SelectedEvent?.EventId == picture.Photo.EventId &&
            PhotoAlbum.EventPreview == picture;

        try
        {
            var bytes = await Task.Run(() => store.EventPreview(orchidId, picture.Photo));
            if (StillSelected())
                PhotoAlbum.ShowEventPreview(bytes);
        }
        catch (Exception error) when (IsPhotoFailure(error))
        {
            if (!StillSelected())
                return;
            var guidance = FileLinkException.Guidance(error) ??
                "Couldn’t display the event photo. Check the original, folder access and free space.";
            PhotoAlbum.ShowEventPreview(null, $"{guidance} Choose Reload History.");
        }
    }

    private async void RemoveDiaryPhoto(object? sender, RoutedEventArgs e)
    {
        if (!PhotoAlbum.ShowingEvents)
        {
            OpenPhotos(sender, e);
            return;
        }
        if (sender is not Button { IsEffectivelyEnabled: true, IsEffectivelyVisible: true } action ||
            _store is not { } store || OrchidList.SelectedItem is not Orchid plant ||
            PhotoAlbum.SelectedEvent is not { } entry || PhotoAlbum.EventPreview is not { } picture ||
            entry.EventId != picture.Photo.EventId || !MoreAction.IsEffectivelyEnabled)
            return;

        var position = Profile.Offset;
        var details = Details.Offset;
        Workspace.IsEnabled = false;
        try
        {
            var change = new PhotoChangeWindow { Store = store };
            if (!await change.ShowEventChange(this, plant, entry, picture, replacement: null))
                return;

            var status = $"{picture.Number} removed from Event #{entry.EventId}.";
            if (change.CleanupPending)
                status += " Private files may remain. Reopen the collection to retry cleanup.";
            Message.Text = status;
            await RefreshTimeline(savedChange: status + " ");
        }
        catch (Exception error) when (IsPhotoFailure(error))
        {
            Message.Text = FileLinkException.Guidance(error) ??
                "Couldn’t open the photo. Check file access or reopen the orchid and try again.";
        }
        finally
        {
            Workspace.IsEnabled = true;
            if (PhotoAlbum.EventPreview == picture)
                RestorePhotoFocus(action, position, details);
            else
                FinishEventRemoval();
        }
    }

    private void FinishEventRemoval()
    {
        if (!PhotoAlbum.ShowingEvents)
            return;
        if (PhotoAlbum.EventPreview is null && !PhotoAlbum.ReloadAction.IsVisible)
        {
            ReturnToProfile();
            return;
        }

        // Never leave focus on Remove after a successful change of selection.
        var target = PhotoAlbum.ReloadAction.IsVisible ? PhotoAlbum.ReloadAction : PhotoAlbum.BackAction;
        RestorePhotoFocus(target, default, default);
    }
}
