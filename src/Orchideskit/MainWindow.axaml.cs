using System.Collections.ObjectModel;
using System.Data.Common;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Orchideskit;

public partial class MainWindow : Window
{
    private OrchidStore? _store;
    private readonly ObservableCollection<Orchid> _orchids = [];

    public MainWindow()
    {
        InitializeComponent();
        OrchidList.ItemsSource = _orchids;
        OrchidList.AddHandler(KeyDownEvent, OnListKeyDown, RoutingStrategies.Tunnel);
    }

    private async void LoadCollection(object? sender, EventArgs e)
    {
        try
        {
            _store = await Task.Run(App.OpenCollection);
            foreach (var orchid in await Task.Run(_store.List))
                _orchids.Add(orchid);

            Message.Text = _orchids.Count == 0 ? "Add your first orchid to start your collection." : null;
            Entry.IsEnabled = true;
            NameInput.Focus();
        }
        catch (Exception ex) when (ex is DbException or IOException or UnauthorizedAccessException)
        {
            Message.Text = "Couldn’t open your collection. Check access to the data folder, then restart Orchideskit.";
        }
    }

    private void OnListKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.None)
        {
            e.Handled = true;
            if (e.Source is ListBoxItem row)
            {
                row.IsSelected = true;
                OpenProfile(sender, e);
            }
        }
    }

    private void OpenProfile(object? sender, RoutedEventArgs e)
    {
        Profile.IsVisible = true;
        Profile.ScrollToHome();
        Back.Focus(NavigationMethod.Tab);
    }

    private void BackToCollection(object? sender, RoutedEventArgs e)
    {
        Profile.IsVisible = false;
        if (OrchidList.SelectedItem is Orchid plant)
        {
            OrchidList.ScrollIntoView(plant);
            OrchidList.UpdateLayout();
            OrchidList.ContainerFromItem(plant)?.Focus();
        }
    }

    private async void StartRename(object? sender, RoutedEventArgs e)
    {
        if (_store is null || OrchidList.SelectedItem is not Orchid plant)
            return;

        var editor = new RenameWindow { DataContext = plant, Store = _store };
        var renamed = await editor.ShowDialog<Orchid?>(this);
        if (renamed is not null)
        {
            _orchids[_orchids.IndexOf(plant)] = renamed;
            OrchidList.SelectedItem = renamed;
        }
        if (!Profile.IsVisible)
            OrchidList.ContainerFromItem(renamed ?? plant)?.Focus();
    }

    private async void AddOrchid(object? sender, RoutedEventArgs e)
    {
        if (_store is null || !Entry.IsEnabled)
            return;

        Entry.IsEnabled = false;
        var name = NameInput.Text;
        try
        {
            var orchid = await Task.Run(() => _store.Add(name));
            _orchids.Insert(0, orchid);
            OrchidList.ScrollIntoView(orchid);
            NameInput.Clear();
            Message.Text = null;
        }
        catch (ArgumentException)
        {
            Message.Text = "Enter an orchid name.";
        }
        catch (DbException)
        {
            Message.Text = "Couldn’t save this orchid. Check access to the data folder and try again.";
        }
        finally
        {
            Entry.IsEnabled = true;
            NameInput.Focus();
        }
    }
}
