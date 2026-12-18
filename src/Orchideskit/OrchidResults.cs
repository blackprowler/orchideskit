using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;

namespace Orchideskit;

internal sealed class OrchidResults : ListBox
{
    protected override Type StyleKeyOverride => typeof(ListBox);
    protected override AutomationPeer OnCreateAutomationPeer() => new ResultsPeer(this);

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
