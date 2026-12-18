using System.Data.Common;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Orchideskit;

public partial class ArchiveWindow : Window
{
    public required OrchidStore Store { get; init; }

    public ArchiveWindow()
    {
        InitializeComponent();
        Reason.ItemsSource = ArchiveEntry.Reasons;
    }

    private void FocusAction(object? sender, EventArgs e)
    {
        if (DataContext is Orchid { Archive: not null })
        {
            Title = "Restore orchid";
            Confirm.Focus(NavigationMethod.Tab);
        }
        else
            Reason.Focus(NavigationMethod.Tab);
    }

    private void OpenCalendar(object? sender, EventArgs e)
    {
        var today = DateTime.Today;
        var text = DateInput.Text?.Trim() ?? "";
        DateTime? start = Orchid.TryReadDate(text, out var firstDay) && firstDay <= DateOnly.FromDateTime(today)
            ? firstDay.ToDateTime(TimeOnly.MinValue) : null;
        ArchiveCalendar.DisplayMode = CalendarMode.Month;
        ArchiveCalendar.DisplayDateEnd = today;
        ArchiveCalendar.SelectedDate = text.Length == 10 ? start : null;
        ArchiveCalendar.DisplayDate = start ?? today;
        ArchiveCalendar.Focus(NavigationMethod.Tab);
    }

    private void UseDate(object? sender, RoutedEventArgs e)
    {
        if (ArchiveCalendar.SelectedDate is not { } day)
            return;

        DateInput.Text = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        DismissCalendar(sender, e);
    }

    private void DismissCalendar(object? sender, RoutedEventArgs e) => CalendarButton.Flyout!.Hide();

    private async void Save(object? sender, RoutedEventArgs e)
    {
        if (!Entry.IsEnabled || DataContext is not Orchid plant)
            return;

        ArchiveEntry? archive = null;
        if (plant.Archive is null)
        {
            if (Reason.SelectedItem is not string reason)
            {
                Message.Text = "Choose an archive reason.";
                Reason.Focus(NavigationMethod.Tab);
                return;
            }
            var date = string.IsNullOrWhiteSpace(DateInput.Text) ? null : DateInput.Text.Trim();
            if (!Orchid.IsValidEventDate(date, DateOnly.FromDateTime(DateTime.Today)))
            {
                Message.Text = "Enter a valid date no later than today or leave it blank.";
                DateInput.Focus();
                return;
            }
            archive = new(reason, date, NoteInput.Text ?? "");
        }

        Entry.IsEnabled = false;
        Message.Text = "Saving…";
        var saved = false;
        try
        {
            saved = await Task.Run(() => archive is null
                ? Store.Restore(plant.Id)
                : Store.Archive(plant.Id, archive.Reason, archive.Date, archive.Note));
            if (!saved)
                Message.Text = $"Orchid #{plant.Id} is no longer available. Cancel and reopen your collection.";
        }
        catch (DbException)
        {
            Message.Text = $"Couldn’t save changes to #{plant.Id}. Check access to the data folder and try again.";
        }
        Entry.IsEnabled = true;
        if (saved)
            Close(plant with { Archive = archive });
        else
            FocusAction(sender, e);
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (!Entry.IsEnabled)
            e.Cancel = true;
    }

    private void Cancel(object? sender, RoutedEventArgs e) => Close();
}
