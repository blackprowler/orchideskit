using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Orchideskit;

public partial class MainWindow
{
    private EventPicture[] _eventPictures = [];

    private void ClearTimeline()
    {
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
        if (_store is not { } store || _eventPictures.Length == 0 || _closeAfterReads || _recoveryDrain is not null)
            return;

        _pendingReads++;
        _pictureLoad = LoadEventPictures(store, _timelineRequest, confirmation);
    }

    private bool CurrentEventPictures(int request) =>
        request == _timelineRequest && !_closeAfterReads && _recoveryDrain is null;

    private async Task LoadEventPictures(OrchidStore store, int request, string? confirmation)
    {
        try
        {
            // Share the profile and sidebar queue. A superseded History may finish one
            // read, but cannot open the next file or deliver to a later selection.
            await _pictureLoad;
            foreach (var picture in _eventPictures)
            {
                if (!CurrentEventPictures(request))
                    return;
                if (picture.Picture is null && !picture.Failed)
                    await LoadEventPicture(store, request, picture, confirmation);
            }
        }
        finally
        {
            CompleteRead();
        }
    }

    private async Task LoadEventPicture(OrchidStore store, int request, EventPicture picture, string? confirmation)
    {
        try
        {
            var bytes = await Task.Run(() => store.EventThumbnail(picture.Photo));
            if (CurrentEventPictures(request))
                picture.Show(bytes);
        }
        catch (Exception error) when (IsPhotoFailure(error))
        {
            if (!CurrentEventPictures(request))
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
        else if (action == row.AddPhotosAction || action == row.EditCaptionsAction)
            await OpenEventPhotos(entry, action == row.EditCaptionsAction);
    }

    private async Task OpenEventPhotos(HistoryEntry entry, bool edit)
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
            if (!await ReviewEventPhotos(store, plant, entry, edit))
                return;

            status = $"Photos saved for orchid #{plant.Id}.";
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
                RestorePhotoFocus(HistoryPhotoAction(entry, edit), position, details);
        }
    }

    private async Task<bool> ReviewEventPhotos(OrchidStore store, Orchid plant, HistoryEntry entry, bool edit)
    {
        ProfilePhotoWindow review;
        if (edit)
        {
            var pictures = _eventPictures.Where(picture => picture.Photo.EventId == entry.EventId).ToArray();
            if (pictures.Length == 0)
                return false;
            review = new ProfilePhotoWindow(plant, entry, pictures) { Store = store };
        }
        else
        {
            var selection = await ChoosePhotos(store, plant.Id, replace: false, eventId: entry.EventId);
            if (selection.Length == 0)
                return false;
            review = new ProfilePhotoWindow(plant, selection, entry) { Store = store };
        }

        Message.Text = null;
        return await review.ShowReview(this);
    }

    private Button HistoryPhotoAction(HistoryEntry entry, bool edit)
    {
        Profile.UpdateLayout();
        if (TimelineContainer(entry.EventId)?.FindDescendantOfType<TimelineRow>() is { } row)
            return edit && row.EditCaptionsAction.IsVisible ? row.EditCaptionsAction : row.AddPhotosAction;
        return ReloadHistoryAction.IsVisible ? ReloadHistoryAction : AddEventAction;
    }
}
