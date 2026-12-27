using System.Data.Common;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Orchideskit;

public partial class SellerWindow : Window
{
    private string[] _sellers = [];
    public required OrchidStore Store { get; init; }
    public required string[] Sellers
    {
        get => _sellers;
        init
        {
            _sellers = value;
            SellerInput.ItemsSource = value;
        }
    }

    public SellerWindow() => InitializeComponent();

    private async void SaveSeller(object? sender, RoutedEventArgs e)
    {
        if (!Entry.IsEnabled || DataContext is not Orchid plant)
            return;

        var draft = SellerInput.Text;
        Entry.IsEnabled = false;
        Message.Text = "Saving…";
        string? saved = null;
        try
        {
            saved = await Task.Run(() => Store.SaveSeller(plant.Id, draft));
            if (saved is null)
                Message.Text = $"Orchid #{plant.Id} wasn’t found. Cancel and reopen your collection.";
        }
        catch (DbException)
        {
            Message.Text = $"Couldn’t save the seller for #{plant.Id}. Check access to the data folder and try again.";
        }
        Entry.IsEnabled = true;
        if (saved is not null)
            Close(plant with { Seller = saved });
        else
            SellerInput.Focus();
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (!Entry.IsEnabled)
            e.Cancel = true;
    }

    private void FocusSeller(object? sender, RoutedEventArgs e) => SellerInput.Focus();

    private void Cancel(object? sender, RoutedEventArgs e) => Close();
}
