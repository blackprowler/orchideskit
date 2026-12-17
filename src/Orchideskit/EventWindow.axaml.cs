using System.Data.Common;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Orchideskit;

public partial class EventWindow : Window
{
    public required OrchidStore Store { get; init; }
    public HistoryEntry? Original { get; init; }

    public EventWindow() => InitializeComponent();

    private void StartDraft(object? sender, EventArgs e)
    {
        Kind.ItemsSource = HistoryEntry.Kinds;
        if (Original is not null)
        {
            Title = "Edit event";
            Kind.SelectedItem = Original.Kind;
            DateInput.Text = Original.Date;
            FertilizerInput.Text = Original.Fertilizer;
            NoteInput.Text = Original.Note;
        }
        Kind.Focus(NavigationMethod.Tab);
    }

    private void KindChanged(object? sender, SelectionChangedEventArgs e) =>
        FertilizerFields.IsVisible = Kind.SelectedItem is "Fertilizing";

    private async void Save(object? sender, RoutedEventArgs e)
    {
        if (!Entry.IsEnabled || DataContext is not Orchid plant)
            return;

        if (Kind.SelectedItem is not string kind)
        {
            Message.Text = "Choose an event type.";
            Kind.Focus(NavigationMethod.Tab);
            return;
        }
        var date = string.IsNullOrWhiteSpace(DateInput.Text) ? null : DateInput.Text.Trim();
        if (!Orchid.IsValidEventDate(date, DateOnly.FromDateTime(DateTime.Today)))
        {
            Message.Text = "Enter a valid date no later than today or leave it blank.";
            DateInput.Focus();
            return;
        }
        var draft = new HistoryEntry(Original?.EventId, kind, date, NoteInput.Text ?? "",
            kind == "Fertilizing" ? FertilizerInput.Text?.Trim() ?? "" : "");
        Entry.IsEnabled = false;
        Message.Text = "Saving…";
        long? id = null;
        try
        {
            id = await Task.Run(() => Store.SaveEvent(plant.Id, draft));
            if (id is null)
                Message.Text = $"This event or orchid #{plant.Id} is no longer available. Cancel and reopen your collection.";
        }
        catch (DbException)
        {
            Message.Text = $"Couldn’t save the event for #{plant.Id}. Check access to the data folder and try again.";
        }
        Entry.IsEnabled = true;
        if (id is not null)
            Close(id);
        else
            Kind.Focus(NavigationMethod.Tab);
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (!Entry.IsEnabled)
            e.Cancel = true;
    }

    private void Cancel(object? sender, RoutedEventArgs e) => Close();
}
