using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Orchideskit;

public partial class MainWindow
{
    private Vector _profilePosition;
    private Vector _detailsPosition;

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
        if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None)
        {
            e.Handled = true;
            ReturnToProfile();
        }
    }

    private void HideAlbum()
    {
        if (!PhotoAlbum.IsVisible)
            return;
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
