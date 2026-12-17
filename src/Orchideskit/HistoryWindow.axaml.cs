using System.Data.Common;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Orchideskit;

public partial class HistoryWindow : Window
{
    public required OrchidStore Store { get; init; }
    public required IReadOnlyList<Orchid> Plants { get; set; }
    private bool _refreshingPlants;

    public HistoryWindow() => InitializeComponent();

    private async void LoadHistory(object? sender, EventArgs e) => await RefreshHistory();

    private async Task RefreshHistory(long? savedId = null)
    {
        if (DataContext is not Orchid plant)
            return;

        Entries.ItemsSource = null;
        Add.IsEnabled = false;
        Message.Text = "Opening history…";
        IReadOnlyList<HistoryEntry> entries;
        try
        {
            entries = await Task.Run(() => Store.History(plant.Id));
        }
        catch (DbException)
        {
            Message.Text = "Couldn’t load events. Check access to the data folder and reopen history.";
            CloseHistory.Focus(NavigationMethod.Tab);
            return;
        }
        Message.Text = entries.Count == 0 ? "No events yet." : null;
        Entries.ItemsSource = entries;
        Add.IsEnabled = true;
        if (entries.Count == 0)
            Add.Focus(NavigationMethod.Tab);
        else
        {
            var selected = savedId is null ? entries[0] : entries.FirstOrDefault(e => e.EventId == savedId) ?? entries[0];
            Entries.SelectedItem = selected;
            Entries.ScrollIntoView(selected);
            Entries.UpdateLayout();
            Entries.ContainerFromItem(selected)?.Focus(NavigationMethod.Tab);
        }
    }

    private void SelectionChanged(object? sender, SelectionChangedEventArgs e) =>
        Edit.IsEnabled = Entries.SelectedItem is HistoryEntry { EventId: not null };

    private async void OpenEditor(object? sender, RoutedEventArgs e)
    {
        var entry = sender == Edit ? Entries.SelectedItem as HistoryEntry : null;
        var editor = new EventWindow
        {
            DataContext = DataContext,
            Original = entry,
            Store = Store,
            HasChildren = entry?.EventId is long id && Plants.Any(p => p.Origin?.EventId == id)
        };
        var savedId = await editor.ShowDialog<long?>(this);
        if (savedId is null)
        {
            (sender as Button)?.Focus(NavigationMethod.Tab);
            return;
        }
        if (editor.SavedDivision)
        {
            _refreshingPlants = true;
            Entries.ItemsSource = null;
            Add.IsEnabled = false;
            Message.Text = "Updating plants…";
            try
            {
                Plants = await Task.Run(Store.ListAll);
            }
            catch (DbException)
            {
                Message.Text = "Division saved. Reopen the collection to see the updated plants.";
                CloseHistory.Focus(NavigationMethod.Tab);
                return;
            }
            finally
            {
                _refreshingPlants = false;
            }
        }
        await RefreshHistory(savedId);
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (_refreshingPlants)
            e.Cancel = true;
    }

    private void Dismiss(object? sender, RoutedEventArgs e) => Close();
}
