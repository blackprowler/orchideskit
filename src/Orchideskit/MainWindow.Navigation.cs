using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Orchideskit;

public partial class MainWindow
{
    private void SwitchCollection(object? sender, RoutedEventArgs e)
    {
        var archive = sender == ShowArchive;
        if (Activity.IsVisible)
        {
            CloseActivity();
            if (archive == _showArchive)
            {
                UpdateHeader();
                Entry.IsVisible = !_showArchive && _addOpen;
                ReturnFromActivity();
                return;
            }
        }
        ShowSection(archive);
        SearchInput.Clear();
        RefreshResults();
        SearchInput.Focus();
    }

    private void CloseActivity()
    {
        _activityRequest++;
        _reviewEventId = null;
        _activityConfirmation = null;
        Activity.Clear();
        Activity.IsVisible = false;
    }

    private Orchid? ActivityOrchid() => Activity.SelectedEntry is { } entry
        ? _orchids.FirstOrDefault(plant => plant.Id == entry.OrchidId) : null;

    private void InspectOrchid(object? sender, RoutedEventArgs e)
    {
        if (ActivityOrchid() is not { } plant)
            return;

        // Keep the Activity list for the return trip, including its virtualized row positions.
        Activity.IsVisible = false;
        if (Review.IsVisible)
        {
            Review.IsVisible = false;
            SelectionAction.Content = "Resume selection";
        }
        EndLinkNavigation();
        ShowSection(plant.Archive is not null);
        RefreshResults(plant);
        OrchidList.SelectedItem = plant;
        OrchidList.ScrollIntoView(plant);
        Workspace.UpdateLayout();
        FocusProfile();
    }

    private void ReturnFromActivity()
    {
        Workspace.UpdateLayout();
        if (Entry.IsVisible)
            NameInput.Focus(NavigationMethod.Tab);
        else if (OrchidList.IsEffectivelyVisible && OrchidList.SelectedItem is Orchid plant)
            OrchidList.ContainerFromItem(plant)?.Focus(NavigationMethod.Tab);
        else
            SearchInput.Focus(NavigationMethod.Tab);
    }

    private void ShowSection(bool archive)
    {
        _showArchive = archive;
        UpdateHeader();
        UpdateCollectionActions();
        Message.Text = _backupProgress ?? FirstOrchidHint;
    }

    private void UpdateHeader()
    {
        ShowMyOrchids.IsVisible = Activity.IsVisible || _showArchive;
        ShowArchive.IsVisible = Activity.IsVisible || !_showArchive;
        // Keep My orchids → More → Search intact in Archive. Tab from its list reaches Activity.
        if (_showArchive)
            ShowActivity.TabIndex = 2;
        else
            ShowActivity.ClearValue(KeyboardNavigation.TabIndexProperty);
        Back.IsVisible = !Activity.IsVisible && _previous is not null;
        var current = (Activity.IsVisible, _showArchive) switch
        {
            (true, _) => ShowActivity,
            (_, true) => ShowArchive,
            _ => ShowMyOrchids
        };
        CollectionTitle.Text = (string?)current.Content;
        SectionIcon.Data = (Geometry?)current.Tag;
        Grid.SetColumn(CurrentSection, Grid.GetColumn(current));
        Header.InvalidateMeasure();
    }

    private void RefreshResults(Orchid? openProfile = null)
    {
        // A new search, section or collection must not inherit the previous selection's links.
        if (openProfile is null)
            EndLinkNavigation();
        var fragment = SearchInput.Text ?? "";
        var (rows, total, matches) = FilterVisibleOrchids(fragment, openProfile?.Id);

        SearchSummary.Text = fragment.Length == 0 ? $"{total} total" : $"{matches} of {total}";
        ResetSidebar();
        OrchidList.ItemsSource = rows;
        if (Review.IsVisible)
            Choices.ShowPlants(rows, Review.Contains);
        SearchMessage.Text = FormatSearchMessage(rows.Count, total);
    }

    private void ToggleSelection(object? sender, RoutedEventArgs e)
    {
        if (Review.IsVisible)
        {
            EndSelection();
            SelectionAction.Focus(NavigationMethod.Tab);
            return;
        }

        Review.RefreshPlants(_orchids);
        Review.IsVisible = true;
        SelectionAction.Content = "Cancel selection";
        RefreshResults();
        SearchInput.Focus(NavigationMethod.Tab);
    }

    private void EndSelection()
    {
        Review.IsVisible = false;
        Review.ClearSelection();
        Choices.ClearChoices();
        SelectionAction.Content = "Select orchids";
    }

    private (List<Orchid> Rows, int Total, int Matches) FilterVisibleOrchids(string fragment, long? keepId)
    {
        var total = 0;
        var matches = 0;
        var rows = new List<Orchid>();
        foreach (var plant in _orchids)
        {
            if ((plant.Archive is not null) != _showArchive)
                continue;
            total++;
            if (plant.MatchesName(fragment))
                matches++;
            else if (plant.Id != keepId)
                continue;
            // Keep a renamed nonmatch for navigation, but don't count it as a match.
            rows.Add(plant);
        }
        return (rows, total, matches);
    }

    private string? FormatSearchMessage(int visibleRows, int sectionTotal)
    {
        if (visibleRows > 0)
            return null;
        if (sectionTotal > 0)
            return "No orchids match this search.";
        if (_showArchive)
            return "No archived orchids.";
        return _orchids.Count > 0 ? "No active orchids. Choose Archive to find archived plants." : null;
    }

    private void ClearSearch(object? sender, RoutedEventArgs e)
    {
        SearchInput.Clear();
        SearchInput.Focus();
    }

    private void OnSearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None)
        {
            e.Handled = true;
            if (!string.IsNullOrEmpty(SearchInput.Text))
                SearchInput.Clear();
        }
    }

    private void OnListKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.None)
        {
            e.Handled = true;
            if (e.Source is ListBoxItem row)
            {
                if (!row.IsSelected)
                {
                    // Tab can reach a row before the profile's first layout.
                    row.IsSelected = true;
                    Profile.UpdateLayout();
                }
                if (_profileEditor is null)
                    FocusProfile();
                else if (!_leavingProfile)
                    _profileEditor.NameInput.Focus(NavigationMethod.Tab);
            }
        }
    }

    private void OnListTapped(object? sender, TappedEventArgs e)
    {
        if (_profileEditor is not null || e.Source is not Control source ||
            source.FindAncestorOfType<ListBoxItem>(includeSelf: true) is not { IsSelected: true })
            return;

        if (e.RoutedEvent == DoubleTappedEvent)
        {
            e.Handled = true;
            FocusProfile();
        }
        else
            EndLinkNavigation(); // A click on the already focused row doesn't raise GotFocus.
    }

    private async void SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        // Semibold text can move a wrapped line between rows without changing the total extent.
        SidebarMoved();
        if (_profileEditor is { } editor)
        {
            await RequestSwitchAsync(editor);
            return;
        }

        Receipt.Clear();
        DivisionLinks.Children.Clear();
        HideAlbum();
        var profileLoad = Task.WhenAll(RefreshTimeline(), RefreshPhotos());
        if (OrchidList.SelectedItem is not Orchid plant)
        {
            await profileLoad;
            return;
        }
        ShowDivisions(plant);
        DivisionLinks.IsVisible = DivisionLinks.Children.Count > 0;
        ArchiveAction.Content = _showArchive ? "Restore orchid" : "Archive orchid";
        Details.ScrollToHome();
        Profile.ScrollToHome();

        if (e.RemovedItems.Count == 1 && e.RemovedItems[0] is Orchid previous
            && !previous.MatchesName(SearchInput.Text ?? ""))
        {
            // Finish the input gesture before replacing the list's row containers.
            await Task.Yield();
            if (_profileEditor is null && ReferenceEquals(OrchidList.SelectedItem, plant) && OrchidList.Items.Contains(previous))
            {
                RefreshResults();
                OrchidList.SelectedItem = plant;
                FocusResult();
            }
        }
        await profileLoad;
    }

    private void EndLinkNavigation()
    {
        _enteredProfile = false;
        _previous = null;
        Back.IsVisible = false;
    }

    private void FocusProfile(ReturnPoint? previous = null)
    {
        HideAlbum();
        Details.ScrollToHome();
        Profile.ScrollToHome();
        _enteredProfile = true;
        _previous = previous;
        Back.IsVisible = previous is not null;
        if (previous is not null)
        {
            var plant = _orchids.Single(p => p.Id == previous.Id);
            BackFull.Text = $"Back to {plant.Name} #{plant.Id}";
            BackId.Text = $"Back to #{plant.Id}";
            AutomationProperties.SetName(Back, BackFull.Text);
            ToolTip.SetTip(Back, BackFull.Text);
        }
        ProfileHeading.Focus(NavigationMethod.Tab);
    }

    private void OnHeadingKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers != KeyModifiers.None)
            return;

        // Keep the existing Enter-to-return and Tab-to-first-action paths from the heading.
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            BackToCollection();
        }
        else if (e.Key == Key.Tab)
        {
            e.Handled = EditProfileAction.Focus(NavigationMethod.Tab);
        }
    }

    private void ShowDivisions(Orchid plant)
    {
        if (plant.Origin is { } origin)
        {
            AddDivisionDate(origin);
            AddLink("Mother", _orchids.Single(p => p.Id == origin.MotherId));
        }
        var divisions = _orchids.Where(p => p.Origin?.MotherId == plant.Id)
            .GroupBy(p => p.Origin!).OrderByDescending(group => group.Key.Date, StringComparer.Ordinal);
        foreach (var division in divisions)
        {
            AddDivisionDate(division.Key);
            foreach (var child in division)
                AddLink("Child", child);
        }
    }

    private void AddDivisionDate(DivisionOrigin origin) => DivisionLinks.Children.Add(new TextBlock
    {
        Text = $"Division · {Orchid.FormatDate(origin.Date) ?? "Date unknown"}",
        FontWeight = FontWeight.SemiBold,
        TextWrapping = TextWrapping.Wrap
    });

    private void AddLink(string role, Orchid relative)
    {
        var label = $"{role}: {relative.Name} #{relative.Id}" + (relative.Archive is null ? "" : " (archived)");
        var link = new Button { Content = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap } };
        AutomationProperties.SetName(link, label);
        link.Click += (_, _) =>
        {
            if (OrchidList.SelectedItem is not Orchid source)
                return;
            var previous = new ReturnPoint(source.Id, SearchInput.Text, OrchidList.Scroll!.Offset, _previous);
            var keepSearch = _showArchive == (relative.Archive is not null) && relative.MatchesName(SearchInput.Text ?? "");
            OpenRelative(relative, keepSearch ? SearchInput.Text : "", previous);
        };
        DivisionLinks.Children.Add(link);
    }

    private void GoBack(object? sender, RoutedEventArgs e)
    {
        if (_previous is not { } previous)
            return;

        OpenRelative(_orchids.Single(p => p.Id == previous.Id), previous.Search, previous.Earlier);
        // A section change can replace the rows and their scroll extent.
        OrchidList.UpdateLayout();
        OrchidList.Scroll!.Offset = previous.Offset;
    }

    private void OpenRelative(Orchid relative, string? search, ReturnPoint? previous)
    {
        var switchSection = _showArchive != (relative.Archive is not null);
        if (switchSection)
            ShowSection(relative.Archive is not null);
        SearchInput.Text = search;
        if (switchSection || !string.IsNullOrEmpty(search))
            RefreshResults(relative);
        OrchidList.SelectedItem = relative;
        OrchidList.ScrollIntoView(relative);
        FocusProfile(previous);
    }

    private void BackToCollection()
    {
        EndLinkNavigation();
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
}
