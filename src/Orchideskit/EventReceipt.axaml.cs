using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;

namespace Orchideskit;

public partial class EventReceipt : UserControl
{
    public EventReceipt() => InitializeComponent();

    internal void Clear()
    {
        IsVisible = false;
        Saved.ItemsSource = null;
        Summary.Text = null;
    }

    internal void Confirm(string kind, IReadOnlyList<Orchid> recipients)
    {
        Summary.Text = $"{kind} saved to {SelectionReview.Quantity(recipients.Count)}.";
        Saved.ItemsSource = recipients.Select(plant => $"{plant.Name} #{plant.Id}").ToArray();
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
