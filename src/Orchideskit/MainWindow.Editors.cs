using System.Data.Common;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Orchideskit;

public partial class MainWindow
{
    private static void ClearTextAndUndoHistory(TextBox input)
    {
        // Clear alone leaves discarded text available through Undo.
        input.IsUndoEnabled = false;
        input.Clear();
        input.IsUndoEnabled = true;
    }

    private async void EditProfile(object? sender, RoutedEventArgs e)
    {
        if (_store is null || OrchidList.SelectedItem is not Orchid plant)
            return;

        var editor = new ProfileEditWindow(_orchids)
        {
            DataContext = plant,
            Store = _store,
            RequestedThemeVariant = RequestedThemeVariant
        };
        var updated = await editor.ShowDialog<Orchid?>(this);
        if (updated is not null)
        {
            _orchids[_orchids.IndexOf(plant)] = updated;
            RefreshResults(_enteredProfile ? updated : null);
            OrchidList.SelectedItem = updated;
            // A rename from the list can take the row out of the current search.
            if (!_enteredProfile && updated.Name != plant.Name)
            {
                FocusResult();
                return;
            }
        }
        EditProfileAction.Focus(NavigationMethod.Tab);
    }

    private async void ChangeArchive(object? sender, RoutedEventArgs e)
    {
        if (_store is null || OrchidList.SelectedItem is not Orchid plant)
            return;

        var editor = new ArchiveWindow { DataContext = plant, Store = _store };
        var updated = await editor.ShowDialog<Orchid?>(this);
        if (updated is null)
        {
            ArchiveAction.Focus(NavigationMethod.Tab);
            return;
        }

        _orchids[_orchids.IndexOf(plant)] = updated;
        UpdateCollectionActions();
        RefreshResults();
        SearchInput.Focus();
    }

    private string? FirstOrchidHint =>
        !_showArchive && _orchids.Count == 0 ? "Add your first orchid to start your collection." : null;

    private void UpdateCollectionActions()
    {
        Entry.IsVisible = !_showArchive && _addOpen;
        OpenAddAction.IsVisible = !_showArchive && !_addOpen;
        SelectionAction.IsVisible = OpenAddAction.IsVisible && _orchids.Any(p => p.Archive is null);
        // Recompute the flex gap when the trailing action group changes width.
        Header.InvalidateMeasure();
    }

    private void OpenAdd(object? sender, RoutedEventArgs e)
    {
        _addOpen = true;
        UpdateCollectionActions();
        NameInput.Focus();
    }

    private void AddNameChanged(object? sender, TextChangingEventArgs e) =>
        CloseAddAction.Content = _addedInRow && string.IsNullOrEmpty(NameInput.Text) ? "Done" : "Cancel";

    private void DiscardAddDraft()
    {
        _addedInRow = false;
        CloseAddAction.Content = "Cancel";
        ClearTextAndUndoHistory(NameInput);
    }

    private void OnAddKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None)
        {
            e.Handled = true;
            CloseAdd(sender, e);
        }
    }

    private void CloseAdd(object? sender, RoutedEventArgs e)
    {
        DiscardAddDraft();
        Message.Text = FirstOrchidHint;
        _addOpen = false;
        UpdateCollectionActions();
        OpenAddAction.Focus(NavigationMethod.Tab);
    }

    private async void AddOrchid(object? sender, RoutedEventArgs e)
    {
        if (_store is null || !Entry.IsEnabled)
            return;

        Entry.IsEnabled = false;
        Message.Text = "Saving…";
        var name = NameInput.Text;
        try
        {
            var orchid = await Task.Run(() => _store.Add(name));
            _orchids.Insert(0, orchid);
            if (orchid.MatchesName(SearchInput.Text ?? ""))
                RefreshResults();
            else
                SearchInput.Clear();
            OrchidList.SelectedItem = orchid;
            OrchidList.ScrollIntoView(orchid);
            _addedInRow = true;
            NameInput.Clear();
            Message.Text = $"Added {orchid.Name} #{orchid.Id}.";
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
