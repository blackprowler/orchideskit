using System.ComponentModel;
using System.Data.Common;
using System.Runtime.InteropServices;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace Orchideskit;

public partial class MainWindow
{
    private string? _backupProgress;
    private Action<string>? _backupStaged;
    private TaskCompletionSource? _recoveryDrain;

    internal void EnablePortableBackup(Action<string>? staged = null) => _backupStaged = staged;

    public Func<FilePickerSaveOptions, Task<string?>>? PickBackupPath { get; set; }
    public Func<Task<string?>>? PickRecoveryPath { get; set; }

    private void ShowBackupMessage(string message)
    {
        _backupProgress = message;
        if (Activity.IsVisible)
            Activity.BackupStatus.Text = message;
        Message.Text = message;
    }

    private async Task<string?> SaveAs(FilePickerSaveOptions options)
    {
        using var file = await StorageProvider.SaveFilePickerAsync(options);
        return file is null ? null : file.TryGetLocalPath() ?? throw new IOException("Choose a local file.");
    }

    private static bool IsBackupFailure(Exception error) =>
        error is DbException or IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException or ArgumentException;

    private static async Task<string?> PickPath(Func<Task<string?>> picker)
    {
        try
        {
            return await picker();
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception error) when (error is COMException or Win32Exception or Tmds.DBus.Protocol.DBusExceptionBase)
        {
            throw new IOException("Couldn’t open the file picker.", error);
        }
    }

    private async Task<(string Path, bool Overwrite, bool IncludePhotos)?> ChooseBackup()
    {
        var choice = new BackupOptionsWindow { RequestedThemeVariant = RequestedThemeVariant };
        if (await choice.ShowDialog<bool?>(this) is not { } includePhotos)
            return null;

        var options = new FilePickerSaveOptions
        {
            Title = "Back up collection",
            SuggestedFileName = $"Orchideskit-{DateTime.Today:yyyy-MM-dd}.zip",
            DefaultExtension = "zip",
            // Confirm the final path ourselves: some pickers append the extension afterwards.
            ShowOverwritePrompt = false
        };
        var path = await PickPath(() => (PickBackupPath ?? SaveAs)(options));
        if (path is null)
            return null;
        var exists = await Task.Run(() => File.Exists(path));
        if (exists && !await new ReplaceBackupWindow().Confirm(this, path))
            return null;
        return (path, exists, includePhotos);
    }

    private async void BackUpCollection(object? sender, RoutedEventArgs e)
    {
        if (_store is not { } store || !BackupAction.IsEnabled)
            return;

        BackupAction.IsEnabled = false;
        bool? photoChoice = null;
        try
        {
            if (await ChooseBackup() is not { } choice)
            {
                ShowBackupMessage("Backup cancelled.");
                return;
            }

            // Keep the explanation if Close was already requested in the picker or confirmation.
            if (_backupProgress is null)
                ShowBackupMessage("Backing up collection…");
            photoChoice = choice.IncludePhotos;
            var staged = _backupStaged;
            await Task.Run(() => store.CreatePortableBackup(choice.Path, choice.IncludePhotos, choice.Overwrite, staged: staged));
            ShowBackupMessage(choice.IncludePhotos ? "Backup saved with photos." : "Backup saved without photos.");
        }
        catch (Exception ex) when (IsBackupFailure(ex))
        {
            var message = photoChoice switch
            {
                true => "Couldn’t back up. Check the original photos, folder access and free space, then try again.",
                false => "Couldn’t back up. Check folder access and free space, then try again.",
                null => "Couldn’t back up the collection. Choose another file or check folder access."
            };
            ShowBackupMessage(FileLinkException.Guidance(ex) ?? message);
        }
        finally
        {
            _backupProgress = null;
            BackupAction.IsEnabled = true;
            if (MoreAction.IsEffectivelyVisible)
                MoreAction.Focus(NavigationMethod.Tab);
        }
    }

    private async Task<string?> OpenBackup()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Recover collection from backup",
            AllowMultiple = false
        });
        using var file = files.SingleOrDefault();
        return file is null ? null : file.TryGetLocalPath() ?? throw new IOException("Choose a local file.");
    }

    private Task DrainForRecovery()
    {
        // The workspace is disabled. Stop queued pictures and let every active
        // reader release its files before recovery can replace the collection.
        _recoveryDrain = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        ResetSidebar();
        return _pendingReads == 0 ? Task.CompletedTask : _recoveryDrain.Task;
    }

    private async void RecoverCollection(object? sender, RoutedEventArgs e)
    {
        if ((_store is null && _damagedPath is null) || !MoreAction.IsEffectivelyEnabled)
            return;

        Workspace.IsEnabled = false;
        try
        {
            var path = await PickPath(PickRecoveryPath ?? OpenBackup);
            if (path is null)
            {
                Message.Text = "Recovery cancelled.";
                return;
            }

            var damaged = _damagedPath;
            var store = _store;
            RecoveryPlan? review = null;
            if (damaged is not null || _orchids.Count != 0)
            {
                Message.Text = "Checking backup…";
                review = await Task.Run(() => OrchidStore.InspectRecovery(path, store, damaged));
                if (!await new ReplaceBackupWindow().ConfirmRecovery(this, review, damaged is not null))
                {
                    Message.Text = "Recovery cancelled.";
                    return;
                }
            }

            Message.Text = "Recovering collection…";
            await DrainForRecovery();
            if (damaged is not null)
            {
                var preserved = await Task.Run(() => OrchidStore.RecoverDamaged(damaged, review!));
                _damagedPath = null;
                await OpenCollection(damaged);
                await new ReplaceBackupWindow().ShowSafetyCopy(this, preserved, repair: true);
                return;
            }

            var (plants, safety) = await Task.Run(() => review is null ? store!.Recover(path) : store!.RecoverReviewed(review));
            ShowRecoveredCollection(plants);
            if (safety is not null)
                await new ReplaceBackupWindow().ShowSafetyCopy(this, safety, repair: review?.Missing is not null);
        }
        catch (Exception ex) when (IsBackupFailure(ex))
        {
            Message.Text = FileLinkException.Guidance(ex) ?? "Couldn’t recover. Review the backup, check access and space, then try again.";
        }
        finally
        {
            if (_recoveryDrain is not null)
            {
                _recoveryDrain = null;
                // A failed swap keeps the old selection and may have interrupted a preview.
                QueuePictures(saved: false);
                QueueEventPictures();
            }
            Workspace.IsEnabled = true;
            MoreAction.Focus(NavigationMethod.Tab);
        }
    }

    private void ShowRecoveredCollection(IReadOnlyList<Orchid> plants)
    {
        CloseActivity();
        OrchidList.SelectedItem = null;
        _orchids.Clear();
        _orchids.AddRange(plants);
        EndSelection();
        UpdateCollectionActions();
        DiscardAddDraft();
        ClearTextAndUndoHistory(SearchInput);
        RefreshResults();
        Message.Text = "Collection recovered.";
    }
}
