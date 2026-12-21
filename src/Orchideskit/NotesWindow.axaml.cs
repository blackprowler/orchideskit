using System.Data.Common;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Orchideskit;

public partial class NotesWindow : Window
{
    public required OrchidStore Store { get; init; }

    public NotesWindow() => InitializeComponent();

    private async void SaveNotes(object? sender, RoutedEventArgs e)
    {
        if (!Entry.IsEnabled || DataContext is not Orchid plant)
            return;

        var notes = NotesInput.Text ?? "";
        Entry.IsEnabled = false;
        Message.Text = "Saving…";
        var saved = false;
        try
        {
            saved = await Task.Run(() => Store.SaveNotes(plant.Id, notes));
            if (!saved)
                Message.Text = $"Orchid #{plant.Id} wasn’t found. Cancel and reopen your collection.";
        }
        catch (DbException)
        {
            Message.Text = $"Couldn’t save notes for #{plant.Id}. Check access to the data folder and try again.";
        }
        Entry.IsEnabled = true;
        if (saved)
            Close(plant with { Notes = notes });
        else
            NotesInput.Focus();
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (!Entry.IsEnabled)
            e.Cancel = true;
    }

    private void FocusNotes(object? sender, RoutedEventArgs e) => NotesInput.Focus();

    private void Cancel(object? sender, RoutedEventArgs e) => Close();
}
