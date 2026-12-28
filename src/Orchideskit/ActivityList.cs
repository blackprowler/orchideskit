using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Input;

namespace Orchideskit;

internal sealed class ActivityList : ListBox
{
    public ActivityList() => AddHandler(ScrollViewer.ScrollChangedEvent, (_, _) => RefreshAccessibleRows());

    protected override Type StyleKeyOverride => typeof(ListBox);
    protected override AutomationPeer OnCreateAutomationPeer() => new ActivityPeer(this);

    internal void RevealSelection(bool focus)
    {
        var index = Math.Max(0, SelectedIndex);
        ScrollIntoView(index);
        UpdateLayout();
        if (focus)
            ContainerFromIndex(index)?.Focus(NavigationMethod.Tab);
        RefreshAccessibleRows();
    }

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
