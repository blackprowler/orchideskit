using System.Data.Common;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Orchideskit;

public partial class RenameWindow : Window
{
    public required OrchidStore Store { get; init; }

    public RenameWindow() => InitializeComponent();

    private async void SaveRename(object? sender, RoutedEventArgs e)
    {
        if (!Entry.IsEnabled || DataContext is not Orchid plant)
            return;

        var name = NameInput.Text;
        Entry.IsEnabled = false;
        Message.Text = "Saving…";
        var saved = false;
        try
        {
            saved = await Task.Run(() => Store.Rename(plant.Id, name));
            if (!saved)
                Message.Text = $"Orchid #{plant.Id} wasn’t found. Cancel and reopen your collection.";
        }
        catch (ArgumentException)
        {
            Message.Text = "Enter an orchid name.";
        }
        catch (DbException)
        {
            Message.Text = $"Couldn’t rename orchid #{plant.Id}. Check access to the data folder and try again.";
        }
        Entry.IsEnabled = true;
        if (saved)
            Close(plant with { Name = Orchid.NormalizeName(name) });
        else
            NameInput.Focus();
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (!Entry.IsEnabled)
            e.Cancel = true;
    }

    private void CancelRename(object? sender, RoutedEventArgs e) => Close();

    private void FocusName(object? sender, RoutedEventArgs e)
    {
        NameInput.Focus();
        NameInput.SelectAll();
    }
}
