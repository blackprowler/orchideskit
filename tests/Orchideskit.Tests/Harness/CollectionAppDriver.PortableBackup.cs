using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Orchideskit.Tests.Specs.Persistence;
using Xunit;
using static Orchideskit.Tests.Harness.HeadlessCollectionHarness;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    private const string OmissionWarning =
        "This backup will save your collection and history. You won’t be able to restore your photos from it.";

    internal void EnablePortableBackup() => Window.UsePortableBackups();

    internal async Task<double> ReadBeforeBackupAsync(bool dark)
    {
        Require(Application.Current).RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        EnlargeProfileText();
        Search("Vanda");
        await SelectOrchidAsync(5);
        await AssertAlbumAsync(("February 2024", PortableBackupData.PrivateCaption), ("Date unknown", ""));
        await ReturnToProfileAsync();
        ProfileViewer.Offset = new Vector(0, 100);
        Window.UpdateLayout();
        Assert.True(ProfileViewer.Offset.Y > 0);
        return ProfileViewer.Offset.Y;
    }

    internal void AssertReturnedFromBackup(double offset)
    {
        AssertBackupCanRetry();
        Assert.Equal(5L, SelectedOrchid?.Id);
        Assert.Equal("Vanda", Find<TextBox>("SearchInput").Text);
        Assert.Equal(offset, ProfileViewer.Offset.Y);
    }

    private void KeyboardBackUp()
    {
        var more = VisibleButton(Window, "More");
        Assert.True(more.Focus(NavigationMethod.Tab));
        Press(Window, PhysicalKey.Space);
        var menu = Assert.IsType<MenuFlyout>(more.Flyout);
        Assert.True(menu.IsOpen);
        var backup = Find<MenuItem>("BackupAction");
        var popup = Require(TopLevel.GetTopLevel(backup));
        popup.UpdateLayout();
        Assert.True(backup.IsFocused);
        Assert.Equal("Back up collection", AccessibleName(backup));
        Press(popup, PhysicalKey.Enter);
        Assert.False(menu.IsOpen);
    }

    private async Task<Window> OpenBackupChoiceAsync(bool keyboard)
    {
        if (keyboard)
            KeyboardBackUp();
        else
            ChooseMoreItem("Back up");
        await WaitUntilAsync(() => Window.OwnedWindows.Count > 0 || IsMoreEnabled);
        var choice = Assert.Single(Window.OwnedWindows);
        await WaitUntilAsync(() => choice.IsLoaded);
        choice.UpdateLayout();
        Assert.False(Find<MenuItem>("BackupAction").IsEnabled);
        Assert.True(CollectionLocked());
        Assert.Equal(Window.ActualThemeVariant, choice.ActualThemeVariant);
        Assert.True(choice.Bounds.Width <= Window.Bounds.Width && choice.Bounds.Height <= Window.Bounds.Height);
        return choice;
    }

    private static CheckBox IncludePhotos(Window choice)
    {
        var box = Assert.Single(choice.GetVisualDescendants().OfType<CheckBox>(), b => b.IsEffectivelyVisible);
        Assert.Equal("Include photos", AccessibleName(box));
        Assert.True(box.IsChecked);
        Assert.True(box.IsEffectivelyEnabled);
        AssertInsideDialog(choice, box);
        Assert.DoesNotContain(OmissionWarning, VisibleText(choice));
        return box;
    }

    private static void AssertInsideDialog(Window dialog, Control item)
    {
        var bounds = new Rect(RequireValue(item.TranslatePoint(default, dialog)), item.Bounds.Size);
        Assert.True(bounds.Width > 0 && bounds.Height > 0);
        Assert.True(new Rect(dialog.Bounds.Size).Contains(bounds));
    }

    private static void TabToBackupControl(Window choice, Control control)
    {
        for (var index = 0; index < 3 && !control.IsFocused; index++)
            Press(choice, PhysicalKey.Tab);
        Assert.True(control.IsFocused, $"Tab did not reach {AccessibleName(control)}.");
    }

    private static void TogglePhotos(Window choice, CheckBox box, bool keyboard)
    {
        if (keyboard)
        {
            TabToBackupControl(choice, box);
            Press(choice, PhysicalKey.Space);
        }
        else
            Click(choice, box);
        Assert.False(box.IsChecked);
        var warning = VisibleLabel(choice, OmissionWarning);
        AssertInsideDialog(choice, warning);
        Assert.DoesNotContain(warning.TextLayout.TextLines, line => line.HasCollapsed);
        Assert.True(warning.Bounds.Height >= warning.TextLayout.Height);
        Assert.Equal(OmissionWarning, AccessibleName(warning));
    }

    private static void ContinueToPicker(Window choice, bool keyboard)
    {
        var cancel = VisibleButton(choice, "Cancel");
        var proceed = Assert.Single(choice.GetVisualDescendants().OfType<Button>(), b =>
            b.IsEffectivelyVisible && b is not CheckBox && b != cancel);
        Assert.False(string.IsNullOrWhiteSpace(AccessibleName(proceed)));
        AssertInsideDialog(choice, cancel);
        AssertInsideDialog(choice, proceed);
        if (keyboard)
        {
            TabToBackupControl(choice, proceed);
            Press(choice, PhysicalKey.Enter);
        }
        else
            Click(choice, proceed);
    }

    private async Task StartPortableAsync(Func<FilePickerSaveOptions, Task<string?>> pick, bool includePhotos,
        bool keyboard)
    {
        FilePickerSaveOptions? requested = null;
        Window.PickBackupPath = options =>
        {
            requested = options;
            return pick(options);
        };
        var choice = await OpenBackupChoiceAsync(keyboard);
        try
        {
            Assert.Null(requested);
            var box = IncludePhotos(choice);
            if (!includePhotos)
                TogglePhotos(choice, box, keyboard);
            ContinueToPicker(choice, keyboard);
            await WaitUntilAsync(() => requested is not null || IsMoreEnabled);
            Assert.False(Require(requested).ShowOverwritePrompt);
        }
        finally
        {
            if (choice.IsVisible)
                choice.Close();
        }
    }

    internal async Task SavePortableAsync(string destination, bool includePhotos = true, bool keyboard = false)
    {
        await StartPortableAsync(_ => Task.FromResult<string?>(destination), includePhotos, keyboard);
        await WaitUntilAsync(() => IsMoreEnabled);
        Window.UpdateLayout();
        AssertBackupCanRetry();
    }

    internal async Task CancelPortableChoiceAfterCloseAsync()
    {
        var picked = false;
        Window.PickBackupPath = _ =>
        {
            picked = true;
            return Task.FromResult<string?>(null);
        };
        var choice = await OpenBackupChoiceAsync(keyboard: true);
        var box = IncludePhotos(choice);
        TogglePhotos(choice, box, keyboard: true);
        var pending = TryClosingTwice();
        Press(choice, PhysicalKey.Escape);
        await WaitUntilAsync(() => IsMoreEnabled);
        AssertProtected(pending, "choosing whether to include photos");
        Assert.False(picked);
    }

    internal async Task CancelPortablePickerAfterCloseAsync(bool activity)
    {
        var picker = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            await StartPortableAsync(_ => picker.Task, includePhotos: true, keyboard: false);
            if (activity)
                await OpenActivityAsync();
            AssertProtected(TryClosingTwice(), "choosing a portable destination");
        }
        finally
        {
            picker.TrySetResult(null);
            await WaitUntilAsync(() => Find<MenuItem>("BackupAction").IsEnabled);
        }
    }

    internal async Task ConfirmPortableOverwriteAsync(string destination, bool replace)
    {
        await StartPortableAsync(_ => Task.FromResult<string?>(destination), includePhotos: true, keyboard: false);
        await WaitUntilAsync(() => Window.OwnedWindows.Count > 0 || IsMoreEnabled);
        var dialog = Assert.Single(Window.OwnedWindows);
        await WaitUntilAsync(() => dialog.IsLoaded);
        dialog.UpdateLayout();
        Assert.Contains(destination, VisibleText(dialog));
        Assert.True(VisibleButton(dialog, "Cancel").IsFocused);
        var attempts = TryClosingTwice();
        Click(dialog, VisibleButton(dialog, replace ? "Replace" : "Cancel"));
        await WaitUntilAsync(() => IsMoreEnabled);
        AssertProtected(attempts, "confirming the final portable backup path");
        AssertBackupCanRetry();
    }

    internal async Task CloseDuringPortablePublicationAsync(string destination, bool fail)
    {
        var staged = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        Window.UsePortableBackups(path =>
        {
            if (Dispatcher.UIThread.CheckAccess())
            {
                staged.SetException(new InvalidOperationException("Backing up blocked the UI thread."));
                return;
            }
            staged.SetResult(path);
            if (!release.Wait(TimeSpan.FromSeconds(10)))
                throw new TimeoutException("Timed out waiting for Close.");
            if (fail)
                throw new IOException("No space left on device.", unchecked((int)0x80070070));
        });
        try
        {
            await StartPortableAsync(_ => Task.FromResult<string?>(destination), includePhotos: true, keyboard: false);
            var path = await staged.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.True(File.Exists(path));
            Assert.False(File.Exists(destination));
            Assert.False(IsMoreEnabled);
            AssertProtected(TryClosingTwice(), "verifying and publishing the portable backup");
        }
        finally
        {
            release.Set();
            await WaitUntilAsync(() => IsMoreEnabled);
        }
        AssertBackupCanRetry();
        Assert.Equal(fail ? 0 : 1, Directory.GetFileSystemEntries(Path.GetDirectoryName(destination)!).Length);
    }

    internal async Task FreshCloseAfterPortableBackupAsync()
    {
        AssertBackupOutcome(Require(StatusMessage));
        await CloseCollection(Window);
        Assert.False(CollectionLocked());
    }
}
