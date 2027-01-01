using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    private const string ManagePictures = "Manage photos";
    private const string MovePicture = "Move photo";

    private static ListBox CorrectionList(Window dialog)
    {
        var list = Assert.Single(dialog.GetVisualDescendants().OfType<ListBox>(), item => item.IsEffectivelyVisible);
        Assert.False(string.IsNullOrWhiteSpace(AccessibleName(list)));
        return list;
    }

    private static Control SelectedCorrectionRow(ListBox list) => Require(list.ContainerFromIndex(list.SelectedIndex));

    internal async Task<Vector> ManageEventPhotosAsync(HistoryEntry source, int count, bool keyboard = false)
    {
        await WaitForTimelineLoadedAsync();
        var action = EventAction(source, ManagePictures);
        Assert.Contains(ManagePictures, AccessibleName(action), StringComparison.OrdinalIgnoreCase);
        InstallEventPhotoPicker();
        ReachPhotoControl(Window, action, keyboard);
        var position = ProfileViewer.Offset;
        if (keyboard)
        {
            Window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.Shift);
            Window.KeyReleaseQwerty(PhysicalKey.Tab, RawInputModifiers.Shift);
            AssertHistoryFocus(source, "Edit captions");
            Press(Window, PhysicalKey.Tab);
            AssertHistoryFocus(source, ManagePictures);
        }
        UsePhotoControl(Window, action, keyboard);
        await WaitForPhotoDialogAsync(Require(SelectedOrchid));
        var manager = PhotoDialog;
        AssertEventDetails(manager, source);
        AssertEventNumber(string.Join(" ", VisibleText(manager)), source);
        var list = CorrectionList(manager);
        Assert.Equal(count, list.ItemCount);
        Assert.Equal(0, list.SelectedIndex);
        Assert.True(SelectedCorrectionRow(list).IsKeyboardFocusWithin);
        Assert.DoesNotContain(manager.GetVisualDescendants().OfType<TextBox>(),
            field => field.IsEffectivelyVisible && !field.IsReadOnly);
        Assert.Empty(PhotoButtons(manager, ChooseMain));
        Assert.Empty(PhotoButtons(manager, "Edit photo"));
        AssertCorrectionActions(manager);
        return position;
    }

    private static void AssertEventNumber(string text, HistoryEntry entry) =>
        Assert.Matches($@"(?i)\bevent\s*#{RequireValue(entry.EventId)}\b", text);

    private static void AssertCorrectionActions(Window manager)
    {
        var actions = new[] { MovePicture, ReplacePicture, RemovePicture };
        var previous = default(Rect);
        foreach (var label in actions)
        {
            var button = VisibleButton(manager, label);
            Assert.Contains(label, AccessibleName(button), StringComparison.OrdinalIgnoreCase);
            AssertInsideDialog(manager, button);
            var bounds = new Rect(RequireValue(button.TranslatePoint(default, manager)), button.Bounds.Size);
            Assert.True(previous.Bottom <= bounds.Top || previous.Right < bounds.Left);
            Assert.Null(button.FindAncestorOfType<ListBoxItem>());
            previous = bounds;
        }
    }

    internal void AssertPhotoManagerOrder()
    {
        var manager = PhotoDialog;
        foreach (var label in new[] { MovePicture, ReplacePicture, RemovePicture })
        {
            Press(manager, PhysicalKey.Tab);
            var action = VisibleButton(manager, label);
            Assert.True(action.IsFocused, $"Expected Tab to reach {label}.");
            AssertInsideDialog(manager, action);
        }
    }

    internal void AssertNoPhotoManager(HistoryEntry entry) =>
        Assert.Empty(PhotoButtons(EventRow(entry), ManagePictures));

    internal void AssertNoMoveDestination()
    {
        var manager = PhotoDialog;
        Assert.False(VisibleButton(manager, MovePicture).IsEffectivelyEnabled);
        Assert.True(VisibleButton(manager, ReplacePicture).IsEffectivelyEnabled);
        Assert.True(VisibleButton(manager, RemovePicture).IsEffectivelyEnabled);
        Assert.Contains(VisibleText(manager), text =>
            text.Contains("event", StringComparison.OrdinalIgnoreCase) &&
            (text.Contains("another", StringComparison.OrdinalIgnoreCase) ||
             text.Contains("other", StringComparison.OrdinalIgnoreCase)));
    }

    private static void SelectCorrectionRow(Window dialog, ListBox list, int index, bool keyboard)
    {
        Assert.InRange(index, 0, list.ItemCount - 1);
        if (keyboard)
        {
            var visited = new HashSet<IInputElement?>();
            while (!list.IsKeyboardFocusWithin && visited.Add(dialog.FocusManager?.GetFocusedElement()))
                Press(dialog, PhysicalKey.Tab);
            Assert.True(list.IsKeyboardFocusWithin);
            if (list.SelectedIndex < 0)
                Press(dialog, PhysicalKey.Home);
            var steps = index - list.SelectedIndex;
            for (var n = 0; n < Math.Abs(steps); n++)
                Press(dialog, steps > 0 ? PhysicalKey.ArrowDown : PhysicalKey.ArrowUp);
        }
        else
        {
            list.ScrollIntoView(index);
            Dispatcher.UIThread.RunJobs();
            dialog.UpdateLayout();
            Click(dialog, Require(list.ContainerFromIndex(index)));
        }
        Dispatcher.UIThread.RunJobs();
        dialog.UpdateLayout();
        Assert.Equal(index, list.SelectedIndex);
        var row = SelectedCorrectionRow(list);
        if (keyboard)
            Assert.True(row.IsKeyboardFocusWithin);
        AssertInsideDialog(dialog, row);
        var viewport = Require(row.FindAncestorOfType<ScrollViewer>());
        Assert.Equal(0, viewport.ScrollBarMaximum.X);
        AssertFullyVisible(row, viewport);
    }

    internal async Task SelectManagedPhotoAsync(int index, long id, string caption, bool keyboard = false)
    {
        var manager = PhotoDialog;
        var list = CorrectionList(manager);
        SelectCorrectionRow(manager, list, index, keyboard);
        var row = SelectedCorrectionRow(list);
        AssertManagedIdentity(row, id);
        if (caption.Length > 0)
            Assert.Contains(caption, string.Join(" ", VisibleText(row)), StringComparison.Ordinal);
        await WaitUntilAsync(() =>
        {
            manager.UpdateLayout();
            return EventPictures(row).Length == 1;
        });
        AssertInsideDialog(manager, Assert.Single(EventPictures(row)));
    }

    private static void AssertManagedIdentity(Control row, long id)
    {
        Assert.Matches($@"#{id}\b", string.Join(" ", VisibleText(row)));
        Assert.Matches($@"#{id}\b", AccessibleName(row));
    }

    internal void AssertCorrectionPixels(string quadrants, bool confirmation)
    {
        Control scope = confirmation ? CorrectionStep : SelectedCorrectionRow(CorrectionList(PhotoDialog));
        var image = Assert.Single(EventPictures(scope));
        var size = Assert.IsAssignableFrom<Bitmap>(image.Source).PixelSize;
        AssertDisplayedPicture(image, size.Width, size.Height, quadrants);
    }

    internal async Task CancelPhotoManagerAsync(HistoryEntry source, bool keyboard = false)
    {
        CancelCorrection(PhotoDialog, keyboard);
        await FinishPictureChangeAsync();
        AssertHistoryFocus(source, ManagePictures);
    }

    internal void AssertHistoryPosition(Vector position)
    {
        Assert.True(position.Y > 0);
        Assert.Equal(position, ProfileViewer.Offset);
        Assert.Equal("Vanda", Find<TextBox>("SearchInput").Text);
        Assert.Equal(5L, SelectedOrchid?.Id);
    }

    // Keep an assertion failure in a nested confirmation from being masked by owner-close protection.
    internal async Task DismissEventPhotoWindowsAsync()
    {
        // Move has its own Cancel level inside the manager. A child confirmation also
        // leaves its owner disabled until the dialog continuation has resumed.
        await WaitUntilAsync(() =>
        {
            if (Window.OwnedWindows.Count == 0)
                return Find<Control>("Workspace").IsEnabled;

            var dialog = CorrectionStep;
            if (dialog.IsVisible && dialog.IsLoaded &&
                PhotoButtons(dialog, "Cancel").Any(button => button.IsEffectivelyEnabled))
                CancelCorrection(dialog, keyboard: true);
            return false;
        });
    }
}
