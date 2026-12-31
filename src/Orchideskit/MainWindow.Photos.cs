using System.ComponentModel;
using System.Data.Common;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace Orchideskit;

public partial class MainWindow
{
    private bool _importingPhotos;
    private int _photoRequest;
    private int _pictureRequest;
    private Task _pictureLoad = Task.CompletedTask;

    internal Func<FilePickerOpenOptions, Task<string[]>>? PickPhotoPaths { get; set; }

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
            if (eventId is null && ids.Length > 0)
            {
                if (OrchidList.SelectedItem is Orchid selected && selected.Id == orchidId)
                    await RefreshPhotos(saved: true);
                else
                    ResetSidebar(orchidId);
            }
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
            ScheduleSidebar();
        }
    }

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

    private bool TryPhotoTarget(Button action, out ProfilePhotoRow? row)
    {
        // Only the two Add buttons can open a review without an existing picture.
        row = null;
        if (action == AddPhotosAction || action == PhotoAlbum.AddAction)
            return true;
        row = PhotoAlbum.Selected;
        return row is not null;
    }

    private async void OpenPhotos(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { IsEffectivelyEnabled: true, IsEffectivelyVisible: true } action ||
            _store is not { } store || OrchidList.SelectedItem is not Orchid plant ||
            !MoreAction.IsEffectivelyEnabled || !TryPhotoTarget(action, out var row))
            return;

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
            if (result.CleanupPending && _beforeScreen is not null)
                PhotoAlbum.ViewerNotice.Text = status;
        }
        catch (Exception error) when (IsPhotoFailure(error))
        {
            status = FileLinkException.Guidance(error) ??
                "Couldn’t change the photos. Check file access or reopen the profile and try again.";
            if (_beforeScreen is not null)
                PhotoAlbum.ViewerNotice.Text = status;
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
        // A shared command belongs to the photo shown before any picker or dialog opens.
        // Replacement retains the ID, so pass the original file key through to the writer too.
        var photo = row?.Photo;
        if (action == PhotoAlbum.MainAction && photo is not null)
        {
            Message.Text = "Saving main photo…";
            if (!await Task.Run(() => store.SetMainPhoto(plant.Id, photo)))
                throw new IOException("Reopen the profile to review the current photos.");
            return (true, false);
        }

        var replace = action == PhotoAlbum.ReplaceAction;
        ReviewedPhoto[] selection = [];
        if (row is null || replace)
        {
            selection = await ChoosePhotos(store, plant.Id, replace);
            if (selection.Length == 0)
                return (false, false);
        }

        Message.Text = null;
        if (row is not null && photo is not null && (replace || action == PhotoAlbum.RemoveAction))
        {
            var change = new PhotoChangeWindow { Store = store };
            var saved = await change.ShowChange(this, plant, row, photo, replace ? selection.Single() : null);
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
            if (PhotoAlbum.Selected?.Photo.Id != row.Photo.Id)
                action = _beforeScreen is null ? PhotoAlbum.BackAction : PhotoAlbum.ExitScreen;
            else if (!action.IsVisible)
                action = PhotoAlbum.EditAction;
        }
        RestorePhotoFocus(action, position, details);
    }

    private async void ReloadPhotos(object? sender, RoutedEventArgs e)
    {
        var target = PhotoAlbum.IsVisible ? PhotoAlbum.BackAction : AddPhotosAction;
        if (_beforeScreen is not null)
            target = PhotoAlbum.ExitScreen;
        target.Focus(NavigationMethod.Tab);
        await RefreshPhotos(reload: true);
        if (PhotoAlbum.IsVisible && !ViewPhotosAction.IsVisible && !ReloadPhotosAction.IsVisible)
            ReturnToProfile();
    }

    private bool CurrentAlbum(int request) => request == _photoRequest && !_closeAfterReads;

    private async Task RefreshPhotos(bool saved = false, bool reload = false)
    {
        var request = ++_photoRequest;
        ++_pictureRequest;
        // Detach the profile, viewer and tiles from the old bytes as soon as a save commits.
        ClearAlbum(keepFeedback: reload);
        if (_store is not { } store || OrchidList.SelectedItem is not Orchid plant)
            return;

        if (saved || reload)
            ResetSidebar(plant.Id);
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
                LeaveScreen();
            }
        }
        finally
        {
            CompleteRead();
        }
    }

    private void QueuePictures(bool saved)
    {
        var request = ++_pictureRequest;
        if (_store is not { } store || PhotoAlbum.Rows.ItemCount == 0 || _closeAfterReads || _recoveryDrain is not null)
            return;

        // Publish the selection synchronously. Each request waits for the active read and
        // checks its generation again before it opens any file or borrows any bitmap.
        _pendingReads++;
        _pictureLoad = LoadPictures(store, request, saved);
    }

    private bool CurrentPicture(int request) => request == _pictureRequest && !_closeAfterReads && _recoveryDrain is null;

    private IEnumerable<(ProfilePhotoRow Row, bool Thumbnail)> PicturesToLoad()
    {
        if (!PhotoAlbum.Gallery.IsVisible && PhotoAlbum.Selected is { NeedsPicture: true } selected)
            yield return (selected, false);
        if (PhotoAlbum.Main is { NeedsPicture: true } main)
            yield return (main, false);

        if (!PhotoAlbum.Gallery.IsVisible)
            yield break;
        foreach (var row in PhotoAlbum.Photos)
        {
            if (row.NeedsThumbnail)
                yield return (row, true);
        }
    }

    private async Task LoadPictures(OrchidStore store, int request, bool saved)
    {
        try
        {
            await _pictureLoad;
            if (!CurrentPicture(request))
                return;
            foreach (var (row, thumbnail) in PicturesToLoad())
            {
                await LoadPicture(store, request, row, thumbnail, saved);
                if (!CurrentPicture(request))
                    return;
            }
            if (PhotoAlbum.LoadingOriginal && PhotoAlbum.Selected is { } selected && OrchidList.SelectedItem is Orchid plant)
                await LoadOriginal(store, request, plant.Id, selected.Photo);
        }
        finally
        {
            CompleteRead();
        }
    }

    private async Task LoadOriginal(OrchidStore store, int request, long orchidId, ProfilePhoto photo)
    {
        try
        {
            var original = await Task.Run(() => ProfileAlbum.DecodeOriginal(store.ProfileOriginal(orchidId, photo)));
            if (CurrentPicture(request) && PhotoAlbum.Selected?.Photo == photo && PhotoAlbum.LoadingOriginal)
                PhotoAlbum.ShowOriginal(original);
            else
                original.Dispose();
        }
        catch (Exception error) when (IsPhotoFailure(error))
        {
            if (CurrentPicture(request))
                PhotoAlbum.OriginalFailed();
        }
    }

    private async Task LoadPicture(OrchidStore store, int request, ProfilePhotoRow row, bool thumbnail, bool saved)
    {
        var photo = row.Photo;
        try
        {
            var bytes = await Task.Run(() => store.ProfilePicture(photo, thumbnail));
            if (!CurrentPicture(request) || row.Photo != photo)
                return;
            if (thumbnail)
            {
                row.ShowThumbnail(bytes);
                return;
            }
            row.ShowPicture(bytes);
            if (photo.Main)
                MainPicture.Source = row.Picture;
        }
        catch (Exception error) when (IsPhotoFailure(error))
        {
            if (!CurrentPicture(request) || row.Photo != photo)
                return;
            if (!thumbnail)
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
