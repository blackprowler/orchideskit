using System.Reflection;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    internal async Task ReviewPhotoRemovalAsync(long id, bool keyboard = false)
    {
        var plant = Require(SelectedOrchid);
        SelectDiaryPhoto(id, keyboard);
        var picture = await SelectedPreviewAsync();
        UsePhotoControl(Window, PhotoCommand(id, RemovePicture), keyboard);
        await WaitForPhotoDialogAsync(plant);
        var dialog = PhotoDialog;
        var cancel = VisibleButton(dialog, "Cancel");
        var remove = VisibleButton(dialog, "Remove");
        Assert.True(cancel.IsFocused);
        Assert.False(remove.IsDefault);
        AssertInsideDialog(dialog, cancel);
        AssertInsideDialog(dialog, remove);
        var message = string.Join(" ", VisibleText(dialog));
        Assert.Contains($"#{id}", message, StringComparison.Ordinal);
        Assert.Matches("(?i)(cannot|can’t|can't|won’t|no |unable).*(undo|undone)|permanent", message);
        Assert.Matches("(?i)(source|original file|selected file|file on|download|file you)", message);
        var preview = Assert.Single(dialog.GetVisualDescendants().OfType<Image>(),
            image => image.IsEffectivelyVisible && image.Source is not null);
        Assert.Same(picture.Source, preview.Source);
    }

    internal async Task ReviewReplacementAsync(long id, string source, bool keyboard = false)
    {
        var plant = Require(SelectedOrchid);
        SelectDiaryPhoto(id, keyboard);
        var requests = new List<FilePickerOpenOptions>();
        Func<FilePickerOpenOptions, Task<string[]>> pick = options =>
        {
            requests.Add(options);
            return Task.FromResult(new[] { source });
        };
        // Use the same native picker boundary as Add photos, with a single selection.
        var property = typeof(MainWindow).GetProperty("PickPhotoPaths",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        Require(property).SetValue(Window, pick);
        UsePhotoControl(Window, PhotoCommand(id, ReplacePicture), keyboard);
        await WaitForPhotoDialogAsync(plant);
        Assert.False(Assert.Single(requests).AllowMultiple);
        Assert.Contains(VisibleText(PhotoDialog), text => text.Contains($"#{id}", StringComparison.Ordinal));
        Assert.Contains(Path.GetFileName(source), VisibleText(PhotoDialog));
        Assert.Contains(PhotoDialog.GetVisualDescendants().OfType<Image>(),
            image => image.IsEffectivelyVisible && image.Source is not null);
    }

    internal void AssertDuplicateReplacementWarning()
    {
        Assert.Contains(VisibleText(PhotoDialog), text =>
            text.Contains("already", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("duplicate", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("repeat", StringComparison.OrdinalIgnoreCase));
        Assert.True(VisibleButton(PhotoDialog, "Cancel").IsEffectivelyEnabled);
    }

    private Button ConfirmPictureChange(bool replace) => replace
        ? Assert.Single(PhotoDialog.GetVisualDescendants().OfType<Button>(), action =>
            action.IsEffectivelyVisible && action.Content is "Replace" or "Replace photo" or "Save changes")
        : VisibleButton(PhotoDialog, "Remove");

    internal async Task CancelPictureChangeAsync(long id, bool replace, bool keyboard = false)
    {
        if (keyboard)
        {
            PhotoDialog.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        }
        else
            UsePhotoControl(PhotoDialog, VisibleButton(PhotoDialog, "Cancel"), keyboard: false);
        await FinishPictureChangeAsync();
        var opener = PhotoCommand(id, replace ? ReplacePicture : RemovePicture);
        Assert.True(opener.IsFocused);
        AssertInWindow(opener);
    }

    private async Task FinishPictureChangeAsync()
    {
        await WaitUntilAsync(() => Window.OwnedWindows.Count == 0 && IsMoreEnabled);
        await Task.Yield();
        Window.UpdateLayout();
        Assert.True(Window.IsVisible);
        Assert.True(HoldsCollectionLease);
    }

    internal async Task SavePictureChangeAsync(bool replace, bool keyboard = false)
    {
        var id = SelectedPhotoId;
        var count = DiaryDates.ItemCount;
        UsePhotoControl(PhotoDialog, ConfirmPictureChange(replace), keyboard);
        await FinishPictureChangeAsync();
        if (replace)
            Assert.True(PhotoCommand(id, ReplacePicture).IsFocused);
        else if (count > 1)
            Assert.True(VisibleButton(Window, BackToProfile).IsFocused);
        else
        {
            Assert.Empty(PhotoButtons(Window, BackToProfile));
            Assert.True(AddPhotos.IsFocused);
            AssertFullyVisible(AddPhotos, ProfileViewer);
        }
    }

    internal async Task RejectPictureChangeAsync(bool replace, bool changedSource = false, bool keyboard = false)
    {
        var dialog = PhotoDialog;
        var save = ConfirmPictureChange(replace);
        var before = VisibleText(dialog);
        UsePhotoControl(dialog, save, keyboard);
        await WaitUntilAsync(() => !dialog.IsVisible || VisibleButton(dialog, "Cancel").IsEffectivelyEnabled);
        Assert.True(dialog.IsVisible);
        dialog.UpdateLayout();
        var feedback = Assert.Single(VisibleText(dialog).Except(before), text =>
            text.Contains(changedSource ? "changed" : "try again", StringComparison.OrdinalIgnoreCase));
        var label = VisibleLabel(dialog, feedback);
        AssertInsideDialog(dialog, label);
        var peer = ControlAutomationPeer.CreatePeerForElement(label);
        Assert.Equal(feedback, peer.GetName());
        Assert.NotEqual(AutomationLiveSetting.Off, peer.GetLiveSetting());
        Assert.DoesNotContain("SQLite", feedback, StringComparison.OrdinalIgnoreCase);
        if (changedSource)
            Assert.Contains("choose", feedback, StringComparison.OrdinalIgnoreCase);
        else
            Assert.True(save.IsEffectivelyEnabled);
    }

    internal async Task RejectMainChoiceAsync(long id)
    {
        SelectDiaryPhoto(id, keyboard: false);
        var before = VisibleAnnouncements();
        UsePhotoControl(Window, PhotoCommand(id, ChooseMain), keyboard: false);
        await WaitUntilAsync(() => IsMoreEnabled && VisibleAnnouncements().Except(before).Any(message =>
            message.Contains("try again", StringComparison.OrdinalIgnoreCase)));
        Assert.True(PhotoCommand(id, ChooseMain).IsEffectivelyEnabled);
    }

    internal async Task RejectStalePhotoAsync(long id, string action)
    {
        var scope = action == ChooseMain ? Window : PhotoDialog;
        var before = VisibleText(scope);
        var button = action == ChooseMain ? PhotoCommand(id, ChooseMain) : ConfirmPictureChange(action == ReplacePicture);
        UsePhotoControl(scope, button, keyboard: false);
        await WaitUntilAsync(() => !scope.IsVisible || VisibleText(scope).Except(before).Any(IsStaleNotice));
        if (scope.IsVisible)
            Assert.Contains(VisibleText(scope).Except(before), IsStaleNotice);
        else
            Assert.Contains(VisibleAnnouncements(), IsStaleNotice);
        if (Window.OwnedWindows.Count > 0)
        {
            UsePhotoControl(PhotoDialog, VisibleButton(PhotoDialog, "Cancel"), keyboard: false);
            await FinishPictureChangeAsync();
        }

        static bool IsStaleNotice(string text) => text.Contains("reload", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("reopen", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("refresh", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("try again", StringComparison.OrdinalIgnoreCase);
    }

    // Let SQLite take the writer reservation and change the row, but pin the rollback
    // journal at COMMIT. Save the real files to reproduce either side of the interruption.
    internal async Task<(string Path, byte[] Bytes)[]> CapturePictureChangeAsync(bool replace,
        Action<string>? afterStaging = null, Action? beforeCommit = null)
    {
        var root = DatabasePath + ".files";
        var previous = Files(root);
        var expected = Files(OriginalsFor(DatabasePath)).Length + (replace ? 1 : 0);
        using var reader = Connection(DatabasePath);
        await reader.OpenAsync();
        using var transaction = reader.BeginTransaction(deferred: true);
        using var command = reader.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT count(*) FROM photos;";
        await command.ExecuteScalarAsync();
        var dialog = PhotoDialog;
        var save = ConfirmPictureChange(replace);
        try
        {
            UsePhotoControl(dialog, save, keyboard: true);
            Assert.False(save.IsEffectivelyEnabled);
            Assert.False(VisibleButton(dialog, "Cancel").IsEffectivelyEnabled);
            Click(dialog, save);
            Press(dialog, PhysicalKey.Enter);
            AssertPhotoCloseProtected();
            (string Path, byte[] Bytes)[]? snapshot = null;
            await WaitUntilAsync(() =>
            {
                if (!File.Exists(DatabasePath + "-journal") || Files(Path.Combine(root, "Staging")).Length == 0 ||
                    Files(OriginalsFor(DatabasePath)).Length != expected)
                    return false;
                snapshot = CaptureStagedFiles(root);
                return snapshot is not null;
            });
            Assert.True(dialog.IsVisible);
            Assert.True(HoldsCollectionLease);
            Assert.All(previous, file => Assert.True(File.Exists(file)));
            afterStaging?.Invoke(Assert.Single(Files(OriginalsFor(DatabasePath)).Except(previous)));
            beforeCommit?.Invoke();
            return Require(snapshot);
        }
        finally
        {
            await transaction.RollbackAsync();
            await FinishPictureChangeAsync();
        }
    }

    internal void AssertPhotoCleanupWarning()
    {
        Assert.Empty(Window.OwnedWindows);
        var warning = Assert.Single(VisibleAnnouncements(), notice =>
            notice.Contains("saved", StringComparison.OrdinalIgnoreCase));
        Assert.Matches("(?i)(files?|copies|copy|original|preview)", warning);
        Assert.Matches("(?i)(remain|still|left|couldn.t|could not|unable|may be)", warning);
    }

    private static (string Path, byte[] Bytes)[]? CaptureStagedFiles(string root)
    {
        try
        {
            return Files(root).Select(file => (file, File.ReadAllBytes(file))).ToArray();
        }
        catch (IOException)
        {
            // WriteNew opens the operation record exclusively until its contents are durable.
            return null;
        }
    }

    internal async Task ReloadAfterPictureChangeAsync(Action restoreAccess)
    {
        await WaitUntilAsync(() => PhotoButtons(Window, "Reload photos").Any());
        var reload = VisibleButton(Window, "Reload photos");
        Assert.Contains(VisibleText(Window), notice => notice.Contains("saved", StringComparison.OrdinalIgnoreCase));
        Assert.Empty(Window.OwnedWindows);
        restoreAccess();
        UsePhotoControl(Window, reload, keyboard: true);
        await WaitUntilAsync(() => !PhotoButtons(Window, "Reload photos").Any());
    }
}
