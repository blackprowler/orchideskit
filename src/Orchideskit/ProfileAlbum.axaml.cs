using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Orchideskit;

internal sealed partial class ProfileAlbum : UserControl
{
    private long? _selectedId;
    private int _position;
    private bool _opening;

    public ProfileAlbum()
    {
        InitializeComponent();
        WireViewer();
        Rows.SelectionChanged += SelectPhoto;
        Rows.Tapped += (_, _) =>
        {
            if (Gallery.IsVisible && Selected is { IsPointerOver: true })
                ShowInViewer(_position);
        };
        // The row can resize before the list has arranged its new viewport. ScrollChanged
        // alone comes too late for the new offset to take effect in the same layout pass.
        Rows.SizeChanged += (_, _) => FitDates();
        Rows.AddHandler(ScrollViewer.ScrollChangedEvent, (_, e) =>
        {
            if (e.ViewportDelta != default || e.ExtentDelta != default)
                FitDates();
        });
        Diary.SizeChanged += (_, e) => LayoutDiary(e.NewSize.Width);
        SizeChanged += (_, _) => RevealFocus();
        Previous.Click += (_, _) => Step(-1);
        Next.Click += (_, _) => Step(1);
        ToggleGallery.Click += (_, _) => ToggleGrid();
        Tiles.AddHandler(Button.ClickEvent, PickTile);
        AddHandler(KeyDownEvent, Navigate, RoutingStrategies.Tunnel);
    }

    internal event Action? PicturesRequested;
    internal ProfilePhotoRow? Selected => Rows.SelectedItem as ProfilePhotoRow;
    internal ProfilePhotoRow? Main { get; private set; }
    internal IReadOnlyList<ProfilePhotoRow> Photos { get; private set; } = [];

    private void LayoutDiary(double width)
    {
        var beside = ExitScreen.IsVisible || width >= 660;
        PlantLabel.Classes.Set("compact", ExitScreen.IsVisible || !beside);
        AlbumBody.Margin = beside ? new Thickness(4, 4, 4, 12) : new Thickness(4);
        AlbumBody.Spacing = beside ? 8 : 4;
        AlbumHeading.Margin = beside ? new Thickness(0, 0, 0, 4) : default;
        Viewer.Classes.Set("compact", !beside);
        Viewer.Spacing = beside ? 6 : 3;
        if (ExitScreen.IsVisible)
            return;

        LayoutDates(beside);
        Stage.Height = beside ? 400 : Math.Min(178, Stage.Height);
        Gallery.MaxHeight = beside ? 462 : 253;
    }

    private void LayoutDates(bool beside)
    {
        Grid.SetColumn(Rows, beside ? 0 : 1);
        Grid.SetRow(Rows, beside ? 0 : 1);
        var besideWidth = ShowingEvents ? 260 : 228;
        Rows.Width = beside ? besideWidth : double.NaN;
        Rows.Margin = beside ? new Thickness(0, 0, 20, 0) : new Thickness(0, 4, 0, 0);
        Rows.BorderThickness = beside ? default : new Thickness(0, 1, 0, 0);
        Rows.TabIndex = beside ? 2 : 4;
        FitDates();
    }

    private void FitDates()
    {
        // DesiredSize includes each row's margin. Reserve the tallest row so a wrapped
        // main photo label also fits before the collector selects it with the pointer.
        if (Grid.GetRow(Rows) == 0)
            Rows.MaxHeight = 460;
        else if (Rows.ItemCount > 0)
        {
            var tallest = Rows.Items.Cast<ListBoxItem>().Max(row => row.DesiredSize.Height);
            // A long note should scroll inside the event list, leaving room for the preview.
            Rows.MaxHeight = (ShowingEvents ? Math.Min(tallest, 120) : tallest) + Rows.BorderThickness.Top;
        }
        RevealDate();
    }

    // Reserve room for the measured title, controls and one date. At larger text sizes or
    // with long captions retain a usable preview and let the profile scroll as usual.
    internal void FitStage(double viewportHeight)
    {
        if (ExitScreen.IsVisible && Diary.IsVisible)
        {
            Control surface = Gallery.IsVisible ? Gallery : Stage;
            var available = viewportHeight - AlbumBody.DesiredSize.Height + surface.Bounds.Height;
            surface.Height = Math.Max(Gallery.IsVisible ? 220 : 108, Math.Floor(available));
            return;
        }
        if (!Stage.IsEffectivelyVisible || Diary.Bounds.Width >= 660 || Stage.Bounds.Height <= 0)
            return;

        var otherContent = AlbumBody.DesiredSize.Height - Stage.Bounds.Height;
        // When Add photos needs another line, let the preview yield space for the
        // selected date. Keep at least twice the height of the step buttons.
        var wrapped = AddAction.IsVisible && AlbumAdd.Bounds.Top >= AlbumChoices.Bounds.Bottom;
        Stage.Height = Math.Clamp(Math.Floor(viewportHeight - otherContent), wrapped ? 80 : 108, 178);
    }

    internal void RevealFocus()
    {
        if (IsKeyboardFocusWithin && TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is Control focused)
            focused.BringIntoView();
    }

    // Scroll only the dated list. Bringing a date below the viewer into the outer viewport
    // would move the arrows out from under the pointer every time the collector steps.
    private void RevealDate()
    {
        if (!Rows.IsVisible || Rows.SelectedItem is not ListBoxItem row ||
            Rows.Scroll is not { } scroll || scroll.Viewport.Height <= 0)
            return;

        var y = scroll.Offset.Y;
        var bounds = row.Bounds;
        if (bounds.Top < y || bounds.Height > scroll.Viewport.Height)
            scroll.Offset = new Vector(0, bounds.Top);
        else if (bounds.Bottom > y + scroll.Viewport.Height)
            scroll.Offset = new Vector(0, bounds.Bottom - scroll.Viewport.Height);
    }

    internal void ClearPhotos()
    {
        if (!ShowingEvents)
            CloseViewer();
        Main?.ClearPicture();
        Main = null;
        Photos = [];
    }

    internal void ShowPhotos(List<ProfilePhoto> photos)
    {
        var rows = photos.ConvertAll(photo => new ProfilePhotoRow { Photo = photo });
        Main = rows.Find(row => row.Photo.Main);
        Photos = rows;
        if (IsVisible && !ShowingEvents)
            OpenViewer();
    }

    internal void OpenViewer()
    {
        SetAlbum(events: false);
        if (Photos.Count == 0)
        {
            if (_profileMessage is null)
                EmptyAlbum.Text = "No profile photos yet.";
            return;
        }

        Rows.ItemsSource = Photos;
        Diary.IsVisible = true;
        // A date edit may reorder the pictures. After deletion take the successor, wrapping
        // to the first photo when the last one in diary order was removed.
        _opening = true;
        Rows.SelectedItem = Photos.FirstOrDefault(row => row.Photo.Id == _selectedId)
            ?? Rows.Items[_position < Rows.ItemCount ? _position : 0];
        _opening = false;
    }

    internal void LeaveDiary()
    {
        CloseViewer();
        _selectedId = null;
        _position = 0;
        ShowingEvents = false;
        _eventId = _eventPhotoId = null;
        _eventPosition = 0;
    }

    private void CloseViewer()
    {
        Diary.IsVisible = false;
        Rows.SelectedIndex = -1;
        Rows.ItemsSource = null;
        Rows.ClearValue(KeyboardNavigation.TabOnceActiveElementProperty);
        EventHeading.Content = null;
        EmptyAlbum.Text = null;
        Gallery.IsVisible = false;
        Tiles.ClearValue(KeyboardNavigation.TabOnceActiveElementProperty);
        Tiles.Children.Clear();
        foreach (var row in Photos)
            row.ClearThumbnail();
    }

    private void SelectPhoto(object? sender, SelectionChangedEventArgs e)
    {
        ResetInspection();
        ClearEventPreview();
        if (e.RemovedItems.Count > 0 && e.RemovedItems[0] is ListBoxItem previous)
        {
            previous.SizeChanged -= DateSizeChanged;
            if (previous is ProfilePhotoRow row)
            {
                row.PictureChanged -= DisplayPicture;
                if (!row.Photo.Main && row.Picture is not null)
                    row.ClearPicture();
            }
        }
        if (Rows.SelectedItem is not ListBoxItem selected)
            return;

        KeyboardNavigation.SetTabOnceActiveElement(Rows, selected);
        RevealDate();
        selected.SizeChanged += DateSizeChanged;
        if (selected is EventDate date)
            SelectEvent(date);
        else if (selected is ProfilePhotoRow current)
            SelectProfilePhoto(current);
    }

    private void SelectProfilePhoto(ProfilePhotoRow current)
    {
        _selectedId = current.Photo.Id;
        _position = Rows.SelectedIndex;
        current.PictureChanged += DisplayPicture;
        DisplayPicture();

        var photo = current.Photo;
        Number.Text = $"Photo #{photo.Id}";
        DateLabel.Text = current.DateLabel.Text;
        Caption.Text = photo.Caption;
        MainStatus.IsVisible = photo.Main;
        MainAction.IsVisible = !photo.Main;
        ToggleGallery.IsVisible = Rows.ItemCount > 1;
        foreach (var action in new[] { EditAction, MainAction, ReplaceAction, RemoveAction })
            AutomationProperties.SetName(action, $"{action.Content} #{photo.Id}, {DateLabel.Text}");
        SetGrid(false);
    }

    private void DateSizeChanged(object? sender, SizeChangedEventArgs e) => RevealDate();

    private void DisplayPicture()
    {
        Picture.Source = _original ?? Selected?.Picture ?? EventPreview?.Picture;
        TransformPicture();
        PictureStatus.IsVisible = Picture.Source is null;
        var failed = Selected is { PictureFailed: true } || EventPreview is { Failed: true };
        PictureStatus.Text = failed ? "Photo unavailable" : "Loading photo…";
    }

    private void SetGrid(bool grid)
    {
        Gallery.IsVisible = grid;
        Stage.IsVisible = Commands.IsVisible = !grid;
        Caption.IsVisible = !grid && !string.IsNullOrEmpty(Caption.Text);
        Previous.IsVisible = Next.IsVisible = PhotoCount > 1;
        Previous.IsEnabled = PhotoIndex > 0;
        Next.IsEnabled = PhotoIndex + 1 < PhotoCount;
        Position.Text = grid ? $"{PhotoCount} photos" : $"{PhotoIndex + 1} of {PhotoCount}";
        var hint = grid ? "Show selected photo" : "Gallery for profile photos";
        AutomationProperties.SetName(ToggleGallery, hint);
        ToolTip.SetTip(ToggleGallery, hint);
        if (!_opening)
            PicturesRequested?.Invoke();
    }

    private void ToggleGrid()
    {
        if (Gallery.IsVisible)
        {
            ShowInViewer(_position);
            return;
        }

        if (Tiles.Children.Count == 0)
        {
            foreach (var row in Photos)
                Tiles.Children.Add(row.CreateTile(Tiles.Children.Count + 1));
        }
        for (var index = 0; index < Tiles.Children.Count; index++)
            Tiles.Children[index].Classes.Set("picked", index == _position);

        if (LoadingOriginal)
            ResetInspection(showPreview: true);
        SetGrid(true);
        UpdateLayout();
        FocusControl(Tiles.Children[_position]);
    }

    private void PickTile(object? sender, RoutedEventArgs e)
    {
        if (e.Source is Button tile)
        {
            if (Tiles.Children[_position] == tile)
                ResetInspection(showPreview: true);
            ShowInViewer(Tiles.Children.IndexOf(tile));
        }
    }

    private void ShowInViewer(int index)
    {
        if (index == _position)
            SetGrid(false);
        else
            Rows.SelectedIndex = index;
        UpdateLayout();
        FocusControl(Next.IsEnabled ? Next : Previous);
    }

    private static void FocusControl(Control control)
    {
        control.Focus(NavigationMethod.Tab);
        control.BringIntoView();
    }

    private void Step(int delta)
    {
        var target = PhotoIndex + delta;
        if (target < 0 || target >= PhotoCount)
            return;

        Button? navigation = null;
        if (Next.IsFocused)
            navigation = Next;
        else if (Previous.IsFocused)
            navigation = Previous;
        else if (ReloadAction.IsFocused)
            navigation = ReloadAction;
        var dates = Rows.IsKeyboardFocusWithin;
        var choosingMain = MainAction.IsFocused;
        if (Rows.SelectedItem is EventDate date)
            ShowEventPhoto(date, target);
        else
            Rows.SelectedIndex = target;
        if (navigation is { IsEnabled: false } or { IsVisible: false })
            FocusControl(Next.IsEnabled ? Next : Previous);
        else if (choosingMain && !MainAction.IsVisible)
            FocusControl(EditAction);
        else if (dates)
            Selected?.Focus(NavigationMethod.Directional);
    }

    private void Navigate(object? sender, KeyEventArgs e)
    {
        if (!IsEffectivelyEnabled || Rows.SelectedItem is null)
            return;
        if (!ShowingEvents && !Gallery.IsVisible && InspectKey(e))
        {
            e.Handled = true;
            return;
        }
        if (e.KeyModifiers != KeyModifiers.None)
            return;

        if (Gallery.IsVisible && Rows.IsKeyboardFocusWithin && e.Key is Key.Enter or Key.Space)
        {
            e.Handled = true;
            ShowInViewer(_position);
        }
        else if (Gallery.IsVisible)
            NavigateTiles(e);
        else if (e.Key is Key.Left or Key.Right)
        {
            e.Handled = true;
            Step(e.Key == Key.Left ? -1 : 1);
        }
    }

    private void NavigateTiles(KeyEventArgs e)
    {
        if (e.Source is not Button tile || !Tiles.Children.Contains(tile))
            return;

        var tiles = Tiles.Children;
        var columns = tiles.TakeWhile(item => item.Bounds.Top < tiles[0].Bounds.Bottom).Count();
        var delta = e.Key switch
        {
            Key.Up => -columns,
            Key.Down => columns,
            Key.Left => -1,
            Key.Right => 1,
            _ => 0
        };
        if (delta == 0)
            return;

        e.Handled = true;
        var target = tiles.IndexOf(tile) + delta;
        if (target >= 0 && target < tiles.Count)
            FocusControl(tiles[target]);
    }
}
