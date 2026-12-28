using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;

namespace Orchideskit;

public partial class EventReceipt : UserControl
{
    public EventReceipt() => InitializeComponent();

    internal long? EventId { get; private set; }

    internal void Clear()
    {
        IsVisible = false;
        EventId = null;
        Saved.ItemsSource = null;
        Summary.Text = null;
    }

    internal void Confirm(HistoryEntry saved, IReadOnlyList<Orchid>? recipients = null)
    {
        EventId = saved.EventId;
        ShowOrchids.IsVisible = recipients is not null;
        // A single save returns to Add event. Shift+Tab reviews it, Tab still edits the first row.
        // A batch returns to the receipt, so its next Tab reviews the group.
        ReviewEntries.TabIndex = recipients is null ? 4 : ShowOrchids.TabIndex;
        if (recipients is not null)
        {
            Summary.Text = $"{saved.Kind} saved to {SelectionReview.Quantity(recipients.Count)}.";
            Saved.ItemsSource = recipients.Select(plant => $"{plant.Name} #{plant.Id}").ToArray();
        }
        Expand(false);
        IsVisible = true;
    }

    internal void FocusConfirmation()
    {
        ShowOrchids.Focus(NavigationMethod.Tab);
        ShowOrchids.BringIntoView();
    }

    private void Toggle(object? sender, RoutedEventArgs e)
    {
        Expand(!Saved.IsVisible);
        UpdateLayout();
        this.BringIntoView();
        ShowOrchids.BringIntoView();
    }

    private void Expand(bool expanded)
    {
        Saved.IsVisible = expanded;
        Chevron.RenderTransform = expanded ? new RotateTransform(180) : null;
        var hint = expanded ? "Hide saved orchids" : "Show saved orchids";
        AutomationProperties.SetHelpText(ShowOrchids, hint);
        ToolTip.SetTip(ShowOrchids, hint);
    }
}
