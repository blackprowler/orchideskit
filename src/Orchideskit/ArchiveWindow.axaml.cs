using System.Data.Common;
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

    private void SetTitle(object? sender, EventArgs e)
    {
        if (DataContext is Orchid { Archive: not null })
            Title = "Restore orchid";
    }

    private void FocusAction(object? sender, RoutedEventArgs e)
    {
        if (DataContext is Orchid { Archive: not null })
            Confirm.Focus(NavigationMethod.Tab);
        else
            Reason.Focus(NavigationMethod.Tab);
    }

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
            saved = await SaveArchiveAsync(plant.Id, archive);
            if (!saved)
                Message.Text = $"Orchid #{plant.Id} is no longer available. Cancel and reopen your collection.";
        }
        catch (Exception ex) when (ex is DbException or IOException or UnauthorizedAccessException)
        {
            Message.Text = FileLinkException.Guidance(ex) ??
                $"Couldn’t save changes to #{plant.Id}. Check access to the data folder and try again.";
        }
        Entry.IsEnabled = true;
        if (saved)
            Close(plant with { Archive = archive });
        else
            FocusAction(sender, e);
    }

    private Task<bool> SaveArchiveAsync(long id, ArchiveEntry? archive) =>
        Task.Run(() => archive is null
            ? Store.Restore(id)
            : Store.Archive(id, archive.Reason, archive.Date, archive.Note));

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (!Entry.IsEnabled)
            e.Cancel = true;
    }

    private void Cancel(object? sender, RoutedEventArgs e) => Close();
}
