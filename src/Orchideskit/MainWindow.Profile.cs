using System.Data.Common;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Orchideskit;

public partial class MainWindow
{
    private ProfileEditor? _profileEditor;
    private bool _leavingProfile;

    private void EditProfile(object? sender, RoutedEventArgs e)
    {
        if (_profileEditor is not null || !Entry.IsEnabled || OrchidList.SelectedItem is not Orchid plant)
            return;

        var editor = new ProfileEditor(plant, _orchids);
        editor.SaveAction.Click += async (_, _) => await LeaveProfileAsync(save: true);
        editor.CloseAction.Click += async (_, _) => await LeaveProfileAsync();
        editor.CancelAction.Click += (_, _) => CancelEdit();
        editor.KeyDown += (_, key) =>
        {
            if (key.Key == Key.Escape && key.KeyModifiers == KeyModifiers.None)
            {
                key.Handled = true;
                CancelEdit();
            }
        };
        _profileEditor = editor;
        // Keep Search, the list and the divider available. Other commands could replace the collection or the draft.
        Header.IsEnabled = false;
        SelectionAction.SetCurrentValue(IsEnabledProperty, false);
        Entry.IsVisible = false;
        ProfileContent.IsVisible = false;
        Profile.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
        ProfileBody.Children.Add(editor);
    }

    private void SearchChanged(object? sender, TextChangingEventArgs e)
    {
        var original = _profileEditor?.Original;
        RefreshResults(original);
        if (original is not null)
            OrchidList.SelectedItem = original;
    }

    private async Task RequestSwitchAsync(ProfileEditor editor)
    {
        var destination = OrchidList.SelectedItem as Orchid;
        if (destination?.Id == editor.Original.Id)
            return;

        // Keep the saved row selected until the collector accepts the switch.
        OrchidList.SelectedItem = editor.Original;
        if (destination is not null)
            await LeaveProfileAsync(destination);
    }

    private void CancelEdit()
    {
        if (!_leavingProfile && _profileEditor is { } editor)
        {
            RemoveEditor(editor);
            EditProfileAction.Focus(NavigationMethod.Tab);
        }
    }

    private void RemoveEditor(ProfileEditor editor)
    {
        ProfileBody.Children.Remove(editor);
        _profileEditor = null;
        Profile.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        ProfileContent.IsVisible = true;
        Header.IsEnabled = true;
        SelectionAction.SetCurrentValue(IsEnabledProperty, true);
        UpdateCollectionActions();
    }

    private async Task LeaveProfileAsync(Orchid? destination = null, bool closeApp = false, bool save = false)
    {
        if (_leavingProfile || _profileEditor is not { } editor || _store is not { } store)
            return;

        // Only this request owns the destination. A rejected or cancelled request leaves nothing to replay.
        _leavingProfile = true;
        try
        {
            // Finish the list gesture or cancelled window close before opening a modal or replacing rows.
            if (destination is not null || closeApp)
                await Task.Yield();
            var choice = save ? ProfileChoice.Save : ProfileChoice.Discard;
            if (!save && editor.HasChanges)
            {
                choice = await new ProfileChangesWindow().Ask(this, editor.Original, destination, closeApp);
                if (choice == ProfileChoice.Cancel)
                {
                    editor.NameInput.Focus(NavigationMethod.Tab);
                    return;
                }
            }

            Orchid? saved = null;
            if (choice == ProfileChoice.Save)
            {
                saved = await SaveProfileAsync(editor, store);
                if (saved is null)
                    return;
                _orchids[_orchids.FindIndex(p => p.Id == saved.Id)] = saved;
            }

            RemoveEditor(editor);
            if (closeApp)
                Close(); // OnClosing still waits for outstanding reads before releasing the collection.
            else
                ShowSavedProfile(editor.Original, saved, destination);
        }
        finally
        {
            _leavingProfile = false;
        }
    }

    private async Task<Orchid?> SaveProfileAsync(ProfileEditor editor, OrchidStore store)
    {
        if (editor.ReadDraft() is not { } draft)
            return null;

        Workspace.IsEnabled = false;
        editor.Message.Text = "Saving…";
        try
        {
            var saved = await Task.Run(() => store.SaveProfile(draft));
            if (saved is not null)
                return saved;
            editor.Message.Text = $"Orchid #{draft.Id} wasn’t found. Cancel and reopen your collection.";
        }
        catch (Exception ex) when (ex is DbException or IOException or UnauthorizedAccessException)
        {
            editor.Message.Text = FileLinkException.Guidance(ex) ??
                $"Couldn’t save the profile for #{draft.Id}. Check access to the data folder and try again.";
        }
        finally
        {
            Workspace.IsEnabled = true;
        }
        editor.SaveAction.Focus(NavigationMethod.Tab);
        return null;
    }

    private void ShowSavedProfile(Orchid original, Orchid? saved, Orchid? destination)
    {
        if (destination is not null)
        {
            if (saved is not null || !original.MatchesName(SearchInput.Text ?? ""))
                RefreshResults();
            else
                EndLinkNavigation();
            OrchidList.SelectedItem = destination;
            FocusResult();
            return;
        }
        if (saved is not null)
        {
            // A rename from the list can take the row out of the current search.
            var returnToList = !_enteredProfile && saved.Name != original.Name;
            RefreshResults(returnToList ? null : saved);
            OrchidList.SelectedItem = saved;
            if (returnToList)
            {
                FocusResult();
                return;
            }
        }
        EditProfileAction.Focus(NavigationMethod.Tab);
    }
}
