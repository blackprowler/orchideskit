using System.Reflection;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    private Control ProfilePhotoScope => Find<Control>("PhotoAlbum").IsEffectivelyVisible
        ? Find<Control>("PhotoAlbum") : Find<Control>("ProfileFields");
    private Button AddPhotos => VisibleButton(ProfilePhotoScope, "Add photos");
    private Window PhotoDialog => Assert.Single(Window.OwnedWindows);
    private ItemsControl Album => Assert.Single(NamedLists(Window, "Profile photos"));
    private ScrollViewer AlbumViewer => Require(Album.FindAncestorOfType<ScrollViewer>());
    internal string[] VisibleAlbumText => VisibleText(Find<Control>("ProfileSurface"));
    private Control[] ReviewRows => Assert.Single(NamedLists(PhotoDialog, "Selected photos"))
        .GetRealizedContainers().ToArray();

    // Substitute only the native picker. Check the real profile command before looking for
    // the proposed equivalent of PickBackupPath so a missing action is visible at Red.
    private void StartPhotoPicker(Func<FilePickerOpenOptions, Task<string[]>> pick, bool keyboard = false)
    {
        var action = AddPhotos;
        Assert.True(action.IsEffectivelyEnabled);
        Assert.Contains("Add photos", AccessibleName(action), StringComparison.OrdinalIgnoreCase);
        var property = typeof(MainWindow).GetProperty("PickPhotoPaths",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.True(property?.SetMethod is { IsPublic: true } or { IsAssembly: true },
            "The local picker needs MainWindow.PickPhotoPaths for headless file selection.");
        Require(property).SetValue(Window, pick);
        UsePhotoControl(Window, action, keyboard);
    }

    internal Task ReviewPhotosAsync(params string[] files) => ReviewSelectionAsync(files, keyboard: false);

    private async Task ReviewSelectionAsync(string[] files, bool keyboard)
    {
        var plant = Require(SelectedOrchid);
        var requests = new List<FilePickerOpenOptions>();
        StartPhotoPicker(options =>
        {
            requests.Add(options);
            return Task.FromResult(files);
        }, keyboard);
        await WaitForPhotoDialogAsync(plant);
        var request = Assert.Single(requests);
        Assert.True(request.AllowMultiple);
        Assert.Contains("Profile photos", VisibleText(PhotoDialog));
        var rows = ReviewRows;
        Assert.Equal(files.Length, rows.Length);
        for (var index = 0; index < files.Length; index++)
            Assert.Contains(Path.GetFileName(files[index]), VisibleText(rows[index]));
    }

    private async Task WaitForPhotoDialogAsync(Orchid plant)
    {
        await WaitUntilAsync(() => Window.OwnedWindows.Any(dialog => dialog.IsLoaded));
        var dialog = PhotoDialog;
        dialog.UpdateLayout();
        AssertPlantLabel(dialog, plant);
        Assert.Equal(Window.ActualThemeVariant, dialog.ActualThemeVariant);
        Assert.True(dialog.Bounds.Width <= Window.Bounds.Width && dialog.Bounds.Height <= Window.Bounds.Height);
        Assert.True(VisibleButton(dialog, "Cancel").IsEffectivelyEnabled);
        Assert.True(dialog.IsKeyboardFocusWithin);
        Assert.True(HoldsCollectionLease);
    }

    internal async Task CancelPhotoPickerAsync()
    {
        var picked = false;
        StartPhotoPicker(_ =>
        {
            picked = true;
            return Task.FromResult(Array.Empty<string>());
        });
        await WaitUntilAsync(() => picked && AddPhotos.IsEffectivelyEnabled);
        await AssertPhotoReturnAsync();
        Assert.True(AddPhotos.IsFocused);
    }

    internal async Task FailPhotoPickerAsync()
    {
        StartPhotoPicker(_ => Task.FromException<string[]>(new IOException("Picker unavailable")));
        await AssertPhotoReturnAsync();
        Assert.True(AddPhotos.IsFocused);
        Assert.Contains(VisibleAnnouncements(), notice =>
            notice.Contains("photo", StringComparison.OrdinalIgnoreCase) &&
            notice.Contains("try again", StringComparison.OrdinalIgnoreCase));
    }

    private async Task DismissPhotoDialogAsync(bool escape, bool editing = false)
    {
        var dialog = PhotoDialog;
        if (escape)
        {
            dialog.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        }
        else
            UsePhotoControl(dialog, VisibleButton(dialog, "Cancel"), keyboard: false);
        await AssertPhotoReturnAsync(editing);
    }

    internal async Task CancelPhotosAsync(bool escape = false)
    {
        await DismissPhotoDialogAsync(escape);
        Assert.True(AddPhotos.IsFocused);
    }

    private async Task AssertPhotoReturnAsync(bool editing = false)
    {
        await WaitUntilAsync(() => Window.OwnedWindows.Count == 0 && IsMoreEnabled);
        await Task.Yield();
        Window.UpdateLayout();
        Assert.True(Window.IsVisible);
        Assert.True(HoldsCollectionLease);
        if (editing)
            Assert.True(VisibleButton(Window, BackToProfile).IsEffectivelyEnabled);
        else
            Assert.True(AddPhotos.IsEffectivelyEnabled);
    }

    internal void AssertUnreadablePhoto(int index)
    {
        var row = ReviewRows[index];
        Assert.Contains(VisibleText(row), text => text.Contains("read", StringComparison.OrdinalIgnoreCase) &&
            !text.Contains("ready", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(row.GetVisualDescendants().OfType<TextBox>(), field =>
            field.IsEffectivelyVisible && field.IsEffectivelyEnabled);
    }

    internal void AssertNoPhotoToSave()
    {
        var dialog = PhotoDialog;
        Assert.DoesNotContain(dialog.GetVisualDescendants().OfType<Button>(), action =>
            action.IsEffectivelyVisible && action.IsEffectivelyEnabled && action is not CheckBox &&
            action.Content is string label && (label.StartsWith("Add ", StringComparison.Ordinal) ||
                label.StartsWith("Save", StringComparison.Ordinal)));
        if (!dialog.GetVisualDescendants().OfType<CheckBox>().Any(box => box.IsEffectivelyVisible))
            Assert.Contains(VisibleText(dialog), text => text.Contains("choose", StringComparison.OrdinalIgnoreCase));
    }

    internal void AssertDuplicateChoices(params int[] expected)
    {
        var rows = ReviewRows;
        var duplicates = new List<int>();
        for (var index = 0; index < rows.Length; index++)
        {
            var boxes = rows[index].GetVisualDescendants().OfType<CheckBox>()
                .Where(box => box.IsEffectivelyVisible).ToArray();
            var warning = VisibleText(rows[index]).Any(text =>
                text.Contains("already", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("duplicate", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("repeat", StringComparison.OrdinalIgnoreCase));
            Assert.Equal(warning, boxes.Length != 0);
            if (!warning)
                continue;
            var box = Assert.Single(boxes);
            Assert.Contains("Add anyway", AccessibleName(box), StringComparison.OrdinalIgnoreCase);
            Assert.False(box.IsChecked);
            duplicates.Add(index);
        }
        Assert.Equal(expected, duplicates);
    }

    internal void IncludeDuplicate(int index, bool keyboard = false)
    {
        var box = Assert.Single(ReviewRows[index].GetVisualDescendants().OfType<CheckBox>(),
            check => check.IsEffectivelyVisible);
        UsePhotoControl(PhotoDialog, box, keyboard);
        Assert.True(box.IsChecked);
    }

    private Control PhotoDraftScope(int index) =>
        NamedLists(PhotoDialog, "Selected photos").Any() ? ReviewRows[index] : PhotoDialog;

    private TextBox PhotoField(int index, string label) =>
        Assert.Single(PhotoDraftScope(index).GetVisualDescendants().OfType<TextBox>(), field =>
            field.IsEffectivelyVisible && field.IsEffectivelyEnabled &&
            AccessibleName(field).Contains(label, StringComparison.OrdinalIgnoreCase));

    internal void AssertPhotoDraft(int index, string date, string caption)
    {
        Assert.Equal(date, PhotoField(index, "Date").Text ?? "");
        Assert.Equal(caption, PhotoField(index, "Caption").Text ?? "");
    }

    internal void SetPhotoDraft(int index, string? date = null, string? caption = null)
    {
        if (date is not null)
            PhotoField(index, "Date").Text = date;
        if (caption is not null)
            PhotoField(index, "Caption").Text = caption;
        PhotoDialog.UpdateLayout();
    }

    private Button PhotoSave(int? count) => VisibleButton(PhotoDialog, count switch
    {
        null => "Save changes",
        1 => "Add 1 photo",
        _ => $"Add {count} photos"
    });

    internal async Task AddReviewedPhotosAsync(int count, bool keyboard = false)
    {
        UsePhotoControl(PhotoDialog, PhotoSave(count), keyboard);
        await AssertPhotoReturnAsync();
        Assert.True(AddPhotos.IsFocused);
    }

    internal async Task RejectPhotoSaveAsync(string feedback, int? count = null)
    {
        var dialog = PhotoDialog;
        var action = PhotoSave(count);
        var before = VisibleText(dialog);
        UsePhotoControl(dialog, action, keyboard: false);
        await WaitUntilAsync(() => !dialog.IsVisible || action.IsEffectivelyEnabled);
        Assert.True(dialog.IsVisible, "A rejected save must keep the review or edit open.");
        dialog.UpdateLayout();
        Assert.True(VisibleButton(dialog, "Cancel").IsEffectivelyEnabled);
        var changes = VisibleText(dialog).Except(before).ToArray();
        var error = Assert.Single(changes, text => text.Contains(feedback, StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain("SQLite", error, StringComparison.OrdinalIgnoreCase);
        var label = VisibleLabel(dialog, error);
        AssertInsideDialog(dialog, label);
        var peer = ControlAutomationPeer.CreatePeerForElement(label);
        Assert.Equal(error, peer.GetName());
        Assert.NotEqual(AutomationLiveSetting.Off, peer.GetLiveSetting());
    }

    internal void AssertEmptyProfileAlbum()
    {
        Assert.True(AddPhotos.IsEffectivelyEnabled);
        Assert.DoesNotContain(NamedLists(Window, "Profile photos"), list => list.ItemCount > 0);
        Assert.DoesNotContain(ProfileViewer.GetVisualDescendants().OfType<Button>(), action =>
            action.IsEffectivelyVisible && Equals(action.Content, "Edit photo"));
    }

    internal async Task AssertAlbumAsync(params (string Date, string Caption)[] expected)
    {
        await EnterProfileAlbumAsync(keyboard: false);
        await AssertOpenAlbumAsync(expected);
    }

    internal async Task AssertOpenAlbumAsync(params (string Date, string Caption)[] expected)
    {
        Assert.Contains("Profile photos", Find<Control>("ProfileSurface").GetVisualDescendants().OfType<ItemsControl>()
            .Select(list => AutomationProperties.GetName(list)));
        await WaitForDiaryAsync(expected.Length);
        var startingIndex = DiaryDates.SelectedIndex;
        var ids = new List<long>();
        var names = new List<string>();
        var mains = new List<long>();
        for (var index = 0; index < expected.Length; index++)
        {
            SelectDiaryIndex(index, keyboard: true);
            var (date, caption) = expected[index];
            await SelectedPreviewAsync();
            AssertDiaryText(date, caption);
            var main = SelectedEntryIsMain;
            AssertDiaryActions(SelectedPhotoId, main);
            if (main)
                mains.Add(SelectedPhotoId);
            var edit = EditPhotoAction(index);
            Assert.True(edit.IsEffectivelyEnabled);
            ids.Add(SelectedPhotoId);
            names.Add(AccessibleName(edit));
        }
        Assert.Distinct(ids);
        Assert.Distinct(names);
        Assert.Single(mains);
        SelectDiaryIndex(startingIndex, keyboard: true);
        await SelectedPreviewAsync();
        // ViewPhotosActionAsync checks Add photos on the profile before entering the album.
        Assert.True(VisibleButton(Window, BackToProfile).IsEffectivelyEnabled);
    }

    private Button EditPhotoAction(int index)
    {
        Assert.Equal(index, DiaryDates.SelectedIndex);
        return PhotoCommand(SelectedPhotoId, "Edit photo");
    }

    internal async Task EditPhotoAsync(int index, bool keyboard = false)
    {
        var plant = Require(SelectedOrchid);
        SelectDiaryIndex(index, keyboard);
        var edit = EditPhotoAction(index);
        Assert.Contains("Edit photo", AccessibleName(edit), StringComparison.OrdinalIgnoreCase);
        UsePhotoControl(Window, edit, keyboard);
        await WaitForPhotoDialogAsync(plant);
    }

    internal async Task SavePhotoChangesAsync(bool keyboard = false)
    {
        UsePhotoControl(PhotoDialog, PhotoSave(null), keyboard);
        await AssertPhotoReturnAsync(editing: true);
        await WaitUntilAsync(() => PhotoButtons(ProfileViewer, "Edit photo").Any(action => action.IsFocused));
    }

    internal void AssertPhotoEditFocused(int index)
    {
        var edit = EditPhotoAction(index);
        Assert.True(edit.IsFocused);
        AssertFullyVisible(edit, AlbumViewer);
        AssertInWindow(edit);
    }

    internal Task RecordBloomAfterPhotosAsync(string date, string note)
    {
        VisibleButton(ProfileViewer, "Add event").BringIntoView();
        Window.UpdateLayout();
        return AddTimelineEventAsync("Bloom", date, note);
    }
}
