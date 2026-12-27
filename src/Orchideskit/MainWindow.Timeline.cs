using System.Data.Common;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Orchideskit;

public partial class MainWindow
{
    private async Task RefreshTimeline(bool eventSaved = false, long? editedId = null, bool addingChildren = false)
    {
        // A later selection can even return to the same ID before this read finishes.
        var request = ++_timelineRequest;
        Timeline.ItemsSource = null;
        ReloadHistoryAction.IsVisible = false;
        if (_store is not { } store || OrchidList.SelectedItem is not Orchid plant)
            return;

        var confirmation = eventSaved ? $"Event saved for {plant.Name} #{plant.Id}." : null;
        TimelineMessage.Text = "Opening history…";
        _pendingTimelineReads++;
        try
        {
            var entries = await Task.Run(() => store.History(plant.Id));
            if (request != _timelineRequest)
                return;
            Timeline.ItemsSource = entries;
            TimelineMessage.Text = confirmation ?? (entries.Count == 0 ? "No events yet." : null);
        }
        catch (DbException)
        {
            if (request == _timelineRequest)
            {
                TimelineMessage.Text = eventSaved
                    ? $"{confirmation} Couldn’t refresh events. Check folder access and choose Reload History."
                    : "Couldn’t load events. Check access to the data folder and choose Reload History.";
                ReloadHistoryAction.IsVisible = true;
            }
        }
        finally
        {
            CompleteTimelineRead();
        }

        if (eventSaved && request == _timelineRequest && AddEventAction.IsFocused)
            RevealSavedTimelineEvent(editedId, addingChildren);
    }

    private async void ReloadHistory(object? sender, RoutedEventArgs e)
    {
        AddEventAction.Focus(NavigationMethod.Tab);
        await RefreshTimeline();
    }

    private void CompleteTimelineRead()
    {
        if (--_pendingTimelineReads == 0 && _closeAfterTimelineReads)
        {
            _closeAfterTimelineReads = false;
            Workspace.IsEnabled = true;
            Close();
        }
    }

    private void RevealSavedTimelineEvent(long? editedId, bool addingChildren)
    {
        Profile.UpdateLayout();
        var row = editedId is long id
            ? Timeline.GetRealizedContainers().FirstOrDefault(c => c.DataContext is HistoryEntry entry && entry.EventId == id)
            : null;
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
            TimelineMessage.BringIntoView();
    }

    private async void OpenSelectionEvent(object? sender, RoutedEventArgs e)
    {
        if (_store is null || Review.CheckedPlants.Count == 0)
            return;

        var editor = new EventWindow(Review.CheckedPlants) { Store = _store, Width = Math.Min(800, ClientSize.Width) };
        var saved = await editor.ShowDialog<HistoryEntry?>(this);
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
        Receipt.Confirm(saved.Kind, recipients);
        // On the first selection the receipt isn't attached until the profile lays out.
        Profile.UpdateLayout();
        Receipt.FocusConfirmation();
    }

    private async void OpenEvent(object? sender, RoutedEventArgs e)
    {
        if (_store is null || OrchidList.SelectedItem is not Orchid plant || e.Source is not Button action)
            return;

        var entry = action.DataContext as HistoryEntry;
        var addingChildren = action.Name == nameof(TimelineRow.AddChildAction);
        var editor = new EventWindow
        {
            DataContext = plant,
            Store = _store,
            Original = entry,
            HasChildren = entry?.HasChildren(_orchids) == true,
            AddingChildren = addingChildren
        };
        var saved = await editor.ShowDialog<HistoryEntry?>(this);
        if (saved is null)
        {
            action.Focus(NavigationMethod.Tab);
            return;
        }
        Receipt.Clear();
        if (editor.SavedChildren.Count > 0 || (editor.HasChildren && saved.Date != entry?.Date))
        {
            // The profile links and the list both hold the children's original division date.
            for (var i = 0; i < _orchids.Count; i++)
                if (_orchids[i].Origin is { } origin && origin.EventId == saved.EventId)
                    _orchids[i] = _orchids[i] with { Origin = origin with { Date = saved.Date } };
            _orchids.InsertRange(0, editor.SavedChildren.Reverse());
            RefreshDivisionLinks(plant);
        }
        AddEventAction.Focus(NavigationMethod.Tab);
        await RefreshTimeline(eventSaved: true, editedId: entry?.EventId, addingChildren: addingChildren);
    }

    private void RefreshDivisionLinks(Orchid plant)
    {
        RefreshResults(plant);
        OrchidList.SelectedItem = plant;
        OrchidList.ScrollIntoView(plant);
    }
}
