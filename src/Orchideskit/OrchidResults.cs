using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Input;

namespace Orchideskit;

internal sealed partial class OrchidResults : ListBox
{
    public OrchidResults() => InitializeComponent();

    protected override Type StyleKeyOverride => typeof(ListBox);
    protected override AutomationPeer OnCreateAutomationPeer() => new ResultsPeer(this);

    protected override Control CreateContainerForItemOverride(object? item, int index, object? recycleKey)
    {
        var row = base.CreateContainerForItemOverride(item, index, recycleKey);
        // Focus scrolls to the old bounds before the semibold name can wrap onto another line.
        // On width changes let ArrangeOverride decide which rows should stay in view.
        row.SizeChanged += static (sender, e) =>
        {
            if (sender is Control { IsFocused: true } focused &&
                Math.Abs(e.NewSize.Width - e.PreviousSize.Width) < 0.001 &&
                e.NewSize.Height > e.PreviousSize.Height)
                focused.BringIntoView();
        };
        return row;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        // A height change can scroll the list before the preferred split is reapplied.
        // Check the padded row against the current offset, not its stale screen position,
        // so we keep a visible selection but don't jump back after scrolling away.
        var row = finalSize != Bounds.Size && SelectedIndex >= 0 ? ContainerFromIndex(SelectedIndex) : null;
        var top = row?.Bounds.Y + Padding.Top - Scroll?.Offset.Y;
        var keepVisible = row != null && top + row.Bounds.Height > 0 && top < Scroll?.Viewport.Height;
        var size = base.ArrangeOverride(finalSize);
        if (keepVisible)
            row!.BringIntoView();
        return size;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != ItemsSourceProperty)
            return;

        // Tabbing through the list can leave a removed row as its next focus target.
        ClearValue(KeyboardNavigation.TabOnceActiveElementProperty);
        // AT-SPI keeps the old rows unless the list announces the replacement.
        if (ControlAutomationPeer.FromElement(this) is ResultsPeer peer)
            peer.RefreshRows();
    }

    private sealed class ResultsPeer(ListBox owner) : ListBoxAutomationPeer(owner)
    {
        public void RefreshRows() => InvalidateChildren();
    }
}
