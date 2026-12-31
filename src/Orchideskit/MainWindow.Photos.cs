using System.ComponentModel;
using System.Data.Common;
using System.Runtime.InteropServices;
using Avalonia;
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

    private async Task<ReviewedPhoto[]> ChoosePhotos(OrchidStore store, long orchidId, bool replace)
    {
        Message.Text = "Choosing photos…";
        var options = new FilePickerOpenOptions
        {
            Title = replace ? "Replace profile photo" : "Add profile photos",
            AllowMultiple = !replace,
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

        if (replace && paths.Length != 1)
            throw new IOException("Choose one replacement photo.");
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
        // Hold the opening orchid, any Add draft and the collection lease through dismissal.
        Workspace.IsEnabled = false;
        try
        {
            var result = await RunPhotoCommand(store, plant, row, action);
            if (!result.Saved)
                return;

            status = result.CleanupPending
                ? "Photo change saved. Private files may remain. Reopen the collection to retry cleanup."
                : $"Photos saved for orchid #{plant.Id}.";
            Message.Text = status;
            await RefreshPhotos(saved: true);
        }
        catch (Exception error) when (IsPhotoFailure(error))
        {
            status = FileLinkException.Guidance(error) ??
                "Couldn’t change the photos. Check file access or reopen the profile and try again.";
        }
        finally
        {
            Message.Text = status;
            Workspace.IsEnabled = true;
            if (OrchidList.SelectedItem is Orchid current && current.Id == plant.Id)
                FinishPhotoCommand(action, row, position, detailsPosition);
        }
    }

    private async Task<(bool Saved, bool CleanupPending)> RunPhotoCommand(OrchidStore store, Orchid plant,
        ProfilePhotoRow? row, Button action)
    {
        if (row is not null && action == row.MainAction)
        {
            var photo = row.Photo;
            Message.Text = "Saving main photo…";
            if (!await Task.Run(() => store.SetMainPhoto(plant.Id, photo)))
                throw new IOException("Reopen the profile to review the current photos.");
            return (true, false);
        }

        var replace = action == row?.ReplaceAction;
        ReviewedPhoto[] selection = [];
        if (row is null || replace)
        {
            selection = await ChoosePhotos(store, plant.Id, replace);
            if (selection.Length == 0)
                return (false, false);
        }

        Message.Text = null;
        if (row is not null && (replace || action == row.RemoveAction))
        {
            var change = new PhotoChangeWindow { Store = store };
            var saved = await change.ShowChange(this, plant, row, replace ? selection.Single() : null);
            return (saved, change.CleanupPending);
        }

        var review = new ProfilePhotoWindow(plant, row, selection)
        {
            Store = store,
            RequestedThemeVariant = RequestedThemeVariant
        };
        return (await review.ShowReview(this), false);
    }

    private void FinishPhotoCommand(Button action, ProfilePhotoRow? row, Vector position, Vector details)
    {
        if (PhotoAlbum.IsVisible && !ViewPhotosAction.IsVisible && !ReloadPhotosAction.IsVisible)
        {
            ReturnToProfile();
            return;
        }
        if (row is not null)
        {
            if (!PhotoAlbum.Rows.Items.Contains(row))
                action = PhotoAlbum.BackAction;
            else if (!action.IsVisible)
                action = row.EditAction;
        }
        RestorePhotoFocus(action, position, details);
    }

    private async void ReloadPhotos(object? sender, RoutedEventArgs e)
    {
        var target = PhotoAlbum.IsVisible ? PhotoAlbum.BackAction : AddPhotosAction;
        target.Focus(NavigationMethod.Tab);
        await RefreshPhotos();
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

            ShowAlbum(photos);
            QueuePictures(saved);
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

    private void QueuePictures(bool saved)
    {
        if (_store is not { } store || PhotoAlbum.Rows.ItemCount == 0)
            return;
        // Publish the rows first. Browsing and editing stay available while the one active
        // read drains. Recheck the selection before starting any queued work.
        _pendingReads++;
        _thumbnailLoad = LoadPictures(store, _photoRequest, saved);
    }

    private async Task LoadPictures(OrchidStore store, int request, bool saved)
    {
        try
        {
            await _thumbnailLoad;
            if (!CurrentAlbum(request))
                return;

            var rows = PhotoAlbum.Rows.Items.OfType<ProfilePhotoRow>().OrderByDescending(row => row.Photo.Main);
            foreach (var row in rows)
            {
                if (!CurrentAlbum(request) || (!row.Photo.Main && !PhotoAlbum.IsVisible))
                    return;
                if (row.NeedsPicture)
                    await LoadPicture(store, request, row, saved);
            }
        }
        finally
        {
            CompleteRead();
        }
    }

    private async Task LoadPicture(OrchidStore store, int request, ProfilePhotoRow row, bool saved)
    {
        var photo = row.Photo;
        try
        {
            var bytes = await Task.Run(() => store.ProfilePicture(photo));
            if (!CurrentAlbum(request) || row.Photo != photo)
                return;
            if (photo.Main)
                MainPicture.Source = null;
            row.ShowPicture(bytes);
            if (photo.Main)
                MainPicture.Source = row.Picture.Source;
        }
        catch (Exception error) when (IsPhotoFailure(error))
        {
            if (!CurrentAlbum(request) || row.Photo != photo)
                return;
            row.ClearPicture(failed: true);
            OfferPhotoReload(saved, error);
        }
    }

    private void OfferPhotoReload(bool saved, Exception error)
    {
        var confirmation = saved ? "Photos saved. " : "";
        var guidance = FileLinkException.Guidance(error) ?? "Couldn’t display all photos. Check folder access and free space.";
        PhotoFeedback($"{confirmation}{guidance} Choose Reload photos.");
    }

    private static bool IsPhotoFailure(Exception error) => error is DbException or IOException or
        UnauthorizedAccessException or NotSupportedException or ArgumentException or InvalidOperationException;
}
