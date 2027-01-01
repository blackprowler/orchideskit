using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    // Discover the command attached to the visible count or the actual picture.
    // The accessible name alone cannot prove which preview a pointer will open.
    private static Control HistoryOpener(Control row, int count, int? preview)
    {
        var countLabel = count == 1 ? "1 photo" : $"{count} photos";
        Control content = preview is int index
            ? EventPictures(row)[index]
            : VisibleLabel(row, countLabel);
        var action = content.GetVisualAncestors().OfType<Control>().Prepend(content)
            .TakeWhile(parent => parent != row).FirstOrDefault(parent => parent.Focusable);
        if (action is null)
            Assert.Fail(preview.HasValue
                ? $"History preview {preview + 1} has no keyboard action."
                : "The History photo count has no keyboard action.");
        Assert.True(action.IsEffectivelyEnabled);
        Assert.False(string.IsNullOrWhiteSpace(AccessibleName(action)));
        return action;
    }

    internal async Task<Vector> EnterHistoryDiaryAsync(HistoryEntry entry, int count, int? preview, bool keyboard)
    {
        await AssertEventPicturesAsync(entry, count);
        var row = EventRow(entry);
        var action = HistoryOpener(row, count, preview);
        var plant = Require(SelectedOrchid);
        ReachPhotoControl(Window, action, keyboard);
        var position = ProfileViewer.Offset;
        if (keyboard)
            Press(Window, PhysicalKey.Space);
        else
            Click(Window, action);
        await WaitUntilAsync(() => !row.IsEffectivelyVisible || Window.OwnedWindows.Count > 0);
        Window.UpdateLayout();
        Assert.Empty(Window.OwnedWindows);
        Assert.Equal(plant, SelectedOrchid);
        Assert.True(OrchidList.IsEffectivelyVisible);
        AssertPlantLabel(ProfileViewer, plant);
        Assert.True(ProfileViewer.IsKeyboardFocusWithin);
        return position;
    }

    internal void AssertDistinctDiaryOpeners(HistoryEntry entry, int count)
    {
        var row = EventRow(entry);
        var names = Enumerable.Range(0, count)
            .Select(index => AccessibleName(HistoryOpener(row, count, index)))
            .Append(AccessibleName(HistoryOpener(row, count, null))).ToArray();
        Assert.Distinct(names);
        Assert.All(names, name => AssertEventNumber(name, entry));
    }

    private Control AlbumChoice(string label)
    {
        var choices = ProfileViewer.GetVisualDescendants().OfType<Control>()
            .Where(item => item.IsEffectivelyVisible && item.Focusable && item is not ItemsControl &&
                AccessibleName(item).StartsWith(label, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (choices.Length == 0)
            Assert.Fail($"The diary has no accessible {label} switch.");
        return Assert.Single(choices);
    }

    internal void SwitchDiaryAlbum(bool toEvents, bool keyboard)
    {
        var plant = Require(SelectedOrchid);
        var target = AlbumChoice(toEvents ? "Event photos" : "Profile photos");
        if (keyboard)
            SwitchAlbumByKeyboard(target, toEvents);
        else
            UsePhotoControl(Window, target, keyboard: false);
        Window.UpdateLayout();
        Assert.Equal(plant, SelectedOrchid);
        AssertPlantLabel(ProfileViewer, plant);
        Assert.True(OrchidList.IsEffectivelyVisible);
        Assert.True(ProfileViewer.IsKeyboardFocusWithin);
    }

    private void SwitchAlbumByKeyboard(Control target, bool toEvents)
    {
        // Separate commands can each be tab stops. A tab strip can instead expose
        // just its selected tab and use Left and Right inside the group.
        var visited = new HashSet<IInputElement?>();
        while (!target.IsFocused && visited.Add(Window.FocusManager?.GetFocusedElement()))
            Press(Window, PhysicalKey.Tab);
        if (!target.IsFocused)
        {
            var current = AlbumChoice(toEvents ? "Profile photos" : "Event photos");
            ReachPhotoControl(Window, current, keyboard: true);
            Press(Window, toEvents ? PhysicalKey.ArrowRight : PhysicalKey.ArrowLeft);
            if (target.IsFocused && target.IsEffectivelyEnabled)
                Press(Window, PhysicalKey.Space);
        }
        else
            UsePhotoControl(Window, target, keyboard: true);
    }

    internal void ScrollProfileToTop()
    {
        ProfileViewer.ScrollToHome();
        Window.UpdateLayout();
    }

    internal async Task ReturnToHistoryAsync(HistoryEntry entry, int count, int? preview, bool keyboard = true)
    {
        // Emptying the album can already have returned to History.
        if (CurrentEventRow(RequireValue(entry.EventId))?.IsEffectivelyVisible != true)
        {
            if (keyboard)
                Press(Window, PhysicalKey.Escape);
            else
                UsePhotoControl(Window, DiaryButton("Back"), keyboard: false);
        }
        await AssertEventPicturesAsync(entry, count);
        var target = count == 0 ? EventAction(entry, "Add photos") : HistoryOpener(EventRow(entry), count, preview);
        Assert.True(target.IsFocused, $"Expected focus on {AccessibleName(target)} on event #{entry.EventId}.");
        Assert.True(target.IsEffectivelyEnabled);
        AssertFullyVisible(target, ProfileViewer);
        AssertInWindow(target);
    }
}
