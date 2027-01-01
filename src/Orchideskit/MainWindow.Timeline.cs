using System.Data.Common;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Orchideskit;

public partial class MainWindow
{
    private int _activityRequest;
    private long? _reviewEventId;
    private string? _activityConfirmation;

    private async void OpenActivity(object? sender, RoutedEventArgs e)
    {
        if (sender != Activity.Reload)
        {
            Activity.ShowingRemoved = sender == Activity.SwitchList && !Activity.ShowingRemoved;
            _activityConfirmation = null;
            _reviewEventId = sender == Receipt.ReviewEntries ? Receipt.EventId : null;
            if (_reviewEventId.HasValue)
                Activity.Clear();
        }
        await RefreshActivity();
    }

    private async Task RefreshActivity(string? status = null)
    {
        if (_store is not { } store)
            return;

        var request = ++_activityRequest;
        bool StillCurrent() => request == _activityRequest && !_closeAfterReads;
        if (!Activity.IsVisible)
            Activity.BackupStatus.Text = _backupProgress;
        Activity.IsVisible = true;
        Entry.IsVisible = false;
        UpdateHeader();
        Activity.Loading();
        _pendingReads++;
        try
        {
            if (Activity.ShowingRemoved)
            {
                var removed = await Task.Run(store.RecentlyRemoved);
                if (StillCurrent())
                    Activity.ShowRemoved(removed, status);
            }
            else
            {
                var sessions = await Task.Run(store.Activity);
                if (StillCurrent())
                    Activity.ShowSessions(sessions, _reviewEventId, status);
            }
        }
        catch (Exception ex) when (ex is DbException or IOException or UnauthorizedAccessException or FormatException)
        {
            if (StillCurrent())
                Activity.ShowFailure(_activityConfirmation, FileLinkException.Guidance(ex));
        }
        finally
        {
            CompleteRead();
        }
    }

    private ActivityEntry[] RemovalTargets(Button action)
    {
        if (action == Activity.ChangeEntries)
            return Activity.CheckedEntries();

        var target = action == Activity.RestoreEntry ? Activity.SelectedRemoval : Activity.SelectedEntry;
        return target is null ? [] : [target];
    }

    private async void ChangeEventRemoval(object? sender, RoutedEventArgs e)
    {
        if (_store is null || sender is not Button action || !action.IsEffectivelyVisible || !action.IsEffectivelyEnabled)
            return;

        var restoring = Activity.ShowingRemoved;
        var targets = RemovalTargets(action);
        if (targets.Length == 0 || targets.Any(entry => entry.RemovedUtc.HasValue != restoring))
            return;

        var preview = new EventRemovalWindow(targets, _orchids)
        {
            Store = _store,
            RequestedThemeVariant = RequestedThemeVariant
        };
        if (!await preview.ShowDialog<bool>(this))
        {
            action.Focus(NavigationMethod.Tab);
            return;
        }

        _reviewEventId = null;
        var change = restoring ? "restored" : "removed";
        _activityConfirmation = targets.Length == 1
            ? $"Entry {change} for orchid #{targets[0].OrchidId}. "
            : $"{targets.Length} entries {change}. ";
        Activity.EndSelection();
        Activity.ClearSelectedEntry();
        Receipt.Clear();
        var refresh = RefreshActivity(_activityConfirmation.TrimEnd());
        if (OrchidList.SelectedItem is Orchid plant && targets.Any(entry => entry.OrchidId == plant.Id))
            await RefreshTimeline(savedChange: _activityConfirmation);
        await refresh;
    }

    private async Task RefreshTimeline(bool eventSaved = false, long? editedId = null, bool addingChildren = false,
        string? savedChange = null)
    {
        // A later selection can even return to the same ID before this read finishes.
        var request = ++_timelineRequest;
        ClearTimeline();
        ReloadHistoryAction.IsVisible = false;
        if (_store is not { } store || OrchidList.SelectedItem is not Orchid plant)
            return;

        var confirmation = eventSaved ? $"Event saved for {plant.Name} #{plant.Id}." : null;
        TimelineMessage.Text = "Opening history…";
        _pendingReads++;
        try
        {
            var history = await Task.Run(() => ReadHistory(store, plant.Id));
            if (request != _timelineRequest || _closeAfterReads)
                return;
            ShowTimeline(history, confirmation, savedChange);
        }
        catch (Exception ex) when (IsPhotoFailure(ex))
        {
            if (request == _timelineRequest)
            {
                TimelineMessage.Text = HistoryFailure(ex, confirmation, savedChange);
                ReloadHistoryAction.IsVisible = true;
            }
        }
        finally
        {
            CompleteRead();
        }

        if (request != _timelineRequest || !IsVisible)
            return;
        FinishHistoryReturn(request);
        if (PhotoAlbum.ShowingEvents)
            ShowDiaryEvents();
        if (eventSaved && AddEventAction.IsFocused)
            RevealSavedTimelineEvent(editedId, addingChildren);
    }

    private static string HistoryFailure(Exception error, string? confirmation, string? savedChange)
    {
        var failure = confirmation is not null
            ? "Couldn’t refresh events. Check folder access and choose Reload History."
            : "Couldn’t load events. Check access to the data folder and choose Reload History.";
        if (FileLinkException.Guidance(error) is { } guidance)
            failure = $"{guidance} Choose Reload History.";
        return confirmation is not null ? $"{confirmation} {failure}" : savedChange + failure;
    }

    private async void ReloadHistory(object? sender, RoutedEventArgs e)
    {
        AddEventAction.Focus(NavigationMethod.Tab);
        await RefreshTimeline();
    }

    private Control? TimelineContainer(long? eventId) =>
        eventId is long id
            ? Timeline.GetRealizedContainers().FirstOrDefault(c => c.DataContext is HistoryEntry entry && entry.EventId == id)
            : null;

    private void RevealSavedTimelineEvent(long? editedId, bool addingChildren)
    {
        Profile.UpdateLayout();
        var row = TimelineContainer(editedId);
        if (row?.FindDescendantOfType<TimelineRow>() is { } item)
        {
            var action = addingChildren ? item.AddChildAction : item.EditAction;
            action.Focus(NavigationMethod.Tab);
            if (row.Bounds.Height <= Profile.Viewport.Height)
                row.BringIntoView();
            else
                action.BringIntoView();
        }
        else
            EventFeedback.BringIntoView();
    }

    private async void OpenSelectionEvent(object? sender, RoutedEventArgs e)
    {
        if (_store is null || Review.CheckedPlants.Count == 0)
            return;

        var editor = new EventWindow(Review.CheckedPlants)
        {
            Store = _store,
            PickPhotoPaths = PickPhotoPaths,
            RequestedThemeVariant = RequestedThemeVariant,
            Width = Math.Min(800, ClientSize.Width)
        };
        var saved = await ShowEventEditor(editor);
        if (saved is null)
        {
            Review.AddEvent.Focus(NavigationMethod.Tab);
            return;
        }

        var recipients = editor.SavedRecipients;
        var plant = recipients.FirstOrDefault(p => p.MatchesName(SearchInput.Text ?? "")) ?? recipients[0];
        EndSelection();
        RefreshResults(plant);
        // Selection starts the normal History read. Keep its failure and retry separate from the receipt.
        OrchidList.SelectedItem = plant;
        OrchidList.ScrollIntoView(plant);
        Receipt.Confirm(saved, recipients);
        // On the first selection the receipt isn't attached until the profile lays out.
        Profile.UpdateLayout();
        Receipt.FocusConfirmation();
    }

    private async void EditActivityEntries(object? sender, RoutedEventArgs e)
    {
        if (Activity.ShowingRemoved)
            return;

        var targets = Activity.CheckedEntries();
        if (_store is null || targets.Length == 0)
            return;

        var editor = new ActivityBatchWindow(targets)
        {
            Store = _store,
            Width = Math.Min(800, ClientSize.Width),
            RequestedThemeVariant = RequestedThemeVariant
        };
        var changes = await editor.ShowDialog<ActivityChanges?>(this);
        if (changes is null)
        {
            Activity.EditEntries.Focus(NavigationMethod.Tab);
            return;
        }

        Activity.EndSelection();
        _reviewEventId = targets[0].Event.EventId;
        _activityConfirmation = targets.Length == 1 ? "Changes saved for 1 entry. " : $"Changes saved for {targets.Length} entries. ";
        var current = OrchidList.SelectedItem is Orchid plant && targets.Any(t => t.OrchidId == plant.Id);
        if (current)
            Receipt.Clear();
        var dates = targets.Where(t => t.Event.Kind == "Division" && changes.Date is not null)
            .ToDictionary(t => t.Event.EventId!.Value, t => changes.Apply(t).Event.Date);
        var linksChanged = _orchids.Any(p => p.Origin is { } origin &&
            dates.TryGetValue(origin.EventId, out var date) && date != origin.Date);
        if (linksChanged)
            RefreshDivisionLinks([], dates);

        var refresh = RefreshActivity(_activityConfirmation.TrimEnd());
        if (current && !linksChanged)
            await RefreshTimeline(eventSaved: true);
        await refresh;
    }

    private async void OpenEvent(object? sender, RoutedEventArgs e)
    {
        var correction = sender == Activity.Edit;
        var plant = correction ? ActivityOrchid() : OrchidList.SelectedItem as Orchid;
        if (_store is null || !Entry.IsEnabled || plant is null || e.Source is not Button { IsEffectivelyEnabled: true } action)
            return;

        var entry = correction ? Activity.SelectedEntry?.Event : action.DataContext as HistoryEntry;
        if (correction && entry?.EventId is null)
            return;
        var addingChildren = action.Name == nameof(TimelineRow.AddChildAction);
        var editor = new EventWindow
        {
            DataContext = plant,
            Store = _store,
            PickPhotoPaths = PickPhotoPaths,
            RequestedThemeVariant = RequestedThemeVariant,
            Original = entry,
            HasChildren = entry?.HasChildren(_orchids) == true,
            PreviewRequired = correction,
            AddingChildren = addingChildren
        };
        var saved = await ShowEventEditor(editor);
        if (saved is null)
        {
            action.Focus(NavigationMethod.Tab);
            return;
        }
        await EventSaved(editor, plant, saved);
    }

    private async Task<HistoryEntry?> ShowEventEditor(EventWindow editor)
    {
        // The modal editor vetoes owner closure only while picking, reviewing or saving.
        using (editor.AddPhotosAction.Bind(IsEnabledProperty, BackupAction.GetObservable(IsEnabledProperty)))
            return await editor.ShowDialog<HistoryEntry?>(this);
    }

    private async Task EventSaved(EventWindow editor, Orchid plant, HistoryEntry saved)
    {
        var entry = editor.Original;
        var current = OrchidList.SelectedItem is Orchid selected && selected.Id == plant.Id;
        if (current)
            Receipt.Clear();
        var linksChanged = editor.SavedChildren.Count > 0 || (editor.HasChildren && saved.Date != entry?.Date);
        if (linksChanged)
            RefreshDivisionLinks(editor.SavedChildren, new Dictionary<long, string?> { [saved.EventId!.Value] = saved.Date });
        if (editor.PreviewRequired)
        {
            _activityConfirmation = $"Changes saved for {plant.Name} #{plant.Id}. ";
            var refresh = RefreshActivity();
            // Rebuilding the list already starts a History read for the open profile.
            if (current && !linksChanged)
                await RefreshTimeline(eventSaved: true);
            await refresh;
            return;
        }
        // A different selection already started its own History read.
        if (!current)
            return;

        if (entry is null)
            Receipt.Confirm(saved);
        AddEventAction.Focus(NavigationMethod.Tab);
        await RefreshTimeline(eventSaved: true, editedId: entry?.EventId, addingChildren: editor.AddingChildren);
    }

    private void RefreshDivisionLinks(IReadOnlyList<Orchid> children, Dictionary<long, string?> dates)
    {
        // The profile links and the list both hold the children's original division date.
        for (var i = 0; i < _orchids.Count; i++)
            if (_orchids[i].Origin is { } origin && dates.TryGetValue(origin.EventId, out var date))
                _orchids[i] = _orchids[i] with { Origin = origin with { Date = date } };
        _orchids.InsertRange(0, children.Reverse());

        // The current profile may be a child whose immutable origin was just replaced.
        var plant = OrchidList.SelectedItem is Orchid selected
            ? _orchids.Single(p => p.Id == selected.Id) : null;
        RefreshResults(plant);
        if (plant is null)
            return;
        OrchidList.SelectedItem = plant;
        OrchidList.ScrollIntoView(plant);
    }
}
