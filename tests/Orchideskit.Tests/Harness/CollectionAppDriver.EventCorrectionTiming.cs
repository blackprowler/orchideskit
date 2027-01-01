using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    internal async Task HoldEventReplacementPickerAsync(long id)
    {
        var picker = new TaskCompletionSource<string[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var manager = PhotoDialog;
        var button = VisibleButton(manager, ReplacePicture);
        try
        {
            await StartEventReplacementAsync(picker.Task, keyboard: true);
            Assert.False(button.IsEffectivelyEnabled);
            Click(manager, button);
            Assert.Equal(1, EventPhotoPickerRequests);
            manager.Close();
            Assert.True(manager.IsVisible);
            AssertPhotoCloseProtected();
        }
        finally
        {
            picker.TrySetResult([]);
        }
        await AssertBackInManagerAsync("Replace", id);
    }

    internal async Task AssertRemovalNeedsImageAsync(long id, bool failed)
    {
        var manager = PhotoDialog;
        var row = SelectedCorrectionRow(CorrectionList(manager));
        AssertManagedIdentity(row, id);
        Assert.Empty(EventPictures(row));
        var remove = VisibleButton(manager, RemovePicture);
        if (remove.IsEffectivelyEnabled)
        {
            UsePhotoControl(manager, remove, keyboard: false);
            var dialog = await WaitForCorrectionStepAsync("Remove");
            AssertEventConfirmation(dialog, id);
            Assert.Empty(EventPictures(dialog));
            remove = VisibleButton(dialog, "Remove");
        }
        Assert.False(remove.IsEffectivelyEnabled);
        Click(CorrectionStep, remove);
        Assert.True(manager.IsVisible);
        if (failed)
            await WaitUntilAsync(() => VisibleText(CorrectionStep).Any(text =>
                text.Contains("reload", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("try again", StringComparison.OrdinalIgnoreCase)));
        if (CorrectionStep != manager)
            await CancelEventCorrectionAsync("Remove", id, keyboard: true);
    }

    internal async Task WaitForHistoryImageFailureAsync()
    {
        await WaitUntilAsync(() => PhotoButtons(Window, "Reload History").Any());
        Assert.Contains("photo", TimelineMessage, StringComparison.OrdinalIgnoreCase);
    }

    // The writer has published the new original, but a real SQLite reader still pins COMMIT.
    // Interfere only with the new preview or with cleanup of the old original.
    internal async Task<string> InterruptEventReplacementAsync(string oldKey, bool cleanup)
    {
        var originals = OriginalsFor(DatabasePath);
        var previous = Files(originals);
        var dialog = CorrectionStep;
        using var reader = Connection(DatabasePath);
        await reader.OpenAsync();
        using var transaction = reader.BeginTransaction(deferred: true);
        using var query = reader.CreateCommand();
        query.Transaction = transaction;
        query.CommandText = "SELECT count(*) FROM photos;";
        await query.ExecuteScalarAsync();
        string blocked;
        try
        {
            UsePhotoControl(dialog, VisibleButton(dialog, "Replace"), keyboard: true);
            await WaitUntilAsync(() => File.Exists(DatabasePath + "-journal") &&
                Files(originals).Length == previous.Length + 1);
            var fresh = Assert.Single(Files(originals).Except(previous));
            blocked = cleanup
                ? AddLink(DataDirectory, Path.Combine(originals, oldKey))
                : Directory.CreateDirectory(Path.Combine(PreviewsFor(DatabasePath), Path.GetFileName(fresh) + ".jpg")).FullName;
        }
        finally
        {
            await transaction.RollbackAsync();
        }
        await FinishPictureChangeAsync();
        await WaitForTimelineLoadedAsync();
        if (cleanup)
        {
            Assert.Contains(VisibleAnnouncements(), notice =>
                (notice.Contains("saved", StringComparison.OrdinalIgnoreCase) ||
                 notice.Contains("replaced", StringComparison.OrdinalIgnoreCase)) &&
                (notice.Contains("remain", StringComparison.OrdinalIgnoreCase) ||
                 notice.Contains("left", StringComparison.OrdinalIgnoreCase) ||
                 notice.Contains("cleanup", StringComparison.OrdinalIgnoreCase)));
        }
        else
        {
            await WaitForHistoryImageFailureAsync();
            var notice = Find<TextBlock>("TimelineMessage");
            Assert.Matches("(?i)(replaced|saved)", notice.Text ?? "");
            Assert.Contains("Reload History", notice.Text, StringComparison.OrdinalIgnoreCase);
            Assert.NotEqual(AutomationLiveSetting.Off, ControlAutomationPeer.CreatePeerForElement(notice).GetLiveSetting());
            Assert.True(VisibleButton(Window, "Reload History").IsEffectivelyEnabled);
        }
        return blocked;
    }
}
