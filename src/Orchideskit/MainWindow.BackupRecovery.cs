using System.Data.Common;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace Orchideskit;

public partial class MainWindow
{
    private string? _backupProgress;
    private bool _portableBackup;
    private Action<string>? _backupStaged;

    // Keep the normal picker on .db until recovery can read portable backups.
    internal void EnablePortableBackup(Action<string>? staged = null)
    {
        _portableBackup = true;
        _backupStaged = staged;
    }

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

    private async Task<(string Path, bool Overwrite, bool? IncludePhotos)?> ChooseBackup()
    {
        bool? includePhotos = null;
        if (_portableBackup)
        {
            var choice = new BackupOptionsWindow { RequestedThemeVariant = RequestedThemeVariant };
            includePhotos = await choice.ShowDialog<bool?>(this);
            if (includePhotos is null)
                return null;
        }

        var extension = _portableBackup ? "zip" : "db";
        var path = await (PickBackupPath ?? SaveAs)(new FilePickerSaveOptions
        {
            Title = "Back up collection",
            SuggestedFileName = $"Orchideskit-{DateTime.Today:yyyy-MM-dd}.{extension}",
            DefaultExtension = extension,
            // Confirm the final path ourselves: some pickers append the extension afterwards.
            ShowOverwritePrompt = false
        });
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
            if (photoChoice is { } includePhotos)
            {
                var staged = _backupStaged;
                await Task.Run(() => store.CreatePortableBackup(choice.Path, includePhotos, choice.Overwrite, staged: staged));
                ShowBackupMessage(includePhotos ? "Backup saved with photos." : "Backup saved without photos.");
            }
            else
            {
                await Task.Run(() => store.Backup(choice.Path, choice.Overwrite));
                ShowBackupMessage("Backup saved.");
            }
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
