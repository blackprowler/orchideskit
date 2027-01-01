using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Orchideskit;

public partial class MainWindow
{
    private enum HistoryPhotoCommand { Add, EditCaptions, Manage }

    private EventPicture[] _eventPictures = [];

    private void ClearTimeline()
    {
        _pendingHistoryReturn = null;
        if (PhotoAlbum.ShowingEvents)
        {
            ++_pictureRequest;
            PhotoAlbum.ClearEvents();
        }
        Timeline.ItemsSource = null;
        Timeline.ItemTemplate = null;
        foreach (var picture in _eventPictures)
            picture.Clear();
        _eventPictures = [];
    }

    private static (IReadOnlyList<HistoryEntry> Entries, List<EventPhoto> Photos, Exception? Failure)
        ReadHistory(OrchidStore store, long orchidId)
    {
        var entries = store.History(orchidId);
        if (!entries.Any(entry => entry.EventId.HasValue))
            return (entries, [], null);

        try
        {
            return (entries, store.EventPhotos(orchidId), null);
        }
        catch (Exception error) when (IsPhotoFailure(error))
        {
            // Photo metadata is optional for reading and correcting the events.
            return (entries, [], error);
        }
    }

    private void ShowTimeline((IReadOnlyList<HistoryEntry> Entries, List<EventPhoto> Photos, Exception? Failure) history,
        string? confirmation, string? savedChange)
    {
        var (entries, photos, failure) = history;
        var matching = entries.Where(entry => entry.EventId.HasValue)
            .GroupBy(entry => (entry.Kind.Trim(), entry.Date?.Trim(), entry.Note.Trim()))
            .Where(group => group.Count() > 1)
            .SelectMany(group => group).ToHashSet();
        _eventPictures = photos.Select(photo => new EventPicture(photo)).ToArray();
        var byEvent = _eventPictures.ToLookup(picture => picture.Photo.EventId);
        Timeline.ItemTemplate = new FuncDataTemplate<HistoryEntry>((entry, _) =>
            entry is { EventId: long id }
                ? new TimelineRow(entry, matching.Contains(entry), byEvent[id].ToArray())
                : new TimelineRow(), supportsRecycling: false);
        Timeline.ItemsSource = entries;
        TimelineMessage.Text = confirmation ?? (entries.Count == 0 ? "No events yet." : null);
        if (failure is not null)
            OfferHistoryPhotoReload(failure, confirmation ?? savedChange);
        else
            QueueEventPictures(confirmation ?? savedChange);
    }

    private void QueueEventPictures(string? confirmation = null)
    {
        if (_store is not { } store || OrchidList.SelectedItem is not Orchid plant ||
            _eventPictures.Length == 0 || _closeAfterReads || _recoveryDrain is not null)
            return;

        _pendingReads++;
        _pictureLoad = LoadEventPictures(store, _timelineRequest, plant.Id, confirmation);
    }

    private bool CurrentEventPictures(int request) =>
        request == _timelineRequest && !_closeAfterReads && _recoveryDrain is null;

    private bool CurrentEventPictures(OrchidStore store, int request, long orchidId) =>
        CurrentEventPictures(request) && _store == store && OrchidList.SelectedItem is Orchid plant && plant.Id == orchidId;

    private async Task LoadEventPictures(OrchidStore store, int request, long orchidId, string? confirmation)
    {
        try
        {
            // Share the profile and sidebar queue. A superseded History may finish one
            // read, but cannot open the next file or deliver to a later selection.
            await _pictureLoad;
            foreach (var picture in _eventPictures)
            {
                if (!CurrentEventPictures(store, request, orchidId))
                    return;
                if (picture.Picture is null && !picture.Failed)
                    await LoadEventPicture(store, request, orchidId, picture, confirmation);
            }
        }
        finally
        {
            CompleteRead();
        }
    }

    private async Task LoadEventPicture(OrchidStore store, int request, long orchidId, EventPicture picture,
        string? confirmation)
    {
        try
        {
            var bytes = await Task.Run(() => store.EventThumbnail(orchidId, picture.Photo));
            if (CurrentEventPictures(store, request, orchidId))
                picture.Show(bytes);
        }
        catch (Exception error) when (IsPhotoFailure(error))
        {
            if (!CurrentEventPictures(store, request, orchidId))
                return;
            picture.Clear(failed: true);
            OfferHistoryPhotoReload(error, confirmation);
        }
    }

    private void OfferHistoryPhotoReload(Exception error, string? confirmation)
    {
        var feedback = FileLinkException.Guidance(error) ??
            "Couldn’t display all event photos. Check folder access and free space.";
        TimelineMessage.Text = $"{confirmation?.TrimEnd()} {feedback} Choose Reload History.".TrimStart();
        ReloadHistoryAction.IsVisible = true;
        if (PhotoAlbum.ShowingEvents)
            PhotoAlbum.Feedback(events: true, TimelineMessage.Text);
        if (Timeline.IsKeyboardFocusWithin && FocusManager?.GetFocusedElement() is Button action)
            action.BringIntoView();
        else if (AddEventAction.IsFocused)
            EventFeedback.BringIntoView();
    }

    private async void TimelineCommand(object? sender, RoutedEventArgs e)
    {
        if (e.Source is not Button { IsEffectivelyEnabled: true, IsEffectivelyVisible: true } action ||
            action.DataContext is not HistoryEntry { EventId: not null } entry ||
            action.FindAncestorOfType<TimelineRow>() is not { } row)
            return;

        if (action == row.EditAction || action == row.AddChildAction)
            OpenEvent(sender, e);
        else if (action == row.CountAction || action.Content is EventPicture)
        {
            if (OrchidList.SelectedItem is Orchid plant && MoreAction.IsEffectivelyEnabled)
                OpenDiary(plant, entry.EventId, (action.Content as EventPicture)?.Photo);
        }
        else if (action == row.AddPhotosAction)
            await OpenEventPhotos(entry, HistoryPhotoCommand.Add);
        else if (action == row.EditCaptionsAction)
            await OpenEventPhotos(entry, HistoryPhotoCommand.EditCaptions);
        else if (action == row.ManagePhotosAction)
            await OpenEventPhotos(entry, HistoryPhotoCommand.Manage);
    }

    private async Task OpenEventPhotos(HistoryEntry entry, HistoryPhotoCommand command)
    {
        if (_store is not { } store || OrchidList.SelectedItem is not Orchid plant || !MoreAction.IsEffectivelyEnabled)
            return;

        var request = _timelineRequest;
        var status = Message.Text;
        var position = Profile.Offset;
        var details = Details.Offset;
        Workspace.IsEnabled = false;
        try
        {
            var change = await ReviewEventPhotos(store, plant, entry, command);
            if (change is null)
                return;

            status = change;
            if (request == _timelineRequest)
            {
                var refresh = RefreshTimeline(savedChange: status + " ");
                request = _timelineRequest;
                await refresh;
            }
        }
        catch (Exception error) when (IsPhotoFailure(error))
        {
            status = FileLinkException.Guidance(error) ??
                "Couldn’t open the event photos. Check the files or reopen the orchid and try again.";
        }
        finally
        {
            Message.Text = status;
            Workspace.IsEnabled = true;
            if (request == _timelineRequest)
                RestorePhotoFocus(HistoryPhotoAction(entry, command), position, details);
        }
    }

    private async Task<string?> ReviewEventPhotos(OrchidStore store, Orchid plant, HistoryEntry entry,
        HistoryPhotoCommand command)
    {
        ProfilePhotoWindow review;
        if (command == HistoryPhotoCommand.Add)
        {
            var selection = await ChoosePhotos(store, plant.Id, replace: false, eventId: entry.EventId);
            if (selection.Length == 0)
                return null;
            review = new ProfilePhotoWindow(plant, selection, entry) { Store = store };
        }
        else
        {
            var pictures = _eventPictures.Where(picture => picture.Photo.EventId == entry.EventId).ToArray();
            if (pictures.Length == 0)
                return null;
            if (command == HistoryPhotoCommand.Manage)
            {
                var destinations = Timeline.Items.OfType<HistoryEntry>()
                    .Where(other => other.EventId.HasValue && other.EventId != entry.EventId).ToArray();
                var manager = new EventPhotoWindow { Store = store };
                Message.Text = null;
                return await manager.ShowManager(this, plant, entry, pictures, destinations);
            }
            review = new ProfilePhotoWindow(plant, entry, pictures) { Store = store };
        }

        Message.Text = null;
        return await review.ShowReview(this) ? $"Photos saved for orchid #{plant.Id}." : null;
    }

    private Button HistoryPhotoAction(HistoryEntry entry, HistoryPhotoCommand command)
    {
        Profile.UpdateLayout();
        if (TimelineContainer(entry.EventId)?.FindDescendantOfType<TimelineRow>() is not { } row)
            return ReloadHistoryAction.IsVisible ? ReloadHistoryAction : AddEventAction;
        return command switch
        {
            HistoryPhotoCommand.Manage when row.ManagePhotosAction.IsVisible => row.ManagePhotosAction,
            HistoryPhotoCommand.EditCaptions when row.EditCaptionsAction.IsVisible => row.EditCaptionsAction,
            _ => row.AddPhotosAction
        };
    }
}
