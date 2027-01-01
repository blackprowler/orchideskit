using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    // The destination chooser may be a second page of the manager or its own modal.
    private Window CorrectionStep => PhotoDialog.OwnedWindows.SingleOrDefault() ?? PhotoDialog;

    private async Task<Window> WaitForCorrectionStepAsync(string command)
    {
        await WaitUntilAsync(() => CorrectionStep.IsLoaded && PhotoButtons(CorrectionStep, command).Any());
        var dialog = CorrectionStep;
        dialog.UpdateLayout();
        Assert.True(dialog.IsKeyboardFocusWithin);
        Assert.True(HoldsCollectionLease);
        Assert.Equal(Window.ActualThemeVariant, dialog.ActualThemeVariant);
        Assert.True(dialog.Bounds.Width <= Window.Bounds.Width && dialog.Bounds.Height <= Window.Bounds.Height);
        AssertInsideDialog(dialog, VisibleButton(dialog, command));
        AssertInsideDialog(dialog, VisibleButton(dialog, "Cancel"));
        return dialog;
    }

    internal async Task ChooseMoveDestinationAsync(HistoryEntry source, HistoryEntry destination, bool keyboard)
    {
        var choices = TimelineEntries.Where(entry => entry.EventId.HasValue && entry.EventId != source.EventId)
            .ToArray();
        UsePhotoControl(PhotoDialog, VisibleButton(PhotoDialog, MovePicture), keyboard);
        var dialog = await WaitForCorrectionStepAsync("Move");
        var list = CorrectionList(dialog);
        Assert.Equal(choices.Length, list.ItemCount);
        for (var index = 0; index < choices.Length; index++)
        {
            SelectCorrectionRow(dialog, list, index, keyboard);
            var item = SelectedCorrectionRow(list);
            var expected = choices[index];
            var visible = string.Join(" ", VisibleText(item));
            var name = AccessibleName(item);
            var help = ControlAutomationPeer.CreatePeerForElement(item).GetHelpText();
            AssertEventNumber(visible, expected);
            AssertEventNumber(name, expected);
            AssertDestinationDetails(visible, expected);
            AssertDestinationDetails($"{name} {help}", expected);
        }
        SelectCorrectionRow(dialog, list, Array.IndexOf(choices, destination), keyboard);
        Assert.True(VisibleButton(dialog, "Move").IsEffectivelyEnabled);
    }

    private static void AssertDestinationDetails(string text, HistoryEntry entry)
    {
        Assert.Contains(entry.Kind, text, StringComparison.Ordinal);
        Assert.Contains(entry.DateText, text, StringComparison.Ordinal);
        if (entry.Note.Length > 0)
            Assert.Contains(entry.Note, text, StringComparison.Ordinal);
    }

    private async Task StartEventReplacementAsync(Task<string[]> selection, bool keyboard)
    {
        var requests = EventPhotoPickerRequests;
        _eventSelection = selection;
        UsePhotoControl(PhotoDialog, VisibleButton(PhotoDialog, ReplacePicture), keyboard);
        await WaitUntilAsync(() => EventPhotoPickerRequests > requests);
        var request = Assert.Single(_eventPhotoRequests.Skip(requests));
        Assert.False(request.AllowMultiple);
        Assert.Equal("Replace event photo", request.Title);
    }

    internal async Task CancelEventReplacementPickerAsync(long id)
    {
        await StartEventReplacementAsync(Task.FromResult(Array.Empty<string>()), keyboard: true);
        await AssertBackInManagerAsync("Replace", id);
    }

    internal async Task ReviewEventReplacementAsync(long id, string path, bool keyboard = false, bool duplicate = false)
    {
        await StartEventReplacementAsync(Task.FromResult(new[] { path }), keyboard);
        var dialog = await WaitForCorrectionStepAsync("Replace");
        AssertEventConfirmation(dialog, id);
        var text = string.Join(" ", VisibleText(dialog));
        Assert.Contains(Path.GetFileName(path), text, StringComparison.Ordinal);
        Assert.Contains("caption", text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("crop", text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("rotation", text, StringComparison.OrdinalIgnoreCase);
        var repeated = text.Contains("already", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("duplicate", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("repeat", StringComparison.OrdinalIgnoreCase);
        Assert.Equal(duplicate, repeated);
        Assert.Single(EventPictures(dialog));
    }

    internal async Task ReviewEventRemovalAsync(long id, bool keyboard = false)
    {
        UsePhotoControl(PhotoDialog, VisibleButton(PhotoDialog, RemovePicture), keyboard);
        var dialog = await WaitForCorrectionStepAsync("Remove");
        AssertEventConfirmation(dialog, id);
        var message = string.Join(" ", VisibleText(dialog));
        Assert.Matches("(?i)(permanent|can.t undo|cannot undo|can.t be undone|cannot be undone)", message);
        Assert.Matches("(?i)(source|original file|selected file|file on|download)", message);
        var remove = VisibleButton(dialog, "Remove");
        Assert.False(remove.IsDefault);
        await WaitUntilAsync(() => remove.IsEffectivelyEnabled);
        dialog.UpdateLayout();
        Assert.Single(EventPictures(dialog));
        Assert.True(VisibleButton(dialog, "Cancel").IsFocused);
    }

    private void AssertEventConfirmation(Window dialog, long id)
    {
        AssertPlantLabel(dialog, Require(SelectedOrchid));
        var text = string.Join(" ", VisibleText(dialog));
        Assert.Matches($@"(?i)\bphoto\s*#{id}\b", text);
        Assert.Contains("event", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("profile photos", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("main photo", text, StringComparison.OrdinalIgnoreCase);
        Assert.True(VisibleButton(dialog, "Cancel").IsFocused);
        AssertNoPhotoDateField(dialog);
    }

    private static void CancelCorrection(Window dialog, bool keyboard)
    {
        if (keyboard)
        {
            // Escape can return from Move in place or dispose a modal during key-down.
            var owner = dialog.Owner as Window;
            dialog.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            if (dialog.IsVisible)
                dialog.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            else if (owner is { IsVisible: true })
                owner.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        }
        else
            UsePhotoControl(dialog, VisibleButton(dialog, "Cancel"), keyboard: false);
    }

    internal async Task CancelEventCorrectionAsync(string command, long id, bool keyboard)
    {
        CancelCorrection(CorrectionStep, keyboard);
        await AssertBackInManagerAsync(command, id);
    }

    private async Task AssertBackInManagerAsync(string command, long id)
    {
        var action = command + " photo";
        await WaitUntilAsync(() => PhotoDialog.OwnedWindows.Count == 0 &&
            PhotoButtons(PhotoDialog, action).Any(button => button.IsFocused && button.IsEffectivelyEnabled));
        var manager = PhotoDialog;
        manager.UpdateLayout();
        AssertInsideDialog(manager, VisibleButton(manager, action));
        var row = SelectedCorrectionRow(CorrectionList(manager));
        AssertManagedIdentity(row, id);
        AssertFullyVisible(row, Require(row.FindAncestorOfType<ScrollViewer>()));
    }

    internal async Task SaveEventCorrectionAsync(string command, bool keyboard = false, bool holdWrite = false)
    {
        var dialog = CorrectionStep;
        var save = VisibleButton(dialog, command);
        if (holdWrite)
        {
            await HoldPreviewPublicationAsync(() =>
            {
                UsePhotoControl(dialog, save, keyboard);
                Assert.False(save.IsEffectivelyEnabled);
                Assert.False(VisibleButton(dialog, "Cancel").IsEffectivelyEnabled);
                Click(dialog, save);
                Press(dialog, PhysicalKey.Enter);
                dialog.Close();
                Assert.True(dialog.IsVisible);
                AssertPhotoCloseProtected();
                Assert.True(PhotoDialog.IsVisible);
                return Task.CompletedTask;
            });
        }
        else
            UsePhotoControl(dialog, save, keyboard);
        await FinishPictureChangeAsync();
        await WaitForTimelineLoadedAsync();
    }

    internal async Task AssertEventCorrectionAsync(HistoryEntry source, int remaining, string result,
        HistoryEntry? destination = null)
    {
        await AssertEventPicturesAsync(source, remaining);
        AssertHistoryFocus(source, remaining == 0 ? "Add photos" : ManagePictures);
        if (remaining == 0)
            AssertNoPhotoManager(source);
        var notice = Assert.Single(VisibleAnnouncements(), text =>
            text.Contains(result, StringComparison.OrdinalIgnoreCase) && text.Contains("photo", StringComparison.OrdinalIgnoreCase));
        if (destination is not null)
            AssertEventNumber(notice, destination);
    }

    internal async Task RejectEventCorrectionAsync(string command, string guidance)
    {
        var dialog = CorrectionStep;
        var before = VisibleText(dialog);
        var save = VisibleButton(dialog, command);
        UsePhotoControl(dialog, save, keyboard: true);
        await WaitUntilAsync(() => !dialog.IsVisible || VisibleButton(dialog, "Cancel").IsEffectivelyEnabled);
        Assert.True(dialog.IsVisible);
        dialog.UpdateLayout();
        var notice = Assert.Single(VisibleText(dialog).Except(before), text => guidance == "stale"
            ? text.Contains("reload", StringComparison.OrdinalIgnoreCase) ||
              text.Contains("reopen", StringComparison.OrdinalIgnoreCase) ||
              text.Contains("refresh", StringComparison.OrdinalIgnoreCase)
            : text.Contains(guidance, StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain("SQLite", notice, StringComparison.OrdinalIgnoreCase);
        var label = VisibleLabel(dialog, notice);
        AssertInsideDialog(dialog, label);
        var peer = ControlAutomationPeer.CreatePeerForElement(label);
        Assert.Equal(notice, peer.GetName());
        Assert.NotEqual(AutomationLiveSetting.Off, peer.GetLiveSetting());
        Assert.Equal(guidance == "try again", save.IsEffectivelyEnabled);
    }
}
