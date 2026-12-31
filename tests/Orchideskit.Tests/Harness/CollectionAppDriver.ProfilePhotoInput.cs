using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    private static void ReachPhotoControl(Window owner, Control control, bool keyboard)
    {
        Assert.True(control.IsEffectivelyEnabled);
        Assert.False(string.IsNullOrWhiteSpace(AccessibleName(control)));
        if (keyboard)
        {
            var visited = new HashSet<IInputElement?>();
            while (!control.IsFocused && visited.Add(owner.FocusManager?.GetFocusedElement()))
            {
                Press(owner, PhysicalKey.Tab);
                Assert.True(owner.IsKeyboardFocusWithin);
            }
            Assert.True(control.IsFocused, $"Tab did not reach {AccessibleName(control)}.");
        }
        else
        {
            control.BringIntoView();
            owner.UpdateLayout();
        }
        AssertInsideDialog(owner, control);
        foreach (var viewer in control.GetVisualAncestors().OfType<ScrollViewer>())
            AssertFullyVisible(control, viewer);
    }

    private static void UsePhotoControl(Window owner, Control control, bool keyboard)
    {
        ReachPhotoControl(owner, control, keyboard);
        if (keyboard)
            Press(owner, PhysicalKey.Space);
        else
            Click(owner, control);
    }

    private void TypePhotoText(TextBox field, string value, bool keyboard)
    {
        ReachPhotoControl(PhotoDialog, field, keyboard);
        if (!keyboard)
            Click(PhotoDialog, field);
        Assert.True(field.IsFocused);
        PhotoDialog.KeyTextInput(value);
        PhotoDialog.UpdateLayout();
        Assert.Equal(value, field.Text);
    }

    internal async Task VisitPhotoProfileAsync(bool dark, bool keyboard)
    {
        Require(Application.Current).RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        EnlargeProfileText();
        Search("Vanda");
        if (keyboard)
        {
            TabFromSearchToFilteredResults();
            Press(Window, PhysicalKey.End);
            await WaitForTimelineLoadedAsync();
            EnterSelectedProfile();
        }
        else
            await SelectOrchidAsync(5);
        Assert.Equal(5L, SelectedOrchid?.Id);
        var action = AddPhotos;
        ReachPhotoControl(Window, action, keyboard);
        Assert.Equal(0, ProfileViewer.ScrollBarMaximum.X);
        var room = WindowBounds(action).Top - WindowBounds(ProfileViewer).Top;
        ProfileViewer.Offset += new Vector(0, Math.Min(60, Math.Max(0, room - 8)));
        Window.UpdateLayout();
        AssertFullyVisible(action, ProfileViewer);
        Assert.True(ProfileViewer.Offset.Y > 0);
    }

    internal async Task ReviewByInputAsync(bool keyboard, params string[] paths)
    {
        var position = ProfileViewer.Offset;
        await ReviewSelectionAsync(paths, keyboard);
        AssertDuplicateChoices(2);
        TypePhotoText(PhotoField(0, "Date"), "2023-02", keyboard);
        TypePhotoText(PhotoField(0, "Caption"), "New roots", keyboard);
        IncludeDuplicate(2, keyboard);
        ReachPhotoControl(PhotoDialog, PhotoSave(3), keyboard);
        await CancelPhotosAsync(escape: keyboard);
        Assert.Equal(position, ProfileViewer.Offset);
        Assert.Equal("Vanda", Find<TextBox>("SearchInput").Text);
        Assert.Equal(5L, SelectedOrchid?.Id);
        AssertFullyVisible(AddPhotos, ProfileViewer);

        await ReviewSelectionAsync(paths, keyboard);
        AssertPhotoDraft(0, "", "");
        AssertDuplicateChoices(2);
        TypePhotoText(PhotoField(0, "Date"), "2023-02", keyboard);
        TypePhotoText(PhotoField(0, "Caption"), "New roots", keyboard);
        await AddReviewedPhotosAsync(2, keyboard);
        Assert.Equal("Vanda", Find<TextBox>("SearchInput").Text);
        Assert.Equal(5L, SelectedOrchid?.Id);
        AssertFullyVisible(AddPhotos, ProfileViewer);
    }

    internal async Task CancelPhotoEditAsync(int index, bool keyboard)
    {
        await EditPhotoAsync(index, keyboard);
        var position = AlbumViewer.Offset;
        TypePhotoText(PhotoField(0, "Caption"), "Discard", keyboard);
        await DismissPhotoDialogAsync(escape: keyboard, editing: true);
        AssertPhotoEditFocused(index);
        Assert.Equal(position, AlbumViewer.Offset);
    }

    internal void TypeSavedCaption(string value, bool keyboard) =>
        TypePhotoText(PhotoField(0, "Caption"), value, keyboard);

    private void AssertPhotoCloseProtected()
    {
        var attempts = TryClosingTwice();
        Assert.Equal(2, attempts.Length);
        Assert.All(attempts, attempt =>
        {
            Assert.True(attempt.Open);
            Assert.True(attempt.Locked);
        });
    }

    internal async Task HoldPickerThenReviewAsync(string source)
    {
        var picker = new TaskCompletionSource<string[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var requests = 0;
        var plant = Require(SelectedOrchid);
        try
        {
            StartPhotoPicker(_ =>
            {
                requests++;
                return picker.Task;
            });
            await WaitUntilAsync(() => requests != 0);
            Assert.False(AddPhotos.IsEffectivelyEnabled);
            Assert.False(IsMoreEnabled);
            Click(Window, AddPhotos);
            Assert.Equal(1, requests);
            AssertPhotoCloseProtected();
            Assert.Empty(Window.OwnedWindows);
        }
        finally
        {
            picker.TrySetResult([source]);
        }
        await WaitForPhotoDialogAsync(plant);
        AssertPhotoCloseProtected();
        Assert.True(PhotoDialog.IsVisible);
        Assert.Equal(plant, SelectedOrchid);
        await CancelPhotosAsync(escape: true);
    }

    internal async Task RepeatWhileSavingPhotosAsync(int? count)
    {
        using var writer = Connection(DatabasePath);
        await writer.OpenAsync();
        using var transaction = await writer.BeginTransactionAsync();
        var dialog = PhotoDialog;
        var action = PhotoSave(count);
        try
        {
            UsePhotoControl(dialog, action, keyboard: true);
            Assert.True(dialog.IsVisible);
            Assert.False(action.IsEffectivelyEnabled);
            Assert.False(VisibleButton(dialog, "Cancel").IsEffectivelyEnabled);
            Click(dialog, action);
            Press(dialog, PhysicalKey.Enter);
            AssertPhotoCloseProtected();
            Assert.True(dialog.IsVisible);
            Assert.True(HoldsCollectionLease);
        }
        finally
        {
            await transaction.RollbackAsync();
            await AssertPhotoReturnAsync(editing: count is null);
        }
    }

    internal async Task CloseDuringPhotoInspectionAsync(string source)
    {
        var plant = Require(SelectedOrchid);
        Assert.True(AddPhotos.IsEffectivelyEnabled);
        // The picker has returned. SQLite cannot answer the album duplicate check until release.
        using (var connection = Connection(DatabasePath))
        {
            await connection.OpenAsync();
            using var command = connection.CreateCommand();
            command.CommandText = "BEGIN EXCLUSIVE";
            await command.ExecuteNonQueryAsync();
            var picked = false;
            StartPhotoPicker(_ =>
            {
                picked = true;
                return Task.FromResult(new[] { source });
            });
            await WaitUntilAsync(() => picked);
            await Task.Yield();
            Assert.Empty(Window.OwnedWindows);
            Assert.False(AddPhotos.IsEffectivelyEnabled);
            Assert.False(IsMoreEnabled);
            AssertPhotoCloseProtected();
        }
        await WaitForPhotoDialogAsync(plant);
        AssertPhotoDraft(0, "2024-02-29", "");
    }

    internal async Task RejectChangedSourceAsync(string name)
    {
        var dialog = PhotoDialog;
        var action = PhotoSave(2);
        var before = VisibleText(dialog);
        UsePhotoControl(dialog, action, keyboard: false);
        await WaitUntilAsync(() => !dialog.IsVisible || action.IsEffectivelyEnabled ||
            VisibleText(dialog).Except(before).Any(text => text.Contains("changed", StringComparison.OrdinalIgnoreCase)));
        Assert.True(dialog.IsVisible);
        var message = string.Join(" ", VisibleText(dialog).Except(before));
        Assert.Contains(name, message, StringComparison.Ordinal);
        Assert.Contains("changed", message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("choose", message, StringComparison.OrdinalIgnoreCase);
        Assert.True(VisibleButton(dialog, "Cancel").IsEffectivelyEnabled);
    }

    internal async Task ReloadCommittedPhotosAsync(Action restoreAccess)
    {
        await WaitUntilAsync(() => ProfileViewer.GetVisualDescendants().OfType<Button>()
            .Any(action => action.IsEffectivelyVisible && Equals(action.Content, "Reload photos")));
        var message = string.Join(" ", VisibleProfileText.Append(StatusMessage));
        Assert.Contains("saved", message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("save again", message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(Window.OwnedWindows);
        restoreAccess();
        UsePhotoControl(Window, VisibleButton(ProfileViewer, "Reload photos"), keyboard: true);
    }
}
