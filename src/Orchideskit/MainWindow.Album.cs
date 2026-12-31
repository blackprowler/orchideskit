using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Styling;

namespace Orchideskit;

public partial class MainWindow
{
    private Vector _profilePosition;
    private Vector _detailsPosition;
    private sealed record BeforeScreen(Vector Offset, ThemeVariant? Theme);
    private BeforeScreen? _beforeScreen;
    private bool _screenKeyDown;

    private void WireAlbum()
    {
        PhotoAlbum.BackAction.Click += (_, _) => ReturnToProfile();
        PhotoAlbum.AddAction.Click += OpenPhotos;
        PhotoAlbum.EditAction.Click += OpenPhotos;
        PhotoAlbum.MainAction.Click += OpenPhotos;
        PhotoAlbum.ReplaceAction.Click += OpenPhotos;
        PhotoAlbum.RemoveAction.Click += OpenPhotos;
        PhotoAlbum.ReloadAction.Click += ReloadPhotos;
        PhotoAlbum.PicturesRequested += () => QueuePictures(saved: false);
        PhotoAlbum.ScreenRequested += ToggleScreen;
        Profile.AddHandler(KeyDownEvent, AlbumKeyDown, RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, (_, e) =>
        {
            if (e.Key == Key.F)
                _screenKeyDown = false;
        }, RoutingStrategies.Tunnel);
        Deactivated += (_, _) => _screenKeyDown = false;
        PhotoAlbum.AlbumBody.SizeChanged += (_, _) => PhotoAlbum.FitStage(Profile.Bounds.Height);
        Profile.SizeChanged += (_, e) =>
        {
            PhotoAlbum.FitStage(e.NewSize.Height);
            PhotoAlbum.RevealFocus();
        };
    }

    private void ViewPhotos(object? sender, RoutedEventArgs e)
    {
        if (OrchidList.SelectedItem is not Orchid plant || !ViewPhotosAction.IsEffectivelyVisible)
            return;

        _profilePosition = Profile.Offset;
        _detailsPosition = Details.Offset;
        PhotoAlbum.PlantLabel.Text = $"{plant.Name} #{plant.Id}";
        ProfileContent.IsVisible = false;
        PhotoAlbum.IsVisible = true;
        PhotoAlbum.OpenViewer();
        Profile.ScrollToHome();
        Profile.UpdateLayout();
        PhotoAlbum.BackAction.Focus(NavigationMethod.Tab);
        QueuePictures(saved: false);
    }

    private void AlbumKeyDown(object? sender, KeyEventArgs e)
    {
        if (!PhotoAlbum.IsEffectivelyVisible || !PhotoAlbum.IsEffectivelyEnabled)
            return;

        if (e.Key == Key.F && e.KeyModifiers is KeyModifiers.None or KeyModifiers.Shift)
        {
            e.Handled = true;
            if (!_screenKeyDown)
                ToggleScreen();
            _screenKeyDown = true;
        }
        else if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None)
        {
            e.Handled = true;
            if (_beforeScreen is not null)
                LeaveScreen();
            else if (PhotoAlbum.Gallery.IsVisible || !PhotoAlbum.BackToPreview())
                ReturnToProfile();
        }
    }

    private void ToggleScreen()
    {
        if (_beforeScreen is not null)
        {
            LeaveScreen();
            return;
        }
        if (PhotoAlbum.Selected is null || !PhotoAlbum.IsEffectivelyEnabled)
            return;

        CapturePlacement();
        _beforeScreen = new BeforeScreen(Profile.Offset, RequestedThemeVariant);
        RequestedThemeVariant = ThemeVariant.Dark;
        PresentAlbum(full: true);
        Profile.ScrollToHome();
        PhotoAlbum.FocusScreen();
        // Request last so a synchronous reversal can restore the diary and its focus.
        WindowState = WindowState.FullScreen;
    }

    private void PresentAlbum(bool full)
    {
        HeaderBar.IsVisible = !full;
        Entry.IsVisible = !full && !_showArchive && _addOpen;
        Sidebar.SetCurrentValue(IsVisibleProperty, !full);
        Divider.SetCurrentValue(IsVisibleProperty, !full);
        Grid.SetColumn(ReadingPane, full ? 0 : 1);
        Grid.SetColumnSpan(ReadingPane, full ? 2 : 1);
        ProfileSurface.Classes.Set("expanded", full);
        Profile.Focusable = !full;
        PhotoAlbum.SetFullScreen(full);
        LayoutHistory();
        Profile.UpdateLayout();
    }

    private void WindowStateChanged(AvaloniaPropertyChangedEventArgs change)
    {
        // X11 can report the old state again before acknowledging the request. Only
        // a return from full screen (or its minimized state) dismisses the viewer.
        if (_beforeScreen is not null && change.OldValue is WindowState.FullScreen or WindowState.Minimized &&
            change.NewValue is WindowState.Normal or WindowState.Maximized)
            LeaveScreen();
        ScheduleCapture();
    }

    private void LeaveScreen()
    {
        if (_beforeScreen is not { } prior)
            return;
        _beforeScreen = null;
        // Let the window manager restore its normal frame. On X11 the decorations
        // can return after this setter, so reapplying client dimensions here shrinks it.
        WindowState = _placement.Maximized ? WindowState.Maximized : WindowState.Normal;
        RequestedThemeVariant = prior.Theme;
        PresentAlbum(full: false);
        Profile.Offset = prior.Offset;
        Profile.UpdateLayout();
        var target = PhotoAlbum.Selected is null ? PhotoAlbum.BackAction : PhotoAlbum.EnterScreen;
        target.Focus(NavigationMethod.Tab);
        target.BringIntoView();
    }

    private void HideAlbum()
    {
        if (!PhotoAlbum.IsVisible)
            return;
        LeaveScreen();
        PhotoAlbum.IsVisible = false;
        PhotoAlbum.LeaveDiary();
        QueuePictures(saved: false);
        ProfileContent.IsVisible = true;
    }

    private void ReturnToProfile()
    {
        HideAlbum();
        RestorePhotoFocus(ViewPhotosAction.IsVisible ? ViewPhotosAction : AddPhotosAction,
            _profilePosition, _detailsPosition);
    }

    private void RestorePhotoFocus(Button target, Vector position, Vector details)
    {
        Profile.UpdateLayout();
        Profile.Offset = position;
        Details.Offset = details;
        Profile.UpdateLayout();
        target.Focus(NavigationMethod.Tab);
        target.BringIntoView();
    }

    private void ClearAlbum(bool keepFeedback = false)
    {
        MainPicture.Source = null;
        MainFrame.IsVisible = false;
        ViewPhotosAction.IsVisible = false;
        Sprout.IsVisible = true;
        PhotoAlbum.ClearPhotos();
        if (!keepFeedback)
            PhotoFeedback(null);
    }

    private void ShowAlbum(List<ProfilePhoto> photos)
    {
        PhotoAlbum.ShowPhotos(photos);
        PhotoFeedback(null);
        ViewPhotosAction.Content = $"View photos ({photos.Count})";
        ViewPhotosAction.IsVisible = photos.Count > 0;
        MainFrame.IsVisible = PhotoAlbum.Main is not null;
        Sprout.IsVisible = !MainFrame.IsVisible;
    }

    private void PhotoFeedback(string? message)
    {
        PhotoMessage.Text = message;
        PhotoAlbum.Message.Text = message;
        ReloadPhotosAction.IsVisible = message is not null;
        PhotoAlbum.ReloadAction.IsVisible = message is not null;
    }
}
