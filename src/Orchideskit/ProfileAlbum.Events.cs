using Avalonia.Automation;
using Avalonia.Controls;

namespace Orchideskit;

internal sealed partial class ProfileAlbum
{
    private sealed class EventDate : ListBoxItem
    {
        internal EventDate(HistoryEntry entry, EventPicture[] pictures)
        {
            Entry = entry;
            Pictures = pictures;
            Classes.Add("eventDate");
            Content = entry;
            AutomationProperties.SetName(this, $"Event #{entry.EventId}, {entry.Description}");
        }

        protected override Type StyleKeyOverride => typeof(ListBoxItem);
        internal HistoryEntry Entry { get; }
        internal EventPicture[] Pictures { get; }
    }

    private long? _eventId;
    private long? _eventPhotoId;
    private int _eventPosition;
    private string? _profileMessage;
    private string? _eventMessage;
    private string? _previewMessage;

    internal bool ShowingEvents { get; private set; }
    internal HistoryEntry? SelectedEvent => (Rows.SelectedItem as EventDate)?.Entry;
    internal EventPicture? EventPreview { get; private set; }

    private int PhotoIndex => ShowingEvents ? _eventPosition : _position;
    private int PhotoCount => Rows.SelectedItem is EventDate date ? date.Pictures.Length : Rows.ItemCount;

    private void SetAlbum(bool events)
    {
        CloseViewer();
        ShowingEvents = events;
        MarkChoice(ProfileChoice, !events);
        MarkChoice(EventChoice, events);
        AutomationProperties.SetName(Rows, events ? "Event photos" : "Profile photos");
        ProfilePhotoHeading.IsVisible = AddAction.IsVisible = MainChoice.IsVisible = !events;
        EnterScreen.IsVisible = !events && !ExitScreen.IsVisible;
        EventHeading.IsVisible = events;
        ShowFeedback();
        if (!ExitScreen.IsVisible && Diary.Bounds.Width > 0)
            LayoutDates(Diary.Bounds.Width >= 660);
    }

    private static void MarkChoice(Button choice, bool selected)
    {
        choice.Classes.Set("current", selected);
        AutomationProperties.SetName(choice, selected ? $"{choice.Content}, selected" : $"{choice.Content}");
    }

    internal void Feedback(bool events, string? message)
    {
        if (events)
            _eventMessage = message;
        else
            _profileMessage = message;
        ShowFeedback();
    }

    private void ShowFeedback()
    {
        var message = ShowingEvents ? _previewMessage ?? _eventMessage : _profileMessage;
        Message.Text = message;
        ReloadAction.Content = ShowingEvents ? "Reload History" : "Reload photos";
        ReloadAction.IsVisible = message is not null;
    }

    internal void ClearEvents()
    {
        if (!ShowingEvents)
            return;

        CloseViewer();
        EmptyAlbum.Text = "Opening event photos…";
    }

    internal void OpenEvents(IEnumerable<HistoryEntry> history, EventPicture[] pictures, long? eventId = null,
        EventPhoto? preview = null)
    {
        SetAlbum(events: true);
        if (eventId.HasValue)
        {
            _eventId = eventId;
            _eventPhotoId = preview?.Id;
            _eventPosition = 0;
        }

        var groups = pictures.ToLookup(picture => picture.Photo.EventId);
        var dates = new List<EventDate>();
        foreach (var entry in history)
        {
            if (entry.EventId is long id && groups.Contains(id))
                dates.Add(new EventDate(entry, groups[id].ToArray()));
        }
        if (dates.Count == 0)
        {
            if (_eventMessage is null)
                EmptyAlbum.Text = "No event photos yet. Add photos to an event in History.";
            return;
        }

        Rows.ItemsSource = dates;
        Diary.IsVisible = true;
        _opening = true;
        Rows.SelectedItem = dates.Find(date => date.Entry.EventId == _eventId) ?? dates[0];
        _opening = false;
    }

    private void SelectEvent(EventDate date)
    {
        var index = 0;
        if (_eventId == date.Entry.EventId)
        {
            index = Array.FindIndex(date.Pictures, picture => picture.Photo.Id == _eventPhotoId);
            if (index < 0)
                index = _eventPosition < date.Pictures.Length ? _eventPosition : 0;
        }
        _eventId = date.Entry.EventId;
        EventHeading.Content = date.Entry;
        ShowEventPhoto(date, index);
    }

    private void ShowEventPhoto(EventDate date, int index)
    {
        // Stepping within one event keeps the date selected, so SelectPhoto won't reset the viewer.
        if (EventPreview is not null)
        {
            ResetInspection();
            ClearEventPreview();
        }
        _eventPosition = index;
        var photo = date.Pictures[index].Photo;
        _eventPhotoId = photo.Id;
        // The diary owns just this fitted image. History keeps its independent square thumbnails.
        EventPreview = new EventPicture(photo);
        Number.Text = EventPreview.Label;
        Caption.Text = photo.Caption;
        var target = $"#{photo.Id}, {index + 1} of {PhotoCount}, {date.Entry.Kind}, {date.Entry.DateText}, Event #{photo.EventId}";
        foreach (var action in new[] { EditAction, ReplaceAction, RemoveAction })
            AutomationProperties.SetName(action, $"{action.Content} {target}");
        DisplayPicture();
        SetGrid(false);
    }

    private void ClearEventPreview()
    {
        if (EventPreview is not { } preview)
            return;

        Picture.Source = null;
        EventPreview = null;
        preview.Clear();
        if (_previewMessage is not null)
        {
            _previewMessage = null;
            ShowFeedback();
        }
    }

    internal void ShowEventPreview(byte[]? bytes, string? failure = null)
    {
        if (bytes is null)
        {
            EventPreview?.Clear(failed: true);
            _previewMessage = failure;
            ShowFeedback();
        }
        else
            EventPreview?.Show(bytes);
        DisplayPicture();
    }
}
