using System.Data.Common;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Orchideskit;

public partial class MainWindow
{
    private async Task RefreshTimeline(bool eventSaved = false, long? editedId = null)
    {
        // A later selection can even return to the same ID before this read finishes.
        var request = ++_timelineRequest;
        Timeline.ItemsSource = null;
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
                TimelineMessage.Text = eventSaved
                    ? $"{confirmation} Couldn’t refresh events. Check folder access and open History to reload them."
                    : "Couldn’t load events. Check access to the data folder and reopen History.";
        }
        finally
        {
            CompleteTimelineRead();
        }

        if (eventSaved && request == _timelineRequest && AddEventAction.IsFocused)
            RevealSavedTimelineEvent(editedId);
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

    private void RevealSavedTimelineEvent(long? editedId)
    {
        Profile.UpdateLayout();
        var row = editedId is long id
            ? Timeline.GetRealizedContainers().FirstOrDefault(c => c.DataContext is HistoryEntry entry && entry.EventId == id)
            : null;
        if (row is not null)
        {
            row.FindDescendantOfType<Button>()?.Focus(NavigationMethod.Tab);
            row.BringIntoView();
        }
        else
            TimelineMessage.BringIntoView();
    }

    public static FuncValueConverter<string, Geometry> EventIcon { get; } = new(kind =>
        StreamGeometry.Parse(kind switch
        {
            "Bloom" => "M7 6a3 3 0 1 1 6 0 3.2 3.2 0 1 1 2 6 3.1 3.1 0 1 1-5 3 3.1 3.1 0 1 1-5-3 3.2 3.2 0 1 1 2-6Z M8 10a2 2 0 1 0 4 0a2 2 0 1 0-4 0",
            "Repotting" => "M10 11V9Q3 9 3 3Q10 3 10 9Q10 3 17 2Q17 9 10 9 M4 11H16L14 18H6Z",
            "Fertilizing" => "M10 2Q4 10 4 12A6 6 0 0 0 16 12Q16 10 10 2Z M7 12Q7 15 10 15",
            "Division" => "M10 18V10M10 10L4 4M10 10L16 4M4 9V4H9M11 4H16V9",
            "General note" => "M4 2H16V18H4Z M7 6H13 M7 10H13 M7 14H10",
            "Restored" => "M7 3L2 8L7 13 M2 8H12A5 5 0 0 1 12 18H10",
            _ => "M2 3H18V7H2Z M4 7V17H16V7 M8 10H12"
        }));

    private async void OpenEvent(object? sender, RoutedEventArgs e)
    {
        if (_store is null || OrchidList.SelectedItem is not Orchid plant || sender is not Button action)
            return;

        var entry = action.DataContext as HistoryEntry;
        var editor = new EventWindow
        {
            DataContext = plant,
            Store = _store,
            Original = entry,
            HasChildren = entry?.HasChildren(_orchids) == true,
            AllowChildEntry = false
        };
        var saved = await editor.ShowDialog<HistoryEntry?>(this);
        if (saved is null)
        {
            action.Focus(NavigationMethod.Tab);
            return;
        }
        if (editor.HasChildren && saved.Date != entry?.Date)
        {
            // The profile links and the list both hold the children's original division date.
            for (var i = 0; i < _orchids.Count; i++)
                if (_orchids[i].Origin is { } origin && origin.EventId == saved.EventId)
                    _orchids[i] = _orchids[i] with { Origin = origin with { Date = saved.Date } };
            RefreshDivisionLinks(plant);
        }
        AddEventAction.Focus(NavigationMethod.Tab);
        await RefreshTimeline(eventSaved: true, editedId: entry?.EventId);
    }

    private async void OpenHistory(object? sender, RoutedEventArgs e)
    {
        if (_store is null || OrchidList.SelectedItem is not Orchid plant)
            return;

        var history = new HistoryWindow { DataContext = plant, Store = _store, Plants = _orchids };
        await history.ShowDialog(this);
        Task? refresh = null;
        if (history.Plants != _orchids)
        {
            _orchids.Clear();
            _orchids.AddRange(history.Plants);
            RefreshDivisionLinks(_orchids.Single(p => p.Id == plant.Id));
        }
        else
            refresh = RefreshTimeline();
        (sender as Button)?.Focus(NavigationMethod.Tab);
        if (refresh is not null)
            await refresh;
    }

    private void RefreshDivisionLinks(Orchid plant)
    {
        RefreshResults(plant);
        OrchidList.SelectedItem = plant;
        OrchidList.ScrollIntoView(plant);
    }
}
