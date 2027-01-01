using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Avalonia.VisualTree;

namespace Orchideskit;

public partial class MainWindow
{
    private sealed record DiarySource(long OrchidId, long? EventId, EventPhoto? Preview, Vector Profile, Vector Details);
    private DiarySource? _diarySource;
    private DiarySource? _pendingHistoryReturn;
    private sealed record BeforeScreen(Vector Offset, ThemeVariant? Theme);
    private BeforeScreen? _beforeScreen;
    private bool _screenKeyDown;

    private void WireAlbum()
    {
        PhotoAlbum.BackAction.Click += (_, _) => ReturnToProfile();
        AddEventAction.LostFocus += (_, _) => _pendingHistoryReturn = null;
        PhotoAlbum.ProfileChoice.Click += SwitchAlbum;
        PhotoAlbum.EventChoice.Click += SwitchAlbum;
        PhotoAlbum.AddAction.Click += OpenPhotos;
        PhotoAlbum.EditAction.Click += ChangeDiaryPhoto;
        PhotoAlbum.MainAction.Click += OpenPhotos;
        PhotoAlbum.ReplaceAction.Click += ChangeDiaryPhoto;
        PhotoAlbum.RemoveAction.Click += ChangeDiaryPhoto;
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

        OpenDiary(plant);
    }

    private void OpenDiary(Orchid plant, long? eventId = null, EventPhoto? preview = null)
    {
        _diarySource = new(plant.Id, eventId, preview, Profile.Offset, Details.Offset);
        PhotoAlbum.PlantLabel.Text = $"{plant.Name} #{plant.Id}";
        PhotoAlbum.BackAction.Content = eventId.HasValue ? "Back to History" : "Back to profile";
        ProfileContent.IsVisible = false;
        PhotoAlbum.IsVisible = true;
        if (eventId.HasValue)
            ShowDiaryEvents(eventId, preview);
        else
            ShowDiaryProfile();
        Profile.ScrollToHome();
        Profile.UpdateLayout();
        PhotoAlbum.BackAction.Focus(NavigationMethod.Tab);
    }

    private void SwitchAlbum(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { IsEffectivelyVisible: true, IsEffectivelyEnabled: true } choice ||
            PhotoAlbum.ShowingEvents == (choice == PhotoAlbum.EventChoice))
            return;

        if (choice == PhotoAlbum.EventChoice)
            ShowDiaryEvents();
        else
            ShowDiaryProfile();
        Profile.ScrollToHome();
        Profile.UpdateLayout();
        choice.Focus(NavigationMethod.Tab);
    }

    private void ShowDiaryProfile()
    {
        PhotoAlbum.OpenViewer();
        QueuePictures(saved: false);
    }

    private void ShowDiaryEvents(long? eventId = null, EventPhoto? preview = null)
    {
        PhotoAlbum.Feedback(events: true, ReloadHistoryAction.IsVisible ? TimelineMessage.Text : null);
        PhotoAlbum.OpenEvents(Timeline.Items.OfType<HistoryEntry>(), _eventPictures, eventId, preview);
        if (Timeline.ItemsSource is null && !ReloadHistoryAction.IsVisible)
            PhotoAlbum.ClearEvents();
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
        if (!PhotoAlbum.HasSelection || !PhotoAlbum.IsEffectivelyEnabled)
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
        var target = PhotoAlbum.HasSelection ? PhotoAlbum.EnterScreen : PhotoAlbum.BackAction;
        target.Focus(NavigationMethod.Tab);
        target.BringIntoView();
        PhotoAlbum.RevealSelectedTile();
    }

    private void HideAlbum()
    {
        if (!PhotoAlbum.IsVisible)
            return;
        LeaveScreen();
        PhotoAlbum.IsVisible = false;
        PhotoAlbum.LeaveDiary();
        if (OrchidList.SelectedItem is Orchid plant && _diarySource?.OrchidId == plant.Id)
            QueuePictures(saved: false);
        else
            ++_pictureRequest;
        _diarySource = null;
        ProfileContent.IsVisible = true;
    }

    private void ReturnToProfile()
    {
        var source = _diarySource;
        HideAlbum();
        if (source is null || OrchidList.SelectedItem is not Orchid plant || source.OrchidId != plant.Id)
            return;

        // Escape closes the diary even while Reload History has detached the rows.
        // Keep the original offsets until the full scroll extent exists again.
        if (source.EventId.HasValue && Timeline.ItemsSource is null && !ReloadHistoryAction.IsVisible)
        {
            Profile.UpdateLayout();
            if (AddEventAction.Focus(NavigationMethod.Tab))
            {
                _pendingHistoryReturn = source;
                AddEventAction.BringIntoView();
            }
            return;
        }
        RestoreDiaryFocus(source);
    }

    private void FinishHistoryReturn(int request)
    {
        var source = _pendingHistoryReturn;
        _pendingHistoryReturn = null;
        if (source is not null && CurrentEventPictures(request) && AddEventAction.IsFocused &&
            ProfileContent.IsEffectivelyVisible && ProfileContent.IsEffectivelyEnabled &&
            OrchidList.SelectedItem is Orchid plant && plant.Id == source.OrchidId)
            RestoreDiaryFocus(source);
    }

    private void RestoreDiaryFocus(DiarySource source)
    {
        var target = ViewPhotosAction.IsVisible ? ViewPhotosAction : AddPhotosAction;
        if (source.EventId is long id)
        {
            Profile.UpdateLayout();
            var row = TimelineContainer(id)?.FindDescendantOfType<TimelineRow>();
            target = row?.DiaryOpener(source.Preview) ?? (ReloadHistoryAction.IsVisible ? ReloadHistoryAction : AddEventAction);
        }
        RestorePhotoFocus(target, source.Profile, source.Details);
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
        ReloadPhotosAction.IsVisible = message is not null;
        PhotoAlbum.Feedback(events: false, message);
    }
}
