using System.Data.Common;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Orchideskit;

public partial class AcquisitionDateWindow : Window
{
    public required OrchidStore Store { get; init; }

    public AcquisitionDateWindow() => InitializeComponent();

    private async void SaveDate(object? sender, RoutedEventArgs e)
    {
        if (!Entry.IsEnabled || DataContext is not Orchid plant)
            return;

        var date = string.IsNullOrWhiteSpace(DateInput.Text) ? null : DateInput.Text.Trim();
        if (!Orchid.IsValidAcquisitionDate(date, DateOnly.FromDateTime(DateTime.Today)))
        {
            Message.Text = "Enter a valid date no later than today. Use 2022, 2022-03 or 2022-03-15.";
            DateInput.Focus();
            return;
        }

        Entry.IsEnabled = false;
        Message.Text = "Saving…";
        var saved = false;
        try
        {
            saved = await Task.Run(() => Store.SaveAcquisitionDate(plant.Id, date));
            if (!saved)
                Message.Text = $"Orchid #{plant.Id} wasn’t found. Cancel and reopen your collection.";
        }
        catch (DbException)
        {
            Message.Text = $"Couldn’t save the date for #{plant.Id}. Check access to the data folder and try again.";
        }
        Entry.IsEnabled = true;
        if (saved)
            Close(plant with { AcquisitionDate = date });
        else
            DateInput.Focus();
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (!Entry.IsEnabled)
            e.Cancel = true;
    }

    private void FocusDate(object? sender, RoutedEventArgs e)
    {
        DateInput.Focus();
        DateInput.SelectAll();
    }

    private void Cancel(object? sender, RoutedEventArgs e) => Close();
}
