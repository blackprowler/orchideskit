using System.Data.Common;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Orchideskit;

public partial class PriceWindow : Window
{
    public required OrchidStore Store { get; init; }

    public PriceWindow() => InitializeComponent();

    private async void SavePrice(object? sender, RoutedEventArgs e)
    {
        if (!Entry.IsEnabled || DataContext is not Orchid plant)
            return;

        if (!Orchid.TryParsePurchasePrice(PriceInput.Text, out var cents))
        {
            Message.Text = "Enter zero or a positive amount with up to two decimal places, like 12,50 or 12.50.";
            PriceInput.Focus();
            return;
        }

        Entry.IsEnabled = false;
        Message.Text = "Saving…";
        var saved = false;
        try
        {
            saved = await Task.Run(() => Store.SavePurchasePrice(plant.Id, cents));
            if (!saved)
                Message.Text = $"Orchid #{plant.Id} wasn’t found. Cancel and reopen your collection.";
        }
        catch (DbException)
        {
            Message.Text = $"Couldn’t save the price for #{plant.Id}. Check access to the data folder and try again.";
        }
        Entry.IsEnabled = true;
        if (saved)
            Close(plant with { PurchasePriceCents = cents });
        else
            PriceInput.Focus();
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (!Entry.IsEnabled)
            e.Cancel = true;
    }

    private void FocusPrice(object? sender, RoutedEventArgs e)
    {
        PriceInput.Focus();
        PriceInput.SelectAll();
    }

    private void Cancel(object? sender, RoutedEventArgs e) => Close();
}
