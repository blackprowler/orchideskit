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

    private void SearchChanged(object? sender, TextChangingEventArgs e) => RefreshResults();

    private void RefreshResults(Orchid? openProfile = null)
    {
        var fragment = SearchInput.Text;
        // The profile is bound to the selected row. Keep it until Back even if its new name no longer matches.
        OrchidList.ItemsSource = string.IsNullOrEmpty(fragment)
            ? _orchids
            : _orchids.Where(plant => plant.Id == openProfile?.Id || plant.MatchesName(fragment)).ToArray();
        SearchMessage.Text = _orchids.Count > 0 && OrchidList.ItemCount == 0
            ? "No matches. Try another name or clear the search."
            : null;
    }

    private void ClearSearch(object? sender, RoutedEventArgs e)
    {
        SearchInput.Clear();
        SearchInput.Focus();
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
        if (OrchidList.SelectedItem is Orchid plant && !plant.MatchesName(SearchInput.Text ?? ""))
            RefreshResults();
        FocusResult();
    }

    private void FocusResult()
    {
        if (OrchidList.SelectedItem is not Orchid plant)
        {
            SearchInput.Focus();
            return;
        }

        OrchidList.ScrollIntoView(plant);
        OrchidList.UpdateLayout();
        OrchidList.ContainerFromItem(plant)?.Focus();
    }

    private async void EditSeller(object? sender, RoutedEventArgs e)
    {
        if (_store is null || OrchidList.SelectedItem is not Orchid plant)
            return;

        var editor = new SellerWindow
        {
            DataContext = plant,
            Store = _store,
            Sellers = Orchid.SellerNames(_orchids)
        };
        await ShowEditor(editor, plant);
        (sender as Button)?.Focus(NavigationMethod.Tab);
    }

    private async void EditPrice(object? sender, RoutedEventArgs e)
    {
        if (_store is null || OrchidList.SelectedItem is not Orchid plant)
            return;

        var editor = new PriceWindow { DataContext = plant, Store = _store };
        await ShowEditor(editor, plant);
        (sender as Button)?.Focus(NavigationMethod.Tab);
    }

    private async void EditDate(object? sender, RoutedEventArgs e)
    {
        if (_store is null || OrchidList.SelectedItem is not Orchid plant)
            return;

        var editor = new AcquisitionDateWindow { DataContext = plant, Store = _store };
        await ShowEditor(editor, plant);
        (sender as Button)?.Focus(NavigationMethod.Tab);
    }

    private async void Classify(object? sender, RoutedEventArgs e)
    {
        if (_store is null || OrchidList.SelectedItem is not Orchid plant)
            return;

        var editor = new ClassificationWindow { DataContext = plant, Store = _store };
        await ShowEditor(editor, plant);
        (sender as Button)?.Focus(NavigationMethod.Tab);
    }

    private async void EditNotes(object? sender, RoutedEventArgs e)
    {
        if (_store is null || OrchidList.SelectedItem is not Orchid plant)
            return;

        var editor = new NotesWindow { DataContext = plant, Store = _store };
        await ShowEditor(editor, plant);
        (sender as Button)?.Focus(NavigationMethod.Tab);
    }

    private async void StartRename(object? sender, RoutedEventArgs e)
    {
        if (_store is null || OrchidList.SelectedItem is not Orchid plant)
            return;

        var editor = new RenameWindow { DataContext = plant, Store = _store };
        await ShowEditor(editor, plant);
    }

    private async Task ShowEditor(Window editor, Orchid plant)
    {
        var updated = await editor.ShowDialog<Orchid?>(this);
        if (updated is not null)
        {
            _orchids[_orchids.IndexOf(plant)] = updated;
            RefreshResults(Profile.IsVisible ? updated : null);
            OrchidList.SelectedItem = updated;
        }
        if (!Profile.IsVisible)
            FocusResult();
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
            if (orchid.MatchesName(SearchInput.Text ?? ""))
                RefreshResults();
            else
                SearchInput.Clear();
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
