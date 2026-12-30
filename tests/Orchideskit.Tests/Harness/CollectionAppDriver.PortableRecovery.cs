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

internal enum RecoveryReview { WithPhotos, WithoutPhotos, Damaged, MissingOriginal }

public sealed partial class CollectionAppDriver
{
    // Use the ordinary menu without the M2-00c opt-in. Only substitute the native picker.
    internal async Task SaveFromMenuAsync(string path)
    {
        FilePickerSaveOptions? requested = null;
        await StartPortableAsync(options =>
        {
            requested = options;
            return Task.FromResult<string?>(path);
        }, includePhotos: true, keyboard: true);
        await WaitUntilAsync(() => IsMoreEnabled);
        Assert.Equal($"Orchideskit-{DateTime.Today:yyyy-MM-dd}.zip", Require(requested).SuggestedFileName);
        Assert.Equal("zip", Require(requested).DefaultExtension);
        Assert.Contains("with photos", StatusMessage, StringComparison.OrdinalIgnoreCase);
        AssertBackupCanRetry();
    }

    private void ChooseRecovery(string path, bool keyboard)
    {
        Window.PickRecoveryPath = () => Task.FromResult<string?>(path);
        if (!keyboard)
        {
            ChooseMoreItem("Recover");
            return;
        }
        var more = VisibleButton(Window, "More");
        Assert.True(more.Focus(NavigationMethod.Tab));
        Press(Window, PhysicalKey.Space);
        var menu = Assert.IsType<MenuFlyout>(more.Flyout);
        Assert.True(menu.IsOpen);
        var recover = Assert.Single(menu.Items.Cast<MenuItem>(), item => Equals(item.Header, "Recover"));
        var popup = Require(TopLevel.GetTopLevel(recover));
        popup.UpdateLayout();
        if (!recover.IsFocused)
            Press(popup, PhysicalKey.ArrowDown);
        Assert.True(recover.IsFocused);
        Assert.Equal("Recover collection from backup", AccessibleName(recover));
        Press(popup, PhysicalKey.Enter);
        Assert.False(menu.IsOpen);
    }

    private async Task<Window?> NextRecoveryDialogAsync()
    {
        await WaitUntilAsync(() => Window.OwnedWindows.Count > 0 || IsMoreEnabled);
        if (Window.OwnedWindows.Count == 0)
            return null;
        var dialog = Assert.Single(Window.OwnedWindows);
        await WaitUntilAsync(() => dialog.IsLoaded);
        dialog.UpdateLayout();
        Assert.True(CollectionLocked());
        Assert.Equal(Window.ActualThemeVariant, dialog.ActualThemeVariant);
        Assert.True(dialog.Bounds.Width <= Window.Bounds.Width && dialog.Bounds.Height <= Window.Bounds.Height);
        return dialog;
    }

    private static string Notice(Window dialog, string path)
    {
        var labels = dialog.GetVisualDescendants().OfType<TextBlock>().Where(t =>
            t.IsEffectivelyVisible && !string.IsNullOrWhiteSpace(t.Text) && t.Text != path &&
            t.FindAncestorOfType<Button>() is null && t.FindAncestorOfType<TextBox>() is null).ToArray();
        Assert.NotEmpty(labels);
        foreach (var label in labels)
        {
            AssertInsideDialog(dialog, label);
            Assert.DoesNotContain(label.TextLayout.TextLines, line => line.HasCollapsed);
            Assert.True(label.Bounds.Height >= label.TextLayout.Height);
            Assert.Equal(label.Text, AccessibleName(label));
        }
        return string.Join(" ", labels.Select(label => label.Text));
    }

    private static void AssertReview(Window dialog, string path, RecoveryReview expected)
    {
        var cancel = VisibleButton(dialog, "Cancel");
        var replace = VisibleButton(dialog, "Replace collection");
        Assert.True(cancel.IsFocused);
        Assert.False(replace.IsDefault);
        AssertInsideDialog(dialog, cancel);
        AssertInsideDialog(dialog, replace);
        var source = VisibleLabel(dialog, path);
        Assert.True(source.Bounds.Width > 0 && source.Bounds.Height > 0);
        if (source.FindAncestorOfType<ScrollViewer>() is { } viewer)
            Assert.True(viewer.Viewport.Height >= source.FontSize);
        var prompt = Notice(dialog, path);
        if (expected == RecoveryReview.WithoutPhotos)
        {
            Assert.Matches("(?i)(without photos|no photos|photo-free|does(n’t| not) (include|contain) photos)", prompt);
            Assert.Matches("(?i)(empty album|lose|lost|clear|remove|delete|won’t be restored|will be gone)", prompt);
        }
        else
            Assert.Matches("(?i)(with photos|includes? (the |original )?photos|contains? photos)", prompt);
        if (expected == RecoveryReview.MissingOriginal)
        {
            Assert.Contains("missing", prompt, StringComparison.OrdinalIgnoreCase);
            Assert.Matches("(?i)(lose|loss|lost|replace|remove)", prompt);
            Assert.Matches("(?i)(can’t|cannot|no |unavailable|won’t|unable).*(undo|safety backup)|undo.*unavailable", prompt);
            Assert.Contains("repair", prompt, StringComparison.OrdinalIgnoreCase);
        }
        else if (expected == RecoveryReview.Damaged)
            Assert.Contains("damaged", prompt, StringComparison.OrdinalIgnoreCase);
        else
            Assert.Contains("safety backup", prompt, StringComparison.OrdinalIgnoreCase);
    }

    private static string ReadReceipt(Window receipt, RecoveryReview expected)
    {
        var field = Assert.Single(receipt.GetVisualDescendants().OfType<TextBox>(), t => t.IsEffectivelyVisible);
        Assert.True(field.IsReadOnly);
        AssertInsideDialog(receipt, field);
        var location = Require(field.Text);
        Assert.True(File.Exists(location));
        Assert.False(string.IsNullOrWhiteSpace(AccessibleName(field)));
        var message = Notice(receipt, location);
        if (expected is RecoveryReview.MissingOriginal or RecoveryReview.Damaged)
        {
            Assert.Contains("repair", message, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("More → Recover", message, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("safety backup", AccessibleName(field), StringComparison.OrdinalIgnoreCase);
            Assert.Matches("(?i)(repair only|only for .*repair|(cannot|can’t|won’t|no |not |unavailable).*" +
                "(undo|backup|recover|restore)|undo.*unavailable)", message);
        }
        else
        {
            Assert.Contains("More → Recover", message, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("undo", message, StringComparison.OrdinalIgnoreCase);
        }
        AssertInsideDialog(receipt, VisibleButton(receipt, "Close"));
        return location;
    }

    private void UseRecoveryAction(Window dialog, string label, bool keyboard)
    {
        if (!keyboard)
        {
            ActivateAction(dialog, label, byKeyboard: false);
            return;
        }
        var action = VisibleButton(dialog, label);
        Assert.True(action.IsEffectivelyEnabled);
        Assert.Contains(label, AccessibleName(action), StringComparison.OrdinalIgnoreCase);
        TabToBackupControl(dialog, action);
        var key = label == "Cancel" ? PhysicalKey.Escape : PhysicalKey.Enter;
        dialog.KeyPressQwerty(key, RawInputModifiers.None);
        // A button can dismiss its dialog on key down. Deliver key up to the surviving owner.
        (dialog.IsVisible ? dialog : Window).KeyReleaseQwerty(key, RawInputModifiers.None);
    }

    internal async Task<string?> RecoverReviewedAsync(string path, RecoveryReview expected, bool keyboard = false,
        bool cancel = false, Action? afterReview = null)
    {
        ChooseRecovery(path, keyboard);
        try
        {
            var dialog = Require(await NextRecoveryDialogAsync());
            // A missing-original warning can be the dedicated confirmation or follow ordinary consent.
            if (expected == RecoveryReview.MissingOriginal &&
                !Notice(dialog, path).Contains("missing", StringComparison.OrdinalIgnoreCase))
            {
                Assert.True(VisibleButton(dialog, "Cancel").IsFocused);
                UseRecoveryAction(dialog, "Replace collection", keyboard);
                dialog = Require(await NextRecoveryDialogAsync());
            }
            AssertReview(dialog, path, expected);
            afterReview?.Invoke();
            UseRecoveryAction(dialog, cancel ? "Cancel" : "Replace collection", keyboard);
            var result = await FinishRecoveryAsync(expected, keyboard);
            if (cancel)
            {
                Assert.Null(result);
                Assert.Contains("cancel", StatusMessage, StringComparison.OrdinalIgnoreCase);
            }
            return result;
        }
        finally
        {
            DismissRemainingRecoveryDialogs();
        }
    }

    private async Task<string?> FinishRecoveryAsync(RecoveryReview expected, bool keyboard)
    {
        string? path = null;
        if (await NextRecoveryDialogAsync() is { } receipt)
        {
            path = ReadReceipt(receipt, expected);
            UseRecoveryAction(receipt, "Close", keyboard);
        }
        await WaitUntilAsync(() => IsMoreEnabled);
        Window.UpdateLayout();
        Assert.True(CollectionLocked());
        Assert.True(VisibleButton(Window, "More").IsFocused);
        return path;
    }

    // Do not let a failed warning assertion leave the owner disabled during harness disposal.
    private void DismissRemainingRecoveryDialogs()
    {
        foreach (var dialog in Window.OwnedWindows.ToArray())
            dialog.Close(false);
    }

    internal async Task RejectRecoveryAsync(string path)
    {
        ChooseRecovery(path, keyboard: false);
        try
        {
            if (await NextRecoveryDialogAsync() is { } dialog)
            {
                Assert.True(VisibleButton(dialog, "Cancel").IsFocused);
                ActivateAction(dialog, "Replace collection", byKeyboard: false);
                Assert.Null(await NextRecoveryDialogAsync());
            }
            AssertRecoveryRetry();
        }
        finally
        {
            DismissRemainingRecoveryDialogs();
        }
    }

    internal void AssertRecoveryRetry()
    {
        Assert.Matches("(?i)(couldn’t recover|hard link)", Require(StatusMessage));
        Assert.Matches("(?i)(try again|retry|choose another|independent file)", Require(StatusMessage));
        AssertBackupCanRetry();
    }

    internal async Task<string> CloseDuringRecoveryAsync(string path)
    {
        ChooseRecovery(path, keyboard: false);
        try
        {
            var dialog = Require(await NextRecoveryDialogAsync());
            AssertReview(dialog, path, RecoveryReview.WithPhotos);
            using var reader = Connection(DatabasePath);
            await reader.OpenAsync();
            using var transaction = reader.BeginTransaction(deferred: true);
            using var command = reader.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "SELECT count(*) FROM photos;";
            await command.ExecuteScalarAsync();
            var count = Files(OriginalsFor(DatabasePath)).Length;
            ActivateAction(dialog, "Replace collection", byKeyboard: false);
            await WaitUntilAsync(() => IsMoreEnabled || Files(OriginalsFor(DatabasePath)).Length > count);
            Assert.False(IsMoreEnabled);
            Assert.False(VisibleButton(Window, "Add orchid").IsEffectivelyEnabled);
            Assert.All(TryClosingTwice(), attempt => Assert.True(attempt.Open && attempt.Locked));
            await transaction.RollbackAsync();
            return Require(await FinishRecoveryAsync(RecoveryReview.WithPhotos, keyboard: false));
        }
        finally
        {
            DismissRemainingRecoveryDialogs();
        }
    }
}
