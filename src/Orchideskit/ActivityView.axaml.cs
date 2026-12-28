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
    public ActivityView()
    {
        InitializeComponent();
        Rows.AddHandler(KeyDownEvent, Navigate, RoutingStrategies.Tunnel);
    }

    internal void Clear()
    {
        Rows.IsVisible = false;
        Rows.ItemsSource = null;
        Rows.ClearValue(KeyboardNavigation.TabOnceActiveElementProperty);
        Reload.IsVisible = false;
        Status.Text = null;
    }

    internal void Loading()
    {
        Clear();
        Status.Text = "Opening Activity…";
        // The first visit must attach the status before it can receive focus.
        UpdateLayout();
        Status.Focus(NavigationMethod.Tab);
    }

    internal void ShowFailure()
    {
        Status.Text = "Couldn’t open events. Check access to the data folder and choose Reload Activity.";
        Reload.IsVisible = true;
        if (Status.IsFocused)
            Reload.Focus(NavigationMethod.Tab);
    }

    internal void ShowSessions(ActivitySession[] sessions, long? reviewEventId)
    {
        if (sessions.Length == 0)
        {
            Status.Text = "No events yet.";
            return;
        }

        var rows = sessions.Select(s => new ActivityRow(s)).ToArray();
        var index = 0;
        if (reviewEventId is long id)
        {
            index = Array.FindIndex(rows, row => row.Entries.Any(e => e.Event.EventId == id));
            if (index >= 0 && rows[index].IsGroup)
                rows[index].Toggle();
        }
        // A slow read should not pull focus back from the header.
        var focusRow = Status.IsFocused;
        Status.Text = index < 0 ? "The saved event is no longer available." : null;
        Rows.ItemsSource = rows;
        Rows.IsVisible = true;
        Rows.SelectedIndex = index;
        UpdateLayout();
        if (index >= 0)
        {
            Rows.ScrollIntoView(index);
            Rows.UpdateLayout();
            if (focusRow)
                Rows.ContainerFromIndex(index)?.Focus(NavigationMethod.Tab);
        }
    }

    private void Navigate(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers != KeyModifiers.None || e.Source is not ListBoxItem item)
            return;

        if (e.Key is Key.PageDown or Key.PageUp)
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
    public ActivityRow(ActivitySession session)
    {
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

    internal void Toggle()
    {
        IsOpen = !IsOpen;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }
}
