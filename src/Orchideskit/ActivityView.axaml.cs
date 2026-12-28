using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Orchideskit;

public partial class ActivityView : UserControl
{
    private ActivityRow? _selectedRow;
    private Vector _offset;

    internal ActivityEntry? SelectedEntry => _selectedRow?.SelectedEntry;

    public ActivityView()
    {
        InitializeComponent();
        Rows.AddHandler(KeyDownEvent, Navigate, RoutingStrategies.Tunnel);
    }

    internal void Clear()
    {
        Rows.IsVisible = false;
        Select(null, null);
        Rows.ItemsSource = null;
        Rows.ClearValue(KeyboardNavigation.TabOnceActiveElementProperty);
        Reload.IsVisible = false;
        Status.Text = null;
    }

    internal void Loading()
    {
        // Keep the virtualized layout while inspecting. Hidden rows cannot be acted on during a read.
        if (Rows.IsVisible && Rows.Scroll is { } scroll)
            _offset = scroll.Offset;
        Rows.IsVisible = false;
        Reload.IsVisible = false;
        Status.Text = "Opening Activity…";
        // The first visit must attach the status before it can receive focus.
        UpdateLayout();
        Status.Focus(NavigationMethod.Tab);
    }

    internal void ShowFailure(string? confirmation)
    {
        Status.Text = confirmation + "Couldn’t open events. Check access to the data folder and choose Reload Activity.";
        Reload.IsVisible = true;
        if (Status.IsFocused)
            Reload.Focus(NavigationMethod.Tab);
    }

    internal void ShowSessions(ActivitySession[] sessions, long? reviewEventId)
    {
        if (sessions.Length == 0)
        {
            Clear();
            Status.Text = "No events yet.";
            return;
        }

        // A slow read should not pull focus back from the header.
        var focusRow = Status.IsFocused;
        Status.Text = null;
        if (Rows.ItemsSource is ActivityRow[] previous && previous.Length == sessions.Length &&
            previous.Zip(sessions).All(pair => pair.First.Matches(pair.Second)))
        {
            Rows.IsVisible = true;
            UpdateLayout();
            RestoreMember(focusRow);
            return;
        }

        var index = ReplaceRows(sessions, reviewEventId);
        if (index < 0)
            Status.Text = "The saved event is no longer available.";
        Rows.IsVisible = true;
        Rows.SelectedIndex = index;
        UpdateLayout();
        if (index < 0)
            return;

        Rows.ScrollIntoView(index);
        Rows.UpdateLayout();
        if (SelectedEntry is not null)
            RestoreMember(focusRow);
        else if (focusRow)
            Rows.ContainerFromIndex(index)?.Focus(NavigationMethod.Tab);
    }

    private int ReplaceRows(ActivitySession[] sessions, long? reviewEventId)
    {
        var selectedId = SelectedEntry?.Event.EventId;
        var expanded = Rows.Items.OfType<ActivityRow>().Where(row => row.IsGroup && row.IsOpen)
            .Select(row => row.Entries[0].Event.EventId).ToHashSet();
        Select(null, null);
        var rows = sessions.Select(s => new ActivityRow(s)).ToArray();
        foreach (var row in rows)
            if (row.IsGroup && expanded.Contains(row.Entries[0].Event.EventId))
                row.Toggle();
        Rows.ClearValue(KeyboardNavigation.TabOnceActiveElementProperty);
        Rows.ItemsSource = rows;
        if ((selectedId ?? reviewEventId) is not long id)
            return 0;

        var index = Array.FindIndex(rows, row => row.Entries.Any(e => e.Event.EventId == id));
        if (index < 0)
            return index;
        var target = rows[index];
        if (!target.IsOpen)
            target.Toggle();
        if (selectedId.HasValue)
            Select(target, target.Entries.Single(entry => entry.Event.EventId == id));
        return index;
    }

    private void RestoreMember(bool focus)
    {
        if (_selectedRow is null || SelectedEntry is not { } entry)
            return;

        if (Rows.Scroll is { } scroll)
        {
            scroll.Offset = _offset;
            Rows.UpdateLayout();
        }
        if (Rows.ContainerFromItem(_selectedRow) is null)
        {
            Rows.ScrollIntoView(_selectedRow);
            Rows.UpdateLayout();
        }
        var members = Rows.ContainerFromItem(_selectedRow)?.FindDescendantOfType<ListBox>();
        if (members?.ContainerFromItem(entry) is { } member && focus)
        {
            member.Focus(NavigationMethod.Tab);
            member.BringIntoView();
        }
        Rows.RefreshAccessibleRows();
    }

    private void ChooseEntry(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is ListBox { DataContext: ActivityRow row, SelectedItem: ActivityEntry entry } &&
            row.Entries.Contains(entry))
            Select(row, entry);
    }

    private void Select(ActivityRow? row, ActivityEntry? entry)
    {
        if (_selectedRow is not null && _selectedRow != row)
            _selectedRow.SelectedEntry = null;
        _selectedRow = row;
        if (row is not null)
            row.SelectedEntry = entry;
        ViewOrchid.IsEnabled = entry is not null;
        Edit.IsEnabled = entry is not null;
        Target.Text = entry is null ? "Select an entry" :
            $"#{entry.OrchidId} {entry.Name} · {entry.Event.Kind} · {entry.Event.DateText}";
    }

    private void Navigate(object? sender, KeyEventArgs e)
    {
        if (e.Source is not ListBoxItem item)
            return;

        if (item.DataContext is ActivityEntry)
        {
            NavigateMember(item, e);
            return;
        }
        if (e.KeyModifiers != KeyModifiers.None)
            return;

        if (e.Key == Key.Tab && item.DataContext is ActivityRow { IsOpen: true } &&
            item.FindDescendantOfType<ListBox>() is { } members)
        {
            e.Handled = true;
            if (members.SelectedIndex < 0)
                members.SelectedIndex = 0;
            members.ContainerFromIndex(members.SelectedIndex)?.Focus(NavigationMethod.Tab);
        }
        else if (e.Key is Key.PageDown or Key.PageUp)
        {
            e.Handled = true;
            Rows.Page(item, e.Key == Key.PageDown);
        }
        else if (e.Key is Key.Enter or Key.Space && item.DataContext is ActivityRow { IsGroup: true })
        {
            e.Handled = true;
            Toggle(item);
        }
    }

    private void NavigateMember(ListBoxItem item, KeyEventArgs e)
    {
        if (e.Key == Key.Tab && e.KeyModifiers == KeyModifiers.None)
            e.Handled = ViewOrchid.Focus(NavigationMethod.Tab);
        else if ((e.Key == Key.Tab && e.KeyModifiers == KeyModifiers.Shift) || e.Key == Key.Escape)
            e.Handled = item.FindAncestorOfType<ListBoxItem>()?.Focus(NavigationMethod.Tab) == true;
        else if (e.Key is Key.PageUp or Key.PageDown && e.KeyModifiers == KeyModifiers.None &&
            item.FindAncestorOfType<ListBox>() is { } members && Rows.Scroll is { } scroll)
        {
            // The member list has no viewport of its own.
            var step = Math.Max(item.Bounds.Height, scroll.Viewport.Height - item.Bounds.Height);
            var target = item.Bounds.Y + (e.Key == Key.PageDown ? step : -step);
            var next = members.GetRealizedContainers().MinBy(row => Math.Abs(row.Bounds.Y - target));
            if (next is not null)
            {
                members.SelectedIndex = members.IndexFromContainer(next);
                e.Handled = next.Focus(NavigationMethod.Directional);
                next.BringIntoView();
            }
        }
    }

    private void ToggleGroup(object? sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.FindAncestorOfType<ListBoxItem>() is { } item)
            Toggle(item);
    }

    private void Toggle(ListBoxItem item)
    {
        if (item.DataContext is not ActivityRow row)
            return;

        row.Toggle();
        if (!row.IsOpen && row == _selectedRow)
            Select(null, null);
        Rows.SelectedItem = row;
        item.Focus(NavigationMethod.Tab);
        Rows.UpdateLayout();
        item.BringIntoView();
        if (Rows.Scroll is { } scroll && item.Bounds.Height > scroll.Viewport.Height)
        {
            // A virtualized list re-estimates row positions as it scrolls to the expanded group.
            Rows.UpdateLayout();
            scroll.Offset = new Vector(0, item.Bounds.Y);
        }
        Rows.RefreshAccessibleRows();
    }
}

internal sealed class ActivityList : ListBox
{
    public ActivityList() => AddHandler(ScrollViewer.ScrollChangedEvent, (_, _) => RefreshAccessibleRows());

    protected override Type StyleKeyOverride => typeof(ListBox);
    protected override AutomationPeer OnCreateAutomationPeer() => new ActivityPeer(this);

    // Virtualization replaces the visible rows without changing ItemsSource.
    internal void RefreshAccessibleRows()
    {
        if (ControlAutomationPeer.FromElement(this) is ActivityPeer peer)
            peer.RefreshRows();
    }

    private sealed class ActivityPeer(ListBox owner) : ListBoxAutomationPeer(owner)
    {
        public void RefreshRows() => InvalidateChildren();
    }

    internal void Page(ListBoxItem item, bool down)
    {
        if (Scroll is not { } scroll)
            return;

        var height = scroll.Viewport.Height;
        var top = scroll.Offset.Y;
        var bounds = item.Bounds;
        // Keep focus on an oversized group while reading its remaining entries.
        if (bounds.Height > height && (down ? bounds.Bottom > top + height : bounds.Y < top))
        {
            // Repeat a full line across page breaks, but advance at least half a page at large text sizes.
            var step = height - Math.Min(2 * item.FontSize, height / 2);
            var offset = Math.Clamp(top + (down ? step : -step), bounds.Y, bounds.Bottom - height);
            scroll.Offset = new Vector(0, offset);
            return;
        }

        // The default Page keys scroll but leave focus on a recycled row.
        var page = down ? height : -height;
        scroll.Offset = new Vector(0, top + page);
        UpdateLayout();
        var target = bounds.Y + page;
        var next = GetRealizedContainers().MinBy(row => Math.Abs(row.Bounds.Y - target));
        if (next != null)
        {
            SelectedIndex = IndexFromContainer(next);
            next.Focus(NavigationMethod.Directional);
            next.BringIntoView();
        }
    }
}

internal sealed class ActivityRow : INotifyPropertyChanged
{
    private readonly DateTime? _recordedUtc;

    public ActivityRow(ActivitySession session)
    {
        _recordedUtc = session.RecordedUtc;
        Entries = session.Entries;
        IsOpen = !IsGroup;
        Recording = session.RecordedUtc is DateTime time
            ? "Recorded " + time.ToLocalTime().ToString("d MMMM yyyy, HH:mm", CultureInfo.InvariantCulture)
            : "Recording time unknown";
        var first = Entries[0];
        var kind = Entries.All(e => e.Event.Kind == first.Event.Kind) ? first.Event.Kind : "Multiple event types";
        Summary = IsGroup ? $"{kind} · {SelectionReview.Quantity(Entries.Count)}"
            : $"{first.Name}, ID {first.OrchidId}, {first.Event.Description}";
    }

    public IReadOnlyList<ActivityEntry> Entries { get; }
    public string Recording { get; }
    public string Summary { get; }
    public bool IsGroup => Entries.Count > 1;
    public bool IsOpen { get; private set; }
    public string Action => IsOpen ? "Hide entries" : "Show entries";
    public string Description => IsGroup ? $"{Action}, {Summary}, {Recording}" : $"{Summary}, {Recording}";
    public event PropertyChangedEventHandler? PropertyChanged;

    public ActivityEntry? SelectedEntry
    {
        get;
        internal set
        {
            if (field == value)
                return;
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedEntry)));
        }
    }

    internal bool Matches(ActivitySession session) =>
        _recordedUtc == session.RecordedUtc && Entries.SequenceEqual(session.Entries);

    internal void Toggle()
    {
        IsOpen = !IsOpen;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }
}
