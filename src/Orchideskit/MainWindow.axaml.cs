using System.Data.Common;
using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Orchideskit;

public partial class MainWindow : Window
{
    private OrchidStore? _store;
    private FileStream? _collectionLease;
    private string? _damagedPath;
    private readonly List<Orchid> _orchids = [];
    private sealed record ReturnPoint(long Id, string? Search, Vector Offset, ReturnPoint? Earlier);
    private ReturnPoint? _previous;
    private bool _enteredProfile;
    private bool _showArchive;
    private bool _addOpen;
    private bool _addedInRow;
    private int _timelineRequest;
    private int _pendingTimelineReads;
    private bool _closeAfterTimelineReads;
    private readonly TranslateTransform _pinnedProfile = new();
    public Func<FilePickerSaveOptions, Task<string?>>? PickBackupPath { get; set; }
    public Func<Task<string?>>? PickRecoveryPath { get; set; }

    private WindowPlacement _placement;
    private bool _capturePending;
    private double? _listShare;
    public WindowPlacement? PlacementOnClose { get; private set; }

    public MainWindow() : this(null) { }

    public MainWindow(WindowPlacement? placement)
    {
        InitializeComponent();
        // Windows UI Automation loses the first focus event in a separate menu window.
        if (OperatingSystem.IsWindows())
            Classes.Add("overlayMenus");
        var saved = placement is { Width: > 0, Height: > 0 };
        var bounds = saved ? placement! : new WindowPlacement(0, 0, Width, Height, false, null);
        var screen = saved ? Screens.ScreenFromPoint(new PixelPoint(bounds.X, bounds.Y)) : null;
        // Some X11 desktops don't designate a primary display.
        screen ??= Screens.Primary ?? (Screens.All.Count > 0 ? Screens.All[0] : null);
        if (screen is not null)
            bounds = bounds.Fit(screen.WorkingArea, screen.Scaling, new Size(MinWidth, MinHeight));
        if (saved)
            Position = new PixelPoint(bounds.X, bounds.Y);
        else
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Width = bounds.Width;
        Height = bounds.Height;
        _listShare = bounds.ListShare is > 0 and <= .44 ? bounds.ListShare : null;
        _placement = bounds;
        // Opened can precede the window manager registering the normal frame on X11.
        if (bounds.Maximized)
            Activated += MaximizeOnFirstActivation;
        PositionChanged += (_, _) => ScheduleCapture();
        Resized += (_, _) => ScheduleCapture();
        PropertyChanged += (_, change) =>
        {
            if (change.Property == WindowStateProperty)
                ScheduleCapture();
            if (change.Property == FontSizeProperty)
                LayoutHistory();
        };
        ReadingArea.SizeChanged += (_, _) => LayoutHistory();
        Profile.ScrollChanged += (_, _) => _pinnedProfile.Y = Profile.Offset.Y;
        // Anchor to the event being read as columns change and earlier notes rewrap.
        Timeline.ContainerPrepared += (_, e) => Profile.RegisterAnchorCandidate(e.Container);
        Timeline.ContainerClearing += (_, e) => Profile.UnregisterAnchorCandidate(e.Container);
        Workspace.SizeChanged += (_, _) => UpdateDivider();
        Closed += (_, _) => _collectionLease?.Dispose();
        OrchidList.AddHandler(KeyDownEvent, OnListKeyDown, RoutingStrategies.Tunnel);
        OrchidList.GotFocus += (_, e) =>
        {
            // Shift+Tab from the heading passes through the list on the way to Back.
            if (e.NavigationMethod != NavigationMethod.Tab)
                EndLinkNavigation();
        };
        // MenuItem focuses on hover as well as arrow keys. Arrowing back under a
        // stationary pointer must show the outline even though :pointerover is still true.
        var menus = new[] { MoreAction.Flyout, EditDetailsAction.Flyout }.OfType<MenuFlyout>();
        foreach (var item in menus.SelectMany(menu => menu.Items).OfType<MenuItem>())
        {
            item.PointerEntered += (_, _) => item.Classes.Add("hover");
            item.PointerExited += (_, _) => item.Classes.Remove("hover");
            item.LostFocus += (_, _) => item.Classes.Remove("hover");
        }
    }

    private void LayoutHistory()
    {
        // The last 24 DIPs are always reserved for spacing and the scrollbar.
        var space = ReadingArea.Bounds;
        var wide = space.Width - 24 >= 62 * FontSize;
        ReadingArea.ColumnDefinitions[0].MaxWidth = wide ? 1484 : 764;
        ProfileContent.ColumnDefinitions[0].Width = new GridLength(wide ? 2 : 1, GridUnitType.Star);
        ProfileContent.ColumnDefinitions[1].Width = wide ? new GridLength(3, GridUnitType.Star) : new GridLength(0);
        Grid.SetRow(HistorySection, wide ? 0 : 1);
        Grid.SetColumn(HistorySection, wide ? 1 : 0);
        HistorySection.Classes.Set("wide", wide);
        // Keep one continuous scroll path for History. Only a tall profile needs its own scrollbar.
        Details.MaxHeight = wide ? Math.Max(0, space.Height - 12) : double.PositiveInfinity;
        Details.RenderTransform = wide ? _pinnedProfile : null;
        Details.Classes.Set("wide", wide);
    }

    private void MaximizeOnFirstActivation(object? sender, EventArgs e)
    {
        Activated -= MaximizeOnFirstActivation;
        WindowState = WindowState.Maximized;
    }

    // A window manager can report the maximized size before the state change.
    private void ScheduleCapture()
    {
        if (_capturePending)
            return;
        _capturePending = true;
        Dispatcher.UIThread.Post(() =>
        {
            _capturePending = false;
            if (IsVisible)
                CapturePlacement();
        }, DispatcherPriority.Background);
    }

    private void CapturePlacement()
    {
        if (WindowState == WindowState.Normal)
            _placement = new WindowPlacement(Position.X, Position.Y, ClientSize.Width, ClientSize.Height, false, _listShare);
        else if (WindowState == WindowState.Maximized)
            _placement = _placement with { Maximized = true, ListShare = _listShare };
    }

    private void DragDivider(object? sender, VectorEventArgs e) =>
        UpdateDivider(Workspace.ColumnDefinitions[0].ActualWidth + e.Vector.X);

    private void OnDividerKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers != KeyModifiers.None)
            return;

        var current = Workspace.ColumnDefinitions[0].ActualWidth;
        switch (e.Key)
        {
            case Key.Left: UpdateDivider(current - 16); break;
            case Key.Right: UpdateDivider(current + 16); break;
            case Key.Home: UpdateDivider(0); break;
            case Key.End: UpdateDivider(Workspace.Bounds.Width); break;
            default: return;
        }
        e.Handled = true;
    }

    private void UpdateDivider(double? requested = null)
    {
        var width = Workspace.Bounds.Width;
        if (width < MinWidth)
            return;

        const double minimum = 240;
        var maximum = Math.Min(520, Math.Floor(width * .44));
        // Only an explicit adjustment changes the preferred proportion.
        if (requested is double pixels)
            _listShare = Math.Clamp(pixels, minimum, maximum) / width;

        var column = Workspace.ColumnDefinitions[0];
        var current = Math.Round(column.ActualWidth);
        if (_listShare is double share)
        {
            current = Math.Clamp(Math.Round(share * width), minimum, maximum);
            column.MinWidth = minimum;
            column.MaxWidth = maximum;
            column.Width = new GridLength(current);
        }
        var limit = current == minimum ? " (minimum)" : current == maximum ? " (maximum)" : "";
        AutomationProperties.SetHelpText(Divider,
            $"List width: {current}{limit}. Use Left and Right, or Home and End for the limits.");
    }

    private async void LoadCollection(object? sender, EventArgs e)
    {
        Workspace.IsEnabled = false;
        try
        {
            var (path, lease) = await Task.Run(App.LockCollection);
            _collectionLease = lease;
            await OpenCollection(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Message.Text = "Is this collection already open? Close other copies of Orchideskit, check folder access and restart.";
        }
        finally
        {
            Workspace.IsEnabled = true;
            if (Entry.IsEnabled)
                (Entry.IsVisible ? NameInput : SearchInput).Focus();
            else if (_damagedPath is not null)
                MoreAction.Focus(NavigationMethod.Tab);
        }
    }

    private async Task OpenCollection(string path)
    {
        try
        {
            var store = await Task.Run(() => new OrchidStore(path));
            _orchids.AddRange(await Task.Run(store.ListAll));
            _store = store;
            RefreshResults();
            BackupAction.IsEnabled = true;

            _addOpen = _orchids.Count == 0;
            UpdateAddVisibility();
            Message.Text = FirstOrchidHint;
            Entry.IsEnabled = true;
        }
        catch (DbException ex) when (OrchidStore.IsCorruption(ex))
        {
            _damagedPath = path;
            // Keep the normal busy-state binding for when the collection reopens.
            MoreAction.SetCurrentValue(IsEnabledProperty, true);
            Message.Text = "The collection appears damaged. Choose More → Recover to open a backup and keep the damaged file separately.";
        }
        catch (Exception ex) when (ex is DbException or IOException or UnauthorizedAccessException)
        {
            Message.Text = "Couldn’t open your collection. Check access to the data folder, then restart Orchideskit.";
        }
    }

    private async Task<string?> SaveAs(FilePickerSaveOptions options)
    {
        using var file = await StorageProvider.SaveFilePickerAsync(options);
        return file is null ? null : file.TryGetLocalPath() ?? throw new IOException("Choose a local file.");
    }

    private async void BackUpCollection(object? sender, RoutedEventArgs e)
    {
        if (_store is null || !BackupAction.IsEnabled)
            return;

        BackupAction.IsEnabled = false;
        try
        {
            var path = await (PickBackupPath ?? SaveAs)(new FilePickerSaveOptions
            {
                Title = "Back up collection",
                SuggestedFileName = $"Orchideskit-{DateTime.Today:yyyy-MM-dd}.db",
                DefaultExtension = "db",
                // Confirm the final path ourselves: some pickers append the extension afterwards.
                ShowOverwritePrompt = false
            });
            var exists = path is not null && await Task.Run(() => File.Exists(path));
            if (path is null || (exists && !await new ReplaceBackupWindow().Confirm(this, path)))
            {
                Message.Text = "Backup cancelled.";
                return;
            }

            Message.Text = "Backing up collection…";
            await Task.Run(() => _store.Backup(path, overwrite: exists));
            Message.Text = "Backup saved.";
        }
        catch (Exception ex) when (ex is DbException or IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            Message.Text = "Couldn’t back up the collection. Choose another file or check folder access.";
        }
        finally
        {
            BackupAction.IsEnabled = true;
            MoreAction.Focus(NavigationMethod.Tab);
        }
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (!Workspace.IsEnabled || (_store is not null && !Entry.IsEnabled))
            e.Cancel = true;
        // Even a superseded read can still have collection.db open.
        if (!e.Cancel && _pendingTimelineReads > 0)
        {
            _closeAfterTimelineReads = true;
            Workspace.IsEnabled = false;
            e.Cancel = true;
        }
        if (!e.Cancel && _collectionLease is not null)
        {
            CapturePlacement();
            PlacementOnClose = _placement;
        }
    }

    private async Task<string?> OpenBackup()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Recover collection from backup",
            AllowMultiple = false
        });
        using var file = files.SingleOrDefault();
        return file is null ? null : file.TryGetLocalPath() ?? throw new IOException("Choose a local file.");
    }

    private async void RecoverCollection(object? sender, RoutedEventArgs e)
    {
        if ((_store is null && _damagedPath is null) || !MoreAction.IsEffectivelyEnabled)
            return;

        Workspace.IsEnabled = false;
        try
        {
            var path = await (PickRecoveryPath ?? OpenBackup)();
            var replace = _damagedPath is not null || _orchids.Count != 0;
            if (path is null || (replace && !await new ReplaceBackupWindow().ConfirmRecovery(this, path, _damagedPath is not null)))
            {
                Message.Text = "Recovery cancelled.";
                return;
            }

            Message.Text = "Recovering collection…";
            if (_damagedPath is { } damaged)
            {
                var preserved = await Task.Run(() => OrchidStore.RecoverDamaged(damaged, path));
                _damagedPath = null;
                await OpenCollection(damaged);
                await new ReplaceBackupWindow().ShowSafetyCopy(this, preserved, damaged: true);
                return;
            }
            var (plants, safety) = await Task.Run(() => _store!.Recover(path, replace));
            OrchidList.SelectedItem = null;
            _orchids.Clear();
            _orchids.AddRange(plants);
            DiscardAddDraft();
            ClearTextAndUndoHistory(SearchInput);
            RefreshResults();
            Message.Text = "Collection recovered.";
            if (safety is not null)
                await new ReplaceBackupWindow().ShowSafetyCopy(this, safety);
        }
        catch (Exception ex) when (ex is DbException or IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            Message.Text = "Couldn’t recover. Check the file and folder access.";
        }
        finally
        {
            Workspace.IsEnabled = true;
            MoreAction.Focus(NavigationMethod.Tab);
        }
    }

    private static void ClearTextAndUndoHistory(TextBox input)
    {
        // Clear alone leaves discarded text available through Undo.
        input.IsUndoEnabled = false;
        input.Clear();
        input.IsUndoEnabled = true;
    }

    private void SwitchCollection(object? sender, RoutedEventArgs e)
    {
        ShowSection(!_showArchive);
        SearchInput.Clear();
        RefreshResults();
        SearchInput.Focus();
    }

    private void ShowSection(bool archive)
    {
        _showArchive = archive;
        CollectionTitle.Text = _showArchive ? "Archive" : "My orchids";
        Grid.SetColumn(CurrentSection, _showArchive ? 2 : 1);
        ShowMyOrchids.IsVisible = _showArchive;
        UpdateAddVisibility();
        Message.Text = FirstOrchidHint;
    }

    private void SearchChanged(object? sender, TextChangingEventArgs e) => RefreshResults();

    private void RefreshResults(Orchid? openProfile = null)
    {
        // A new search, section or collection must not inherit the previous selection's links.
        if (openProfile is null)
            EndLinkNavigation();
        var fragment = SearchInput.Text ?? "";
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
            else if (plant.Id != openProfile?.Id)
                continue;
            // Keep a renamed nonmatch for navigation, but don't count it as a match.
            rows.Add(plant);
        }

        CollectionTotal.Text = total.ToString(CultureInfo.CurrentCulture);
        if (_showArchive)
            ActiveCountSpace.Text = (_orchids.Count - total).ToString(CultureInfo.CurrentCulture);
        MatchCount.Text = fragment.Length == 0 ? null : matches == 1 ? "1 match" : $"{matches} matches";
        OrchidList.ItemsSource = rows;
        SearchMessage.Text = rows.Count > 0 ? null
            : total > 0 ? "No orchids match this search."
            : _showArchive ? "No archived orchids."
            : _orchids.Count > 0 ? "No active orchids. Choose Archive to find archived plants." : null;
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
                FocusProfile();
            }
        }
    }

    private void OnListTapped(object? sender, TappedEventArgs e)
    {
        if (e.Source is not Control source || source.FindAncestorOfType<ListBoxItem>(includeSelf: true) is not { IsSelected: true })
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
        DivisionLinks.Children.Clear();
        RefreshTimeline();
        if (OrchidList.SelectedItem is not Orchid plant)
            return;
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
            if (!ReferenceEquals(OrchidList.SelectedItem, plant) || !OrchidList.Items.Contains(previous))
                return;
            RefreshResults();
            OrchidList.SelectedItem = plant;
            FocusResult();
        }
    }

    private async void RefreshTimeline(bool eventSaved = false, long? editedId = null)
    {
        // A later selection can even return to the same ID before this read finishes.
        var request = ++_timelineRequest;
        Timeline.ItemsSource = null;
        if (_store is not { } store || OrchidList.SelectedItem is not Orchid plant)
            return;

        var confirmation = eventSaved ? $"Event saved for {plant.Name} #{plant.Id}." : null;
        TimelineMessage.Text = "Opening history…";
        _pendingTimelineReads++;
        try
        {
            var entries = await Task.Run(() => store.History(plant.Id));
            if (request != _timelineRequest)
                return;
            Timeline.ItemsSource = entries;
            TimelineMessage.Text = confirmation ?? (entries.Count == 0 ? "No events yet." : null);
        }
        catch (DbException)
        {
            if (request == _timelineRequest)
                TimelineMessage.Text = eventSaved
                    ? $"{confirmation} Couldn’t refresh events. Check folder access and open History to reload them."
                    : "Couldn’t load events. Check access to the data folder and reopen History.";
        }
        finally
        {
            if (--_pendingTimelineReads == 0 && _closeAfterTimelineReads)
            {
                _closeAfterTimelineReads = false;
                Workspace.IsEnabled = true;
                Close();
            }
        }

        if (eventSaved && request == _timelineRequest && AddEventAction.IsFocused)
        {
            Profile.UpdateLayout();
            var row = editedId is long id
                ? Timeline.GetRealizedContainers().FirstOrDefault(c => c.DataContext is HistoryEntry entry && entry.EventId == id)
                : null;
            if (row is not null)
            {
                row.FindDescendantOfType<Button>()?.Focus(NavigationMethod.Tab);
                row.BringIntoView();
            }
            else
                TimelineMessage.BringIntoView();
        }
    }

    public static FuncValueConverter<string, Geometry> EventIcon { get; } = new(kind =>
        StreamGeometry.Parse(kind switch
        {
            "Bloom" => "M7 6a3 3 0 1 1 6 0 3.2 3.2 0 1 1 2 6 3.1 3.1 0 1 1-5 3 3.1 3.1 0 1 1-5-3 3.2 3.2 0 1 1 2-6Z M8 10a2 2 0 1 0 4 0a2 2 0 1 0-4 0",
            "Repotting" => "M10 11V9Q3 9 3 3Q10 3 10 9Q10 3 17 2Q17 9 10 9 M4 11H16L14 18H6Z",
            "Fertilizing" => "M10 2Q4 10 4 12A6 6 0 0 0 16 12Q16 10 10 2Z M7 12Q7 15 10 15",
            "Division" => "M10 18V10M10 10L4 4M10 10L16 4M4 9V4H9M11 4H16V9",
            "General note" => "M4 2H16V18H4Z M7 6H13 M7 10H13 M7 14H10",
            "Restored" => "M7 3L2 8L7 13 M2 8H12A5 5 0 0 1 12 18H10",
            _ => "M2 3H18V7H2Z M4 7V17H16V7 M8 10H12"
        }));

    private void EndLinkNavigation()
    {
        _enteredProfile = false;
        _previous = null;
        Back.IsVisible = false;
    }

    private void FocusProfile(ReturnPoint? previous = null)
    {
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
            e.Handled = EditDetailsAction.Focus(NavigationMethod.Tab);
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
    }

    private async void EditPrice(object? sender, RoutedEventArgs e)
    {
        if (_store is null || OrchidList.SelectedItem is not Orchid plant)
            return;

        var editor = new PriceWindow { DataContext = plant, Store = _store };
        await ShowEditor(editor, plant);
    }

    private async void EditDate(object? sender, RoutedEventArgs e)
    {
        if (_store is null || OrchidList.SelectedItem is not Orchid plant)
            return;

        var editor = new AcquisitionDateWindow { DataContext = plant, Store = _store };
        await ShowEditor(editor, plant);
    }

    private async void Classify(object? sender, RoutedEventArgs e)
    {
        if (_store is null || OrchidList.SelectedItem is not Orchid plant)
            return;

        var editor = new ClassificationWindow { DataContext = plant, Store = _store };
        await ShowEditor(editor, plant);
    }

    private async void OpenEvent(object? sender, RoutedEventArgs e)
    {
        if (_store is null || OrchidList.SelectedItem is not Orchid plant || sender is not Button action)
            return;

        var entry = action.DataContext as HistoryEntry;
        var editor = new EventWindow
        {
            DataContext = plant,
            Store = _store,
            Original = entry,
            HasChildren = entry?.HasChildren(_orchids) == true,
            AllowChildEntry = false
        };
        var saved = await editor.ShowDialog<HistoryEntry?>(this);
        if (saved is null)
        {
            action.Focus(NavigationMethod.Tab);
            return;
        }
        if (editor.HasChildren && saved.Date != entry?.Date)
        {
            // The profile links and the list both hold the children's original division date.
            for (var i = 0; i < _orchids.Count; i++)
                if (_orchids[i].Origin is { } origin && origin.EventId == saved.EventId)
                    _orchids[i] = _orchids[i] with { Origin = origin with { Date = saved.Date } };
            RefreshDivisionLinks(plant);
        }
        AddEventAction.Focus(NavigationMethod.Tab);
        RefreshTimeline(eventSaved: true, editedId: entry?.EventId);
    }

    private async void OpenHistory(object? sender, RoutedEventArgs e)
    {
        if (_store is null || OrchidList.SelectedItem is not Orchid plant)
            return;

        var history = new HistoryWindow { DataContext = plant, Store = _store, Plants = _orchids };
        await history.ShowDialog(this);
        if (history.Plants != _orchids)
        {
            _orchids.Clear();
            _orchids.AddRange(history.Plants);
            RefreshDivisionLinks(_orchids.Single(p => p.Id == plant.Id));
        }
        else
            RefreshTimeline();
        (sender as Button)?.Focus(NavigationMethod.Tab);
    }

    private void RefreshDivisionLinks(Orchid plant)
    {
        RefreshResults(plant);
        OrchidList.SelectedItem = plant;
        OrchidList.ScrollIntoView(plant);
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
        RefreshResults();
        SearchInput.Focus();
    }

    private async void EditNotes(object? sender, RoutedEventArgs e)
    {
        if (_store is null || OrchidList.SelectedItem is not Orchid plant)
            return;

        var editor = new NotesWindow { DataContext = plant, Store = _store };
        await ShowEditor(editor, plant);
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
            RefreshResults(_enteredProfile ? updated : null);
            OrchidList.SelectedItem = updated;
        }
        // A rename from the list can take the row out of the current search.
        if (editor is RenameWindow && !_enteredProfile)
            FocusResult();
        else
            EditDetailsAction.Focus(NavigationMethod.Tab);
    }

    private string? FirstOrchidHint =>
        !_showArchive && _orchids.Count == 0 ? "Add your first orchid to start your collection." : null;

    private void UpdateAddVisibility()
    {
        Entry.IsVisible = !_showArchive && _addOpen;
        OpenAddAction.IsVisible = !_showArchive && !_addOpen;
        // Recompute the flex gap when the trailing action group changes width.
        Header.InvalidateMeasure();
    }

    private void OpenAdd(object? sender, RoutedEventArgs e)
    {
        _addOpen = true;
        UpdateAddVisibility();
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
        UpdateAddVisibility();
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
