using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    internal async Task OpenRemovalBeforePreviewAsync(long id)
    {
        var plant = Require(SelectedOrchid);
        Assert.Null(RemovalRowPicture(id).Source);
        Assert.True(PhotoCommand(id, "Edit photo").IsEffectivelyEnabled);
        Assert.True(PhotoCommand(id, ReplacePicture).IsEffectivelyEnabled);
        UsePhotoControl(Window, PhotoCommand(id, RemovePicture), keyboard: false);
        await WaitForPhotoDialogAsync(plant);
        Assert.True(VisibleButton(PhotoDialog, "Cancel").IsFocused);
        Assert.False(VisibleButton(PhotoDialog, "Remove").IsDefault);
        Assert.Contains(VisibleText(PhotoDialog), text => text.Contains($"#{id}", StringComparison.Ordinal));
        Assert.Null(RemovalPreview.Source);
    }

    private Image RemovalRowPicture(long id) =>
        Assert.Single(SavedPhotoRow(id).GetVisualDescendants().OfType<Image>());

    private Image RemovalPreview => Assert.Single(PhotoDialog.GetVisualDescendants().OfType<Image>());

    internal async Task AssertRemovalBlockedAsync()
    {
        var dialog = PhotoDialog;
        var cancel = VisibleButton(dialog, "Cancel");
        var remove = VisibleButton(dialog, "Remove");
        Assert.True(cancel.IsFocused);
        Assert.True(cancel.IsEffectivelyEnabled);
        Assert.Null(RemovalPreview.Source);
        Assert.False(remove.IsEffectivelyEnabled, "Remove must stay disabled without the selected picture.");
        AssertInsideDialog(dialog, remove);
        Click(dialog, remove);
        await Dispatcher.UIThread.InvokeAsync(dialog.UpdateLayout, DispatcherPriority.Background);
        Assert.Same(dialog, PhotoDialog);
        Assert.True(cancel.IsFocused);
        Assert.True(cancel.IsEffectivelyEnabled);
        Assert.False(remove.IsEffectivelyEnabled);
        Assert.True(HoldsCollectionLease);
    }

    internal async Task AssertRemovalReadyAsync(long id)
    {
        var selected = RemovalRowPicture(id);
        await WaitUntilAsync(() => selected.Source is not null);
        await Dispatcher.UIThread.InvokeAsync(PhotoDialog.UpdateLayout, DispatcherPriority.Background);
        var picture = RemovalPreview;
        Assert.NotNull(picture.Source);
        Assert.Same(selected.Source, picture.Source);
        Assert.True(picture.IsEffectivelyVisible);
        AssertInsideDialog(PhotoDialog, picture);
        Assert.True(VisibleButton(PhotoDialog, "Cancel").IsFocused);
        Assert.True(VisibleButton(PhotoDialog, "Remove").IsEffectivelyEnabled);
    }

    internal Task WaitForMainPreviewAsync() => CurrentMainPictureAsync();

    internal async Task WaitForAlbumReloadAsync()
    {
        await WaitUntilAsync(() => PhotoButtons(Window, "Reload photos").Any());
        await Dispatcher.UIThread.InvokeAsync(Window.UpdateLayout, DispatcherPriority.Background);
    }

    internal void AssertRemovalReloadGuidance()
    {
        PhotoDialog.UpdateLayout();
        var guidance = Assert.Single(VisibleText(PhotoDialog), text =>
            text.Contains("Reload photos", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("Cancel", guidance, StringComparison.OrdinalIgnoreCase);
        var label = VisibleLabel(PhotoDialog, guidance);
        AssertInsideDialog(PhotoDialog, label);
        var peer = ControlAutomationPeer.CreatePeerForElement(label);
        Assert.Equal(guidance, peer.GetName());
        Assert.NotEqual(AutomationLiveSetting.Off, peer.GetLiveSetting());
    }

    internal async Task ReloadAlbumPreviewsAsync()
    {
        UsePhotoControl(Window, VisibleButton(Window, "Reload photos"), keyboard: true);
        await WaitUntilAsync(() => !PhotoButtons(Window, "Reload photos").Any());
    }
}
