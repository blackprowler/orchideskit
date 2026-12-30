using System.ComponentModel;
using System.Data.Common;
using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;

namespace Orchideskit;

public partial class MainWindow
{
    private int _photoRequest;
    private Task _thumbnailLoad = Task.CompletedTask;

    internal Func<FilePickerOpenOptions, Task<string[]>>? PickPhotoPaths { get; set; }

    private async Task<string[]> OpenPhotoFiles(FilePickerOpenOptions options)
    {
        var files = await StorageProvider.OpenFilePickerAsync(options);
        try
        {
            return files.Select(file => file.TryGetLocalPath() ?? throw new IOException("Choose local photos.")).ToArray();
        }
        finally
        {
            foreach (var file in files)
                file.Dispose();
        }
    }

    private async Task<ReviewedPhoto[]> ChoosePhotos(OrchidStore store, long orchidId)
    {
        Message.Text = "Choosing photos…";
        var options = new FilePickerOpenOptions
        {
            Title = "Add profile photos",
            AllowMultiple = true,
            FileTypeFilter =
            [
                new FilePickerFileType("Photos")
                {
                    Patterns = ["*.jpg", "*.jpeg", "*.png", "*.webp"],
                    MimeTypes = ["image/jpeg", "image/png", "image/webp"]
                },
                FilePickerFileTypes.All
            ]
        };
        string[] paths;
        try
        {
            paths = await (PickPhotoPaths ?? OpenPhotoFiles)(options);
        }
        catch (OperationCanceledException)
        {
            // Some native providers report cancellation instead of an empty selection.
            return [];
        }
        catch (Exception error) when (error is COMException or Win32Exception or Tmds.DBus.Protocol.DBusExceptionBase)
        {
            throw new IOException("Couldn’t open the photo picker.", error);
        }
        if (paths.Length == 0)
            return [];

        Message.Text = "Checking photos…";
        return await Task.Run(() => store.ReviewPhotos(orchidId, null, paths));
    }

    private async void OpenPhotos(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { IsEffectivelyEnabled: true, IsEffectivelyVisible: true } action ||
            _store is not { } store || OrchidList.SelectedItem is not Orchid plant || !MoreAction.IsEffectivelyEnabled)
            return;

        var row = action.FindAncestorOfType<ProfilePhotoRow>();
        var status = Message.Text;
        var position = Profile.Offset;
        var detailsPosition = Details.Offset;
        // Hold the original selection, any open Add draft and the collection lease through dismissal.
        Workspace.IsEnabled = false;
        try
        {
            ReviewedPhoto[] selection = row is null ? await ChoosePhotos(store, plant.Id) : [];
            if (row is null && selection.Length == 0)
                return;

            Message.Text = status;
            var review = new ProfilePhotoWindow(plant, row, selection)
            {
                Store = store,
                RequestedThemeVariant = RequestedThemeVariant,
                Width = Math.Min(760, ClientSize.Width)
            };
            if (await review.ShowReview(this))
            {
                status = $"Photos saved for orchid #{plant.Id}.";
                Message.Text = status;
                await RefreshPhotos(saved: true);
            }
        }
        catch (Exception error) when (IsPhotoFailure(error))
        {
            status = "Couldn’t open the photos. Check file access and try again.";
        }
        finally
        {
            Message.Text = status;
            Workspace.IsEnabled = true;
            if (OrchidList.SelectedItem is Orchid current && current.Id == plant.Id)
            {
                Profile.UpdateLayout();
                Profile.Offset = position;
                Details.Offset = detailsPosition;
                Profile.UpdateLayout();
                var target = row is not null && Album.Items.Contains(row) ? row.EditAction : AddPhotosAction;
                target.Focus(NavigationMethod.Tab);
                target.BringIntoView();
            }
        }
    }

    private async void ReloadPhotos(object? sender, RoutedEventArgs e)
    {
        AddPhotosAction.Focus(NavigationMethod.Tab);
        await RefreshPhotos();
    }

    private void ClearAlbum()
    {
        foreach (var row in Album.Items.OfType<ProfilePhotoRow>())
            row.ClearPicture();
        Album.ItemsSource = null;
        PhotoMessage.Text = null;
        ReloadPhotosAction.IsVisible = false;
    }

    private bool CurrentAlbum(int request) => request == _photoRequest && !_closeAfterReads;

    private async Task RefreshPhotos(bool saved = false)
    {
        var request = ++_photoRequest;
        if (!saved)
            ClearAlbum();
        if (_store is not { } store || OrchidList.SelectedItem is not Orchid plant)
            return;

        _pendingReads++;
        try
        {
            var photos = await Task.Run(() => store.ProfilePhotos(plant.Id));
            if (!CurrentAlbum(request))
                return;

            // Show the rows immediately. Once the previous load finishes, only the
            // current request can start another thumbnail on this window's UI thread.
            var rows = ShowAlbum(photos);
            await _thumbnailLoad;
            foreach (var row in rows)
            {
                if (!CurrentAlbum(request))
                    return;
                if (row.Picture.Source is not null)
                    continue;
                _thumbnailLoad = LoadThumbnail(store, request, row, saved);
                await _thumbnailLoad;
            }
        }
        catch (Exception error) when (IsPhotoFailure(error))
        {
            if (CurrentAlbum(request))
            {
                ClearAlbum();
                OfferPhotoReload(saved, error);
            }
        }
        finally
        {
            CompleteRead();
        }
    }

    private async Task LoadThumbnail(OrchidStore store, int request, ProfilePhotoRow row, bool saved)
    {
        var id = row.Photo.Id;
        try
        {
            var bytes = await Task.Run(() => store.PhotoThumbnail(id));
            if (CurrentAlbum(request))
                row.Picture.Source = ProfilePhotoRow.DecodeThumbnail(bytes);
        }
        catch (Exception error) when (IsPhotoFailure(error))
        {
            if (CurrentAlbum(request))
                OfferPhotoReload(saved, error);
        }
    }

    private List<ProfilePhotoRow> ShowAlbum(List<ProfilePhoto> photos)
    {
        // Metadata edits and appends leave every existing picture and its framing unchanged.
        var existing = Album.Items.OfType<ProfilePhotoRow>().ToDictionary(row => row.Photo.Id);
        var rows = new List<ProfilePhotoRow>(photos.Count);
        foreach (var photo in photos)
        {
            if (!existing.Remove(photo.Id, out var row))
            {
                row = new ProfilePhotoRow();
                row.EditAction.Click += OpenPhotos;
            }
            row.ShowPhoto(photo);
            rows.Add(row);
        }
        foreach (var removed in existing.Values)
            removed.ClearPicture();
        PhotoMessage.Text = null;
        ReloadPhotosAction.IsVisible = false;
        Album.ItemsSource = rows;
        return rows;
    }

    private void OfferPhotoReload(bool saved, Exception error)
    {
        var confirmation = saved ? "Photos saved. " : "";
        var guidance = FileLinkException.Guidance(error) ?? "Couldn’t display all photos. Check folder access and free space.";
        PhotoMessage.Text = $"{confirmation}{guidance} Choose Reload photos.";
        ReloadPhotosAction.IsVisible = true;
    }

    private static bool IsPhotoFailure(Exception error) => error is DbException or IOException or
        UnauthorizedAccessException or NotSupportedException or ArgumentException or InvalidOperationException;
}
