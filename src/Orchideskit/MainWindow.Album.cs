using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Orchideskit;

public partial class MainWindow
{
    private Vector _profilePosition;
    private Vector _detailsPosition;

    private void ViewPhotos(object? sender, RoutedEventArgs e)
    {
        if (OrchidList.SelectedItem is not Orchid plant || !ViewPhotosAction.IsEffectivelyVisible)
            return;

        _profilePosition = Profile.Offset;
        _detailsPosition = Details.Offset;
        PhotoAlbum.PlantLabel.Text = $"{plant.Name} #{plant.Id}";
        ProfileContent.IsVisible = false;
        PhotoAlbum.IsVisible = true;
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

    private void ClearAlbum()
    {
        MainPicture.Source = null;
        MainFrame.IsVisible = false;
        ViewPhotosAction.IsVisible = false;
        Sprout.IsVisible = true;
        foreach (var row in PhotoAlbum.Rows.Items.OfType<ProfilePhotoRow>())
            row.ClearPicture();
        PhotoAlbum.Rows.ItemsSource = null;
        PhotoFeedback(null);
    }

    private void ShowAlbum(List<ProfilePhoto> photos)
    {
        MainPicture.Source = null;
        var existing = PhotoAlbum.Rows.Items.OfType<ProfilePhotoRow>().ToDictionary(row => row.Photo.Id);
        var rows = new List<ProfilePhotoRow>(photos.Count);
        foreach (var photo in photos)
        {
            if (!existing.Remove(photo.Id, out var row))
            {
                row = new ProfilePhotoRow();
                row.EditAction.Click += OpenPhotos;
                row.MainAction.Click += OpenPhotos;
                row.RemoveAction.Click += OpenPhotos;
                row.ReplaceAction.Click += OpenPhotos;
            }
            row.ShowPhoto(photo);
            if (photo.Main && !row.NeedsPicture)
                MainPicture.Source = row.Picture.Source;
            rows.Add(row);
        }
        foreach (var removed in existing.Values)
            removed.ClearPicture();

        PhotoFeedback(null);
        PhotoAlbum.Rows.ItemsSource = rows;
        ViewPhotosAction.Content = $"View photos ({photos.Count})";
        ViewPhotosAction.IsVisible = photos.Count > 0;
        MainFrame.IsVisible = photos.Exists(photo => photo.Main);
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
