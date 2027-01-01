using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    internal void AssertEventPixels(HistoryEntry entry, int index, string quadrants)
    {
        // The size of the decoded thumbnail may differ from its square display frame.
        var image = EventPictures(EventRow(entry))[index];
        var size = Assert.IsAssignableFrom<Bitmap>(image.Source).PixelSize;
        AssertDisplayedPicture(image, size.Width, size.Height, quadrants);
    }

    internal async Task AssertSavedHistoryReloadAsync()
    {
        var history = Find<Control>("HistorySection");
        await WaitUntilAsync(() => PhotoButtons(history, "Reload History").Any());
        Window.UpdateLayout();
        Assert.Empty(Window.OwnedWindows);
        Assert.True(VisibleButton(history, "Reload History").IsEffectivelyEnabled);
        var notice = Find<TextBlock>("TimelineMessage");
        Assert.True(notice.IsEffectivelyVisible);
        Assert.Contains("saved", notice.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Reload History", notice.Text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("save again", notice.Text, StringComparison.OrdinalIgnoreCase);
        Assert.NotEqual(AutomationLiveSetting.Off, ControlAutomationPeer.CreatePeerForElement(notice).GetLiveSetting());
    }

    internal async Task HoldEventPickerAsync(HistoryEntry? entry, string source)
    {
        if (entry is not null)
            InstallEventPhotoPicker();
        var owner = entry is null ? EventDialog : Window;
        var action = entry is null ? VisibleButton(owner, "Add photos") : EventAction(entry, "Add photos");
        var picker = new TaskCompletionSource<string[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        _eventSelection = picker.Task;
        try
        {
            UsePhotoControl(owner, action, keyboard: true);
            await WaitUntilAsync(() => EventPhotoPickerRequests > 0);
            Assert.False(action.IsEffectivelyEnabled);
            if (entry is null)
            {
                Assert.False(VisibleButton(owner, "Save changes").IsEffectivelyEnabled);
                owner.Close();
                Assert.True(owner.IsVisible);
            }
            else
                Assert.False(IsMoreEnabled);
            Click(owner, action);
            Assert.Equal(1, EventPhotoPickerRequests);
            AssertPhotoCloseProtected();
            Assert.Empty(EventReviews());
        }
        finally
        {
            picker.TrySetResult([source]);
        }
        await WaitForEventReviewAsync([source]);
        AssertPhotoCloseProtected();
        Assert.True(EventReview.IsVisible);
        Assert.Equal(5L, SelectedOrchid?.Id);
    }

    internal async Task RepeatEventSaveWhileBusyAsync(bool fromHistory)
    {
        var dialog = fromHistory ? EventReview : EventDialog;
        var save = VisibleButton(dialog, fromHistory ? "Add 1 photo" : "Save changes");
        await HoldPreviewPublicationAsync(() =>
        {
            UsePhotoControl(dialog, save, keyboard: true);
            Assert.True(dialog.IsVisible);
            Assert.False(save.IsEffectivelyEnabled);
            Assert.False(VisibleButton(dialog, "Cancel").IsEffectivelyEnabled);
            Click(dialog, save);
            Press(dialog, PhysicalKey.Enter);
            dialog.Close();
            Assert.True(dialog.IsVisible);
            AssertPhotoCloseProtected();
            return Task.CompletedTask;
        });
        await WaitUntilAsync(() => !dialog.IsVisible && Window.OwnedWindows.Count == 0);
        await Task.Yield();
        await WaitForTimelineLoadedAsync();
        Assert.True(Window.IsVisible);
        Assert.True(HoldsCollectionLease);
    }
}
