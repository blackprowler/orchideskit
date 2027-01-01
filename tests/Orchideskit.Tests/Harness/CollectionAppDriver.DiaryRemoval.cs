using Avalonia.Controls;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    internal async Task ReviewDiaryEventRemovalAsync(long id, bool keyboard)
    {
        var plant = Require(SelectedOrchid);
        var remove = DiaryButton(RemovePicture);
        UsePhotoControl(Window, remove, keyboard);
        await WaitForPhotoDialogAsync(plant);
        var dialog = PhotoDialog;
        AssertEventConfirmation(dialog, id);
        var confirm = VisibleButton(dialog, "Remove");
        Assert.False(confirm.IsDefault);
        Assert.Matches("(?i)(permanent|can.t undo|cannot undo|can.t be undone|cannot be undone)",
            string.Join(" ", VisibleText(dialog)));
        await WaitUntilAsync(() => confirm.IsEffectivelyEnabled);
        dialog.UpdateLayout();
        Assert.Single(EventPictures(dialog));
        Assert.True(VisibleButton(dialog, "Cancel").IsFocused);
    }

    internal async Task CancelDiaryEventRemovalAsync(bool keyboard)
    {
        CancelCorrection(PhotoDialog, keyboard);
        await FinishPictureChangeAsync();
        var action = DiaryButton(RemovePicture);
        Assert.True(action.IsFocused);
        AssertFullyVisible(action, ProfileViewer);
    }

    internal async Task RemoveBeforeFailedDiaryRefreshAsync()
    {
        // As in SaveEventBeforeHistoryRefreshAsync, interrupt the metadata read
        // after commit, independently of any retained thumbnails or previews.
        var offline = DatabasePath + ".offline";
        var dialog = PhotoDialog;
        void Interrupt(object? sender, WindowClosingEventArgs args)
        {
            File.Move(DatabasePath, offline);
            Directory.CreateDirectory(DatabasePath);
        }
        dialog.Closing += Interrupt;
        try
        {
            await SaveEventCorrectionAsync("Remove");
            await WaitUntilAsync(() => DiaryButtons("Reload").Any());
        }
        finally
        {
            dialog.Closing -= Interrupt;
            if (File.Exists(offline))
            {
                if (Directory.Exists(DatabasePath))
                    Directory.Delete(DatabasePath);
                File.Move(offline, DatabasePath);
            }
        }
    }

    internal async Task ReloadDiaryPicturesAsync()
    {
        Window.UpdateLayout();
        var reload = DiaryButton("Reload");
        Assert.True(reload.IsEffectivelyEnabled);
        Assert.Contains(VisibleAnnouncements(), notice =>
            notice.Contains("reload", StringComparison.OrdinalIgnoreCase));
        UsePhotoControl(Window, reload, keyboard: true);
        await WaitUntilAsync(() => !DiaryButtons("Reload").Any());
    }
}
