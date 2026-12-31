using System.Data.Common;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;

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
    private int _pendingReads;
    private bool _closeAfterReads;
    private bool _importingPhotos;
    private readonly TranslateTransform _pinnedProfile = new();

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
        _placement = ApplyInitialPlacement(placement);
        WireWorkspaceEvents();
        WireMenuHoverState();
    }

    private WindowPlacement ApplyInitialPlacement(WindowPlacement? placement)
    {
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
        // Opened can precede the window manager registering the normal frame on X11.
        if (bounds.Maximized)
            Activated += MaximizeOnFirstActivation;
        return bounds;
    }

    private void WireWorkspaceEvents()
    {
        Choices.ChoiceChanged += Review.SetChecked;
        Review.AddEvent.Click += OpenSelectionEvent;
        WireAlbum();
        Receipt.ReviewEntries.Click += OpenActivity;
        Activity.Reload.Click += OpenActivity;
        Activity.SwitchList.Click += OpenActivity;
        Activity.ViewOrchid.Click += InspectOrchid;
        Activity.Edit.Click += OpenEvent;
        Activity.EditEntries.Click += EditActivityEntries;
        Activity.RemoveEntry.Click += ChangeEventRemoval;
        Activity.RestoreEntry.Click += ChangeEventRemoval;
        Activity.ChangeEntries.Click += ChangeEventRemoval;
        Review.ReviewChanged += (id, value) =>
        {
            Choices.SetChecked(id, value);
            if (value)
                SearchInput.Focus(NavigationMethod.Tab);
        };
        PositionChanged += (_, _) => ScheduleCapture();
        Resized += (_, _) => ScheduleCapture();
        PropertyChanged += (_, change) =>
        {
            if (change.Property == WindowStateProperty)
                WindowStateChanged(change);
            if (change.Property == FontSizeProperty)
                LayoutHistory();
        };
        ReadingArea.SizeChanged += (_, _) => LayoutHistory();
        // A new title can finish measuring after the flex panel has chosen a wrap point.
        CurrentSection.SizeChanged += (_, _) => Header.InvalidateMeasure();
        Profile.ScrollChanged += (_, _) => _pinnedProfile.Y = Profile.Offset.Y;
        // Anchor to the event being read as columns change and earlier notes rewrap.
        Timeline.AddHandler(Button.ClickEvent, OpenEvent);
        Timeline.ContainerPrepared += (_, e) => Profile.RegisterAnchorCandidate(e.Container);
        Timeline.ContainerClearing += (_, e) => Profile.UnregisterAnchorCandidate(e.Container);
        Workspace.SizeChanged += (_, _) => UpdateDivider();
        Closed += (_, _) =>
        {
            ClearAlbum();
            _collectionLease?.Dispose();
        };
        OrchidList.AddHandler(KeyDownEvent, OnListKeyDown, RoutingStrategies.Tunnel);
        OrchidList.GotFocus += (_, e) =>
        {
            // Shift+Tab from the heading passes through the list on the way to Back.
            if (_profileEditor is null && e.NavigationMethod != NavigationMethod.Tab)
                EndLinkNavigation();
        };
    }

    private void WireMenuHoverState()
    {
        if (MoreAction.Flyout is not MenuFlyout menu)
            return;

        // X11 can report motion at the same physical point when the popup appears.
        // Compare screen pixels because the menu and owner may have different origins.
        PixelPoint? lastPointer = null;
        PixelPoint? parked = null;
        void RememberPointer(object? sender, PointerEventArgs e) =>
            lastPointer = this.PointToScreen(e.GetPosition(this));

        AddHandler(PointerMovedEvent, RememberPointer, RoutingStrategies.Tunnel);
        AddHandler(PointerPressedEvent, RememberPointer, RoutingStrategies.Tunnel);
        AddHandler(PointerReleasedEvent, RememberPointer, RoutingStrategies.Tunnel);
        MoreAction.AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key is Key.Space or Key.Enter or Key.Down)
                parked = lastPointer;
        }, RoutingStrategies.Tunnel);
        MoreAction.AddHandler(PointerPressedEvent, (_, _) => parked = null, RoutingStrategies.Tunnel);
        menu.Closed += (_, _) => parked = null;

        foreach (var item in menu.Items.OfType<MenuItem>())
        {
            item.PointerEnteredItem += (_, e) =>
            {
                if (parked is not null)
                    e.Handled = true;
                else
                    item.Classes.Add("hover");
            };
            item.PointerMoved += (_, e) =>
            {
                lastPointer = item.PointToScreen(e.GetPosition(item));
                if (parked is null || parked == lastPointer)
                    return;
                parked = null;
                item.Classes.Add("hover");
                item.Focus(NavigationMethod.Pointer);
            };
            // Arrowing back under a stationary pointer must still show the keyboard outline.
            item.PointerExited += (_, _) => item.Classes.Remove("hover");
            item.LostFocus += (_, _) => item.Classes.Remove("hover");
        }
    }

    private void LayoutHistory()
    {
        // The last 24 DIPs are always reserved for spacing and the scrollbar.
        var space = ReadingArea.Bounds;
        var wide = space.Width - 24 >= 62 * FontSize;
        ReadingArea.ColumnDefinitions[0].MaxWidth = wide && _beforeScreen is null ? 1484 : double.PositiveInfinity;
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
        if (_beforeScreen is not null)
            return;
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
        var limit = FormatDividerLimit((int)current, (int)minimum, (int)maximum);
        AutomationProperties.SetHelpText(Divider,
            $"List width: {current}{limit}. Use Left and Right, or Home and End for the limits.");
    }

    private static string FormatDividerLimit(int current, int minimum, int maximum)
    {
        if (current == minimum)
            return " (minimum)";
        if (current == maximum)
            return " (maximum)";
        return "";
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
            Message.Text = ex is FileLinkException { InnerException: null }
                ? ex.Message
                : "Is this collection already open? Close other copies of Orchideskit, check folder access and restart.";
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
            UpdateCollectionActions();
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
            Message.Text = OrchidStore.GetCollectionProblem(ex) switch
            {
                CollectionProblem.UnsupportedVersion =>
                    "This collection version isn’t supported. Open it with a compatible version of Orchideskit.",
                CollectionProblem.InvalidData =>
                    "Couldn’t open your collection because some data is invalid. Keep the original safe and get help checking a copy.",
                _ => FileLinkException.Guidance(ex) ??
                    "Couldn’t open your collection. Check access to the data folder, then restart Orchideskit."
            };
        }
    }

    internal async Task<long[]> ImportPhotosAsync(long orchidId, long? eventId,
        (string Path, string? ProfileDate, string Caption)[] files, CancellationToken cancellationToken)
    {
        if (_store is not { } store || !IsVisible || !Workspace.IsEnabled || !Entry.IsEnabled || !BackupAction.IsEnabled)
            throw new InvalidOperationException("Wait for the collection to be available and try again.");

        _importingPhotos = true;
        BackupAction.IsEnabled = false;
        Message.Text = "Importing photos…";
        try
        {
            var selection = files.ToArray();
            var ids = await Task.Run(() => store.ImportPhotos(orchidId, eventId, selection, cancellationToken), cancellationToken);
            Message.Text = "Photos saved.";
            return ids;
        }
        catch (OperationCanceledException)
        {
            Message.Text = "Photo import cancelled.";
            throw;
        }
        catch (Exception error) when (error is IOException or ArgumentException)
        {
            Message.Text = FileLinkException.Guidance(error) ??
                "Couldn’t save the photos. Check the selection and available space, then try again.";
            throw;
        }
        finally
        {
            _importingPhotos = false;
            BackupAction.IsEnabled = true;
        }
    }

    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (_store is not null && !BackupAction.IsEnabled)
        {
            // Don't queue a close behind pending reads or start a draft prompt during a file operation.
            e.Cancel = true;
            if (_importingPhotos)
                Message.Text = "Importing photos. Please close Orchideskit again when the import finishes.";
            else
                ShowBackupMessage("Backup in progress. Please close Orchideskit again when it finishes.");
            return;
        }
        if (!Workspace.IsEnabled || (_store is not null && !Entry.IsEnabled))
            e.Cancel = true;
        if (!e.Cancel && _profileEditor is { } editor && (_leavingProfile || editor.HasChanges))
        {
            e.Cancel = true;
            await LeaveProfileAsync(closeApp: true);
            return;
        }
        // Even a superseded read can still have collection.db open.
        if (!e.Cancel && _pendingReads > 0)
        {
            _closeAfterReads = true;
            Workspace.IsEnabled = false;
            e.Cancel = true;
        }
        if (!e.Cancel && _collectionLease is not null)
        {
            CapturePlacement();
            PlacementOnClose = _placement;
        }
    }
}
