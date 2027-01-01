using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Orchideskit;

public partial class MainWindow
{
    internal Action<long>? EventOriginalRead { get; set; }

    private bool CurrentDiaryPicture(OrchidStore store, int request, long orchidId, EventPicture picture) =>
        CurrentPicture(request) && _store == store &&
        OrchidList.SelectedItem is Orchid plant && plant.Id == orchidId &&
        PhotoAlbum.ShowingEvents && PhotoAlbum.SelectedEvent?.EventId == picture.Photo.EventId &&
        PhotoAlbum.EventPreview == picture;

    private async Task LoadDiaryPicture(OrchidStore store, int request, long orchidId, EventPicture picture)
    {
        try
        {
            var bytes = await Task.Run(() => store.EventPreview(orchidId, picture.Photo));
            if (CurrentDiaryPicture(store, request, orchidId, picture))
                PhotoAlbum.ShowEventPreview(bytes);
        }
        catch (Exception error) when (IsPhotoFailure(error))
        {
            if (!CurrentDiaryPicture(store, request, orchidId, picture))
                return;
            var guidance = FileLinkException.Guidance(error) ??
                "Couldn’t display the event photo. Check the original, folder access and free space.";
            PhotoAlbum.ShowEventPreview(null, $"{guidance} Choose Reload History.");
        }
    }

    private async void ChangeDiaryPhoto(object? sender, RoutedEventArgs e)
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

        var status = Message.Text;
        var position = Profile.Offset;
        var details = Details.Offset;
        var dates = PhotoAlbum.Rows.Scroll?.Offset;
        Workspace.IsEnabled = false;
        try
        {
            var result = await RunEventPhotoCommand(store, plant, entry, picture, action);
            if (result is null)
                return;

            status = result;
            await RefreshAfterDiarySave(status);
        }
        catch (Exception error) when (IsPhotoFailure(error))
        {
            status = FileLinkException.Guidance(error) ??
                "Couldn’t open the photo. Check file access or reopen the orchid and try again.";
            PhotoAlbum.ShowScreenNotice(status);
        }
        finally
        {
            Message.Text = status;
            Workspace.IsEnabled = true;
            if (SameDiaryTarget(action, picture))
            {
                RestorePhotoFocus(action, position, details);
                if (dates is { } offset && PhotoAlbum.Rows.Scroll is { } scroll)
                    scroll.Offset = offset;
            }
            else
                FinishEventSelectionChange();
        }
    }

    private Task RefreshAfterDiarySave(string status)
    {
        Message.Text = status;
        // Full screen announces the result separately from any later read failure.
        PhotoAlbum.ShowScreenNotice(status);
        return RefreshTimeline(savedChange: _beforeScreen is null ? status + " " : null);
    }

    private bool SameDiaryTarget(Button action, EventPicture before)
    {
        if (PhotoAlbum.EventPreview == before)
            return true;

        // A successful replacement keeps the position and ID, but receives a fresh file key.
        return action != PhotoAlbum.RemoveAction && PhotoAlbum.EventPreview?.Photo is { } current &&
            current.EventId == before.Photo.EventId && current.Id == before.Photo.Id &&
            (action == PhotoAlbum.ReplaceAction || current.Key == before.Photo.Key);
    }

    private async Task<string?> RunEventPhotoCommand(OrchidStore store, Orchid plant, HistoryEntry entry,
        EventPicture picture, Button action)
    {
        if (action == PhotoAlbum.EditAction)
        {
            var edit = new ProfilePhotoWindow(plant, entry, [picture]) { Store = store, Title = "Edit photo" };
            return await edit.ShowReview(this) ? $"Caption saved for {picture.Number} in Event #{entry.EventId}." : null;
        }

        ReviewedPhoto? replacement = null;
        if (action == PhotoAlbum.ReplaceAction)
        {
            var selection = await ChoosePhotos(store, plant.Id, replace: true, eventId: entry.EventId);
            if (selection.Length == 0)
                return null;
            replacement = selection.Single();
            Message.Text = null;
        }
        else if (action != PhotoAlbum.RemoveAction)
            return null;

        var change = new PhotoChangeWindow { Store = store };
        if (!await change.ShowEventChange(this, plant, entry, picture, replacement))
            return null;
        var result = replacement is null ? "removed from" : "replaced in";
        var status = $"{picture.Number} {result} Event #{entry.EventId}.";
        return change.CleanupPending
            ? $"{status} Private files may remain. Reopen the collection to retry cleanup."
            : status;
    }

    private void FinishEventSelectionChange()
    {
        if (!PhotoAlbum.ShowingEvents)
            return;
        if (PhotoAlbum.EventPreview is null && !PhotoAlbum.ReloadAction.IsVisible)
        {
            ReturnToProfile();
            return;
        }

        // Never leave focus on Remove after a successful change of selection.
        var target = PhotoAlbum.ReloadAction.IsVisible ? PhotoAlbum.ReloadAction : PhotoAlbum.ReturnAction;
        RestorePhotoFocus(target, default, default);
    }
}
