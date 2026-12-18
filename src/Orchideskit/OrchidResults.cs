using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;

namespace Orchideskit;

internal sealed class OrchidResults : ListBox
{
    protected override Type StyleKeyOverride => typeof(ListBox);
    protected override AutomationPeer OnCreateAutomationPeer() => new ResultsPeer(this);

    protected override Control CreateContainerForItemOverride(object? item, int index, object? recycleKey)
    {
        var row = base.CreateContainerForItemOverride(item, index, recycleKey);
        // Focus scrolls to the old bounds before the semibold name can wrap onto another line.
        row.SizeChanged += static (sender, e) =>
        {
            if (sender is Control { IsFocused: true } focused && e.NewSize.Height > e.PreviousSize.Height)
                focused.BringIntoView();
        };
        return row;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        // Wrapping can move a visible row out of view. Don't jump back to a selection
        // the collector has already scrolled past.
        var row = finalSize != Bounds.Size && SelectedIndex >= 0 ? ContainerFromIndex(SelectedIndex) : null;
        var top = row?.TranslatePoint(default, this)?.Y;
        var keepVisible = row != null && (row.IsFocused || (top >= 0 && top < Bounds.Height));
        var size = base.ArrangeOverride(finalSize);
        if (keepVisible)
            row!.BringIntoView();
        return size;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        // AT-SPI keeps the old rows unless the list announces the replacement.
        if (change.Property == ItemsSourceProperty && ControlAutomationPeer.FromElement(this) is ResultsPeer peer)
            peer.RefreshRows();
    }

    private sealed class ResultsPeer(ListBox owner) : ListBoxAutomationPeer(owner)
    {
        public void RefreshRows() => InvalidateChildren();
    }
}
