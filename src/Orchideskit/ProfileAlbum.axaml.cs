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
            if (Gallery.IsVisible && Rows.SelectedItem is ListBoxItem { IsPointerOver: true })
                ShowInViewer(PhotoIndex);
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
        // The native window can finish resizing after full screen has closed.
        // Follow changes to the layout, leaving ordinary scrolling alone.
        Gallery.ScrollChanged += (_, e) =>
        {
            if (e.ViewportDelta != default || e.ExtentDelta != default)
                RevealSelectedTile();
        };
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
        if (Grid.GetRow(Rows) == 0)
            Rows.MaxHeight = 460;
        else if (!ShowingEvents && Rows.ItemCount > 0)
        {
            // A wrapped main photo label should fit even before the pointer selects it.
            var tallest = Rows.Items.Cast<ListBoxItem>().Max(row => row.DesiredSize.Height);
            Rows.MaxHeight = tallest + Rows.BorderThickness.Top;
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
        if (!Stage.IsEffectivelyVisible || Diary.Bounds.Width >= 660 || Stage.DesiredSize.Height <= 0)
            return;

        // AlbumBody can resize before Stage is arranged. Use the same measure pass for both.
        var otherContent = AlbumBody.DesiredSize.Height - Stage.DesiredSize.Height;
        // Let event details and wrapped commands take room down to two step-button heights.
        var wrapped = AddAction.IsVisible && AlbumAdd.Bounds.Top >= AlbumChoices.Bounds.Bottom;
        Stage.Height = Math.Clamp(Math.Floor(viewportHeight - otherContent), ShowingEvents || wrapped ? 80 : 108, 178);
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
        if (!Rows.IsVisible || Rows.SelectedItem is not ListBoxItem row)
            return;

        if (row is EventDate && Grid.GetRow(Rows) == 1)
        {
            // Reserve one measured event, including its margin. A long note on a different
            // date must not push this selection below the viewer and its wrapped commands.
            var height = row.DesiredSize.Height;
            Rows.MaxHeight = (height > 0 ? Math.Min(height, 120) : 120) + Rows.BorderThickness.Top;
        }
        if (Rows.Scroll is not { } scroll || scroll.Viewport.Height <= 0)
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
        Position.Text = null;
        EmptyAlbum.Text = null;
        Gallery.IsVisible = false;
        ClearTiles();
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

    internal void ConfirmProfileSave(Button action, ProfilePhotoRow? row)
    {
        if (action == EditAction && row is not null)
            ShowScreenNotice($"Changes saved for profile photo #{row.Photo.Id}.");
    }

    private void SelectProfilePhoto(ProfilePhotoRow current)
    {
        if (_selectedId != current.Photo.Id)
            ScreenNotice.Text = null;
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

    private void SelectPicture(int index)
    {
        if (Rows.SelectedItem is EventDate date)
            ShowEventPhoto(date, index);
        else
            Rows.SelectedIndex = index;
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
        SelectPicture(target);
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
        if (!Gallery.IsVisible && InspectKey(e))
        {
            e.Handled = true;
            return;
        }
        if (e.KeyModifiers != KeyModifiers.None)
            return;

        if (Gallery.IsVisible && Rows.IsKeyboardFocusWithin && e.Key is Key.Enter or Key.Space)
        {
            e.Handled = true;
            ShowInViewer(PhotoIndex);
        }
        else if (Gallery.IsVisible)
            NavigateTiles(e);
        else if (e.Key is Key.Left or Key.Right)
        {
            e.Handled = true;
            Step(e.Key == Key.Left ? -1 : 1);
        }
    }
}
