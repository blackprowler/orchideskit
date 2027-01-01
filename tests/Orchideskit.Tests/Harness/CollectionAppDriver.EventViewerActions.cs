using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    internal async Task EditEventViewerPhotoAsync(HistoryEntry entry, long id, string caption, bool keyboard)
    {
        UsePhotoControl(Window, ViewerCommand("Edit photo"), keyboard);
        await WaitForPhotoDialogAsync(Require(SelectedOrchid));
        var dialog = PhotoDialog;
        var labels = string.Join(" ", VisibleText(dialog));
        AssertEventNumber(labels, entry);
        Assert.Contains(entry.DateText, labels, StringComparison.Ordinal);
        Assert.Matches($@"(?i)\bphoto\s*#{id}\b", labels);
        AssertNoPhotoDateField(dialog);
        AssertEventCaptions(caption);
        Assert.Single(EventPictures(dialog));
        Assert.True(PhotoSave(null).IsEffectivelyEnabled);
    }

    internal void AssertEventViewerActionFocused(string action)
    {
        var opener = ViewerCommand(action);
        Assert.True(opener.IsFocused);
        AssertDiaryControlInView(opener);
    }

    internal async Task CancelEventViewerDialogAsync(string action, bool keyboard)
    {
        CancelCorrection(PhotoDialog, keyboard);
        await FinishPictureChangeAsync();
        AssertEventViewerActionFocused(action);
    }

    internal async Task ReviewEventViewerReplacementAsync(long id, string path, bool keyboard)
    {
        InstallEventPhotoPicker();
        var requests = EventPhotoPickerRequests;
        _eventSelection = Task.FromResult(new[] { path });
        UsePhotoControl(Window, ViewerCommand(ReplacePicture), keyboard);
        await WaitForPhotoDialogAsync(Require(SelectedOrchid));
        Assert.False(Assert.Single(_eventPhotoRequests.Skip(requests)).AllowMultiple);
        var dialog = PhotoDialog;
        AssertEventConfirmation(dialog, id);
        var text = string.Join(" ", VisibleText(dialog));
        Assert.Contains(Path.GetFileName(path), text, StringComparison.Ordinal);
        Assert.Contains("caption", text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("crop", text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("rotation", text, StringComparison.OrdinalIgnoreCase);
        Assert.True(VisibleButton(dialog, "Replace").IsEffectivelyEnabled);
    }

    internal void AssertEventTilePixels(int index, string quadrants)
    {
        var size = AlbumPreviewPixels(index);
        AssertDisplayedPicture(GalleryPictures[index], size.Width, size.Height, quadrants);
    }
}
