using System.Reflection;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    // The full-screen viewer hides the dated list and Back to profile. Drive only
    // the visible actions and observe the saved target independently of that list.
    private async Task OpenScreenDialogAsync(long id, string label)
    {
        var plant = Require(SelectedOrchid);
        UsePhotoControl(Window, ScreenAction(id, label), keyboard: true);
        await WaitForPhotoDialogAsync(plant);
        if (label != "Edit photo")
        {
            Assert.Contains(VisibleText(PhotoDialog), text => text.Contains($"#{id}", StringComparison.Ordinal));
            Assert.True(VisibleButton(PhotoDialog, "Cancel").IsFocused);
        }
    }

    private async Task WaitForScreenActionAsync()
    {
        await WaitUntilAsync(() => Window.OwnedWindows.Count == 0 &&
            DiaryButtons("Edit photo").Any(button => button.IsEffectivelyEnabled));
        await SelectedPreviewAsync();
        AssertFullScreen();
    }

    internal async Task CancelFullScreenRemovalAsync(long id)
    {
        await OpenScreenDialogAsync(id, RemovePicture);
        PhotoDialog.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        await WaitForScreenActionAsync();
        Assert.True(ScreenAction(id, RemovePicture).IsFocused);
    }

    internal async Task EditFullScreenCaptionAsync(long id, string caption)
    {
        await OpenScreenDialogAsync(id, "Edit photo");
        AssertPhotoDraft(0, "2023-04", "");
        var field = PhotoField(0, "Caption");
        ReachPhotoControl(PhotoDialog, field, keyboard: true);
        Press(PhotoDialog, PhysicalKey.F);
        Press(PhotoDialog, PhysicalKey.ArrowRight);
        PhotoDialog.KeyTextInput(caption);
        AssertPhotoDraft(0, "2023-04", caption);
        UsePhotoControl(PhotoDialog, PhotoSave(null), keyboard: true);
        await WaitForScreenActionAsync();
        Assert.Equal(caption, Rows(DatabasePath).Single(row => row.Id == id).Caption);
        Assert.True(ScreenAction(id, "Edit photo").IsFocused);
    }

    internal async Task SetFullScreenMainAsync(long id)
    {
        UsePhotoControl(Window, ScreenAction(id, ChooseMain), keyboard: false);
        await WaitForScreenActionAsync();
        Assert.Equal(id, Assert.Single(Rows(DatabasePath), row => row.Main == 5).Id);
        Assert.True(ScreenAction(id, "Edit photo").IsFocused);
    }

    internal async Task ReplaceFullScreenPhotoAsync(long id, string path)
    {
        Func<FilePickerOpenOptions, Task<string[]>> pick = _ => Task.FromResult(new[] { path });
        var property = typeof(MainWindow).GetProperty("PickPhotoPaths", BindingFlags.NonPublic | BindingFlags.Instance);
        Require(property).SetValue(Window, pick);
        await OpenScreenDialogAsync(id, ReplacePicture);
        Assert.Contains(Path.GetFileName(path), VisibleText(PhotoDialog));
        UsePhotoControl(PhotoDialog, ConfirmPictureChange(replace: true), keyboard: true);
        await WaitForScreenActionAsync();
        var row = Rows(DatabasePath).Single(item => item.Id == id);
        var source = await File.ReadAllBytesAsync(path);
        var stored = await File.ReadAllBytesAsync(Path.Combine(OriginalsFor(DatabasePath), row.Key));
        Assert.Equal(source, stored);
        Assert.True(ScreenAction(id, ReplacePicture).IsFocused);
    }

    internal async Task RemoveFullScreenPhotoAsync(long id, bool last)
    {
        await OpenScreenDialogAsync(id, RemovePicture);
        UsePhotoControl(PhotoDialog, ConfirmPictureChange(replace: false), keyboard: true);
        if (last)
        {
            await WaitUntilAsync(() => Window.OwnedWindows.Count == 0 &&
                PhotoButtons(ProfilePhotoScope, "Add photos").Any(button => button.IsFocused));
            Assert.Equal(WindowState.Normal, Window.WindowState);
            Assert.True(AddPhotos.IsFocused);
            AssertFullyVisible(AddPhotos, ProfileViewer);
        }
        else
            await WaitForScreenActionAsync();
        Assert.DoesNotContain(Rows(DatabasePath), row => row.Id == id);
    }
}
