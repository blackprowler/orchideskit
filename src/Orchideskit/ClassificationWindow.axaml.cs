using System.Data.Common;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Orchideskit;

public partial class ClassificationWindow : Window
{
    public required OrchidStore Store { get; init; }

    public ClassificationWindow()
    {
        InitializeComponent();
        Choices.ItemsSource = Enum.GetValues<Classification>();
    }

    private async void SaveClassification(object? sender, RoutedEventArgs e)
    {
        if (!Entry.IsEnabled || DataContext is not Orchid plant || Choices.SelectedItem is not Classification choice)
            return;

        Entry.IsEnabled = false;
        Message.Text = "Saving…";
        var saved = false;
        try
        {
            saved = await Task.Run(() => Store.SaveClassification(plant.Id, choice));
            if (!saved)
                Message.Text = $"Orchid #{plant.Id} wasn’t found. Cancel and reopen your collection.";
        }
        catch (DbException)
        {
            Message.Text = $"Couldn’t classify #{plant.Id}. Check access to the data folder and try again.";
        }
        Entry.IsEnabled = true;
        if (saved)
            Close(plant with { Classification = choice });
        else
            FocusSelection();
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (!Entry.IsEnabled)
            e.Cancel = true;
    }

    private void FocusChoice(object? sender, RoutedEventArgs e) => FocusSelection();

    private void FocusSelection() =>
        Choices.ContainerFromIndex(Choices.SelectedIndex)?.Focus(NavigationMethod.Tab);

    private void Cancel(object? sender, RoutedEventArgs e) => Close();
}
