using System.Data.Common;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace Orchideskit;

public partial class MainWindow
{
    private string? _backupProgress;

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
        error is DbException or IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException;

    private async void BackUpCollection(object? sender, RoutedEventArgs e)
    {
        if (_store is null || !BackupAction.IsEnabled)
            return;

        BackupAction.IsEnabled = false;
        try
        {
            var path = await (PickBackupPath ?? SaveAs)(new FilePickerSaveOptions
            {
                Title = "Back up collection",
                SuggestedFileName = $"Orchideskit-{DateTime.Today:yyyy-MM-dd}.db",
                DefaultExtension = "db",
                // Confirm the final path ourselves: some pickers append the extension afterwards.
                ShowOverwritePrompt = false
            });
            var exists = path is not null && await Task.Run(() => File.Exists(path));
            if (path is null || (exists && !await new ReplaceBackupWindow().Confirm(this, path)))
            {
                ShowBackupMessage("Backup cancelled.");
                return;
            }

            // Keep the explanation if Close was already requested in the picker or confirmation.
            if (_backupProgress is null)
                ShowBackupMessage("Backing up collection…");
            await Task.Run(() => _store.Backup(path, overwrite: exists));
            ShowBackupMessage("Backup saved.");
        }
        catch (Exception ex) when (IsBackupFailure(ex))
        {
            ShowBackupMessage(FileLinkException.Guidance(ex) ??
                "Couldn’t back up the collection. Choose another file or check folder access.");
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

    private async void RecoverCollection(object? sender, RoutedEventArgs e)
    {
        if ((_store is null && _damagedPath is null) || !MoreAction.IsEffectivelyEnabled)
            return;

        Workspace.IsEnabled = false;
        try
        {
            var path = await (PickRecoveryPath ?? OpenBackup)();
            var replace = _damagedPath is not null || _orchids.Count != 0;
            if (path is null || (replace && !await new ReplaceBackupWindow().ConfirmRecovery(this, path, _damagedPath is not null)))
            {
                Message.Text = "Recovery cancelled.";
                return;
            }

            Message.Text = "Recovering collection…";
            if (_damagedPath is { } damaged)
            {
                var preserved = await Task.Run(() => OrchidStore.RecoverDamaged(damaged, path));
                _damagedPath = null;
                await OpenCollection(damaged);
                await new ReplaceBackupWindow().ShowSafetyCopy(this, preserved, damaged: true);
                return;
            }
            var (plants, safety) = await Task.Run(() => _store!.Recover(path, replace));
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
            if (safety is not null)
                await new ReplaceBackupWindow().ShowSafetyCopy(this, safety);
        }
        catch (Exception ex) when (IsBackupFailure(ex))
        {
            Message.Text = FileLinkException.Guidance(ex) ?? "Couldn’t recover. Check the file and folder access.";
        }
        finally
        {
            Workspace.IsEnabled = true;
            MoreAction.Focus(NavigationMethod.Tab);
        }
    }
}
