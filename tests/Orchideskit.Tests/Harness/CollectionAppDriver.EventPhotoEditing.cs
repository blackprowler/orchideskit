using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    internal void AssertDraftCaptions(string present, string absent)
    {
        var labels = VisibleText(EventDialog);
        Assert.Contains(present, labels);
        Assert.DoesNotContain(absent, labels);
    }

    internal async Task RejectChangedEventSourceAsync(string name)
    {
        var editor = EventDialog;
        UsePhotoControl(editor, VisibleButton(editor, "Save changes"), keyboard: false);
        var message = Require(editor.FindControl<TextBlock>("Message"));
        await WaitUntilAsync(() => !editor.IsVisible || VisibleButton(editor, "Cancel").IsEffectivelyEnabled);
        Assert.True(editor.IsVisible);
        Assert.Contains(name, message.Text, StringComparison.Ordinal);
        Assert.Contains("changed", message.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("choose", message.Text, StringComparison.OrdinalIgnoreCase);
        Assert.NotEqual(AutomationLiveSetting.Off, ControlAutomationPeer.CreatePeerForElement(message).GetLiveSetting());
        AssertInsideDialog(editor, message);
    }

    private static TextBox[] EventCaptionFields(Control scope) =>
        scope.GetVisualDescendants().OfType<TextBox>().Where(field => field.IsEffectivelyVisible &&
            AccessibleName(field).StartsWith("Caption", StringComparison.OrdinalIgnoreCase)).ToArray();

    internal async Task StartCaptionEditAsync(HistoryEntry entry, bool keyboard, params string[] captions)
    {
        var action = EventAction(entry, "Edit captions");
        Assert.Contains("Edit captions", AccessibleName(action), StringComparison.OrdinalIgnoreCase);
        UsePhotoControl(Window, action, keyboard);
        await WaitForPhotoDialogAsync(Require(SelectedOrchid));
        AssertNoPhotoDateField(PhotoDialog);
        AssertEventCaptions(captions);
    }

    internal void AssertEventCaptions(params string[] captions)
    {
        var fields = EventCaptionFields(PhotoDialog);
        Assert.Equal(captions, fields.Select(field => field.Text ?? ""));
        Assert.All(fields, field => Assert.True(field.IsEffectivelyEnabled));
        Assert.Distinct(fields.Select(AccessibleName));
        Assert.True(VisibleButton(PhotoDialog, "Cancel").IsEffectivelyEnabled);
    }

    internal void ChangeEventCaption(int index, string caption)
    {
        var field = EventCaptionFields(PhotoDialog)[index];
        ReachPhotoControl(PhotoDialog, field, keyboard: true);
        field.SelectAll();
        if (caption.Length == 0)
            Press(PhotoDialog, PhysicalKey.Backspace);
        else
            PhotoDialog.KeyTextInput(caption);
        Assert.Equal(caption, field.Text ?? "");
    }

    internal async Task FinishCaptionEditAsync(HistoryEntry entry, bool save)
    {
        var dialog = PhotoDialog;
        if (save)
            UsePhotoControl(dialog, VisibleButton(dialog, "Save changes"), keyboard: true);
        else
        {
            dialog.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        }
        await WaitUntilAsync(() => Window.OwnedWindows.Count == 0 && CurrentEventRow(RequireValue(entry.EventId)) is { } row &&
            PhotoButtons(row, "Edit captions").Any(button => button.IsFocused));
        Window.UpdateLayout();
        AssertHistoryFocus(entry, "Edit captions");
        Assert.True(HoldsCollectionLease);
    }

    internal void AssertDraftActionsReachable()
    {
        var editor = EventDialog;
        var note = Require(editor.FindControl<TextBox>("NoteInput"));
        var add = VisibleButton(editor, "Add photos");
        var save = VisibleButton(editor, "Save changes");
        var cancel = VisibleButton(editor, "Cancel");
        var viewer = Require(note.FindAncestorOfType<ScrollViewer>());
        Assert.True(note.Focus(NavigationMethod.Tab));
        editor.UpdateLayout();
        var saveAtStart = save.TranslatePoint(default, editor);
        var cancelAtStart = cancel.TranslatePoint(default, editor);
        Assert.True(viewer.ScrollBarMaximum.Y > 0);
        foreach (var action in DraftRemovals(editor).Prepend(add).Append(save).Append(cancel))
        {
            Press(editor, PhysicalKey.Tab);
            Assert.True(action.IsFocused, $"Expected focus on {AccessibleName(action)}.");
            AssertInsideDialog(editor, action);
            if (action != save && action != cancel)
                AssertFullyVisible(action, viewer);
            Assert.Equal(0, viewer.ScrollBarMaximum.X);
            Assert.Equal(saveAtStart, save.TranslatePoint(default, editor));
            Assert.Equal(cancelAtStart, cancel.TranslatePoint(default, editor));
            AssertInsideDialog(editor, save);
            AssertInsideDialog(editor, cancel);
        }
    }

    internal void AssertHistoryReflow(HistoryEntry first, HistoryEntry second)
    {
        var workspace = Find<Grid>("Workspace");
        var selected = SelectedOrchid;
        var focus = EventAction(first, "Add photos");
        Assert.True(focus.IsFocused);
        foreach (var narrow in new[] { false, true, false })
        {
            workspace.Width = narrow ? 720 : 1280;
            workspace.Height = narrow ? 600 : 800;
            Window.UpdateLayout();
            Assert.Equal(new Size(workspace.Width, workspace.Height), workspace.Bounds.Size);
            Assert.Equal(selected, SelectedOrchid);
            AssertHistoryFocus(first, "Add photos");
            Assert.Empty(EventPictures(EventRow(second)));
            var firstRow = EventRow(first);
            var pictures = EventPictures(firstRow);
            Assert.Equal(6, pictures.Length);
            var firstTop = EventSquare(pictures[0]).Top;
            Assert.Equal(narrow, pictures.Any(image => EventSquare(image).Top > firstTop));
            AssertEventGeometry(first, pictures);
            Assert.False(WindowBounds(firstRow).Intersects(WindowBounds(EventRow(second))));
        }
    }

    private Rect EventSquare(Image image)
    {
        // A portrait may occupy only part of its square frame.
        var frames = image.GetVisualAncestors().OfType<Control>().Prepend(image);
        var square = Require(frames.FirstOrDefault(control => control.Bounds.Size == new Size(64, 64)));
        return WindowBounds(square);
    }

    private void AssertEventGeometry(HistoryEntry entry, Image[] pictures)
    {
        var row = EventRow(entry);
        var rowBounds = WindowBounds(row);
        var anchor = entry.Note.Length > 0
            ? WindowBounds(VisibleLabel(row, entry.Note)).Bottom
            : Math.Max(WindowBounds(VisibleLabel(row, entry.Kind)).Bottom,
                WindowBounds(Assert.Single(row.GetVisualDescendants().OfType<TextBlock>(), label =>
                    label.IsEffectivelyVisible && label.Text?.Contains(entry.DateText, StringComparison.Ordinal) == true)).Bottom);
        var add = WindowBounds(EventAction(entry, "Add photos"));
        var edit = WindowBounds(EventAction(entry, "Edit captions"));
        var counter = VisibleLabel(row, pictures.Length == 1 ? "1 photo" : $"{pictures.Length} photos");
        Assert.True(counter.Bounds.Width > 0 && counter.Bounds.Height > 0);
        Assert.DoesNotContain(counter.TextLayout.TextLines, line => line.HasCollapsed);
        var count = WindowBounds(counter);
        Assert.Equal(0, ProfileViewer.ScrollBarMaximum.X);
        Assert.True(rowBounds.Contains(add) && rowBounds.Contains(edit) && rowBounds.Contains(count));
        Assert.False(add.Intersects(edit) || count.Intersects(add) || count.Intersects(edit));
        var previous = new List<Rect>();
        foreach (var image in pictures)
        {
            var bounds = EventSquare(image);
            Assert.True(rowBounds.Contains(bounds) && bounds.Top >= anchor);
            Assert.True(bounds.Bottom <= Math.Min(count.Top, Math.Min(add.Top, edit.Top)));
            Assert.DoesNotContain(previous, other => other.Intersects(bounds));
            previous.Add(bounds);
        }
    }

    internal async Task CancelFromScrolledHistoryAsync(HistoryEntry entry, string source, bool keyboard)
    {
        var add = EventAction(entry, "Add photos");
        ReachPhotoControl(Window, add, keyboard);
        var position = ProfileViewer.Offset;
        Assert.True(position.Y > 0);
        await ReviewHistoryPhotosAsync(entry, [source], keyboard);
        await FinishEventReviewAsync(0, keyboard);
        await AssertEventPicturesAsync(entry, 1, returnToAction: true);
        Assert.Equal(position, ProfileViewer.Offset);
        Assert.Equal("Vanda", Find<TextBox>("SearchInput").Text);
        Assert.Equal(5L, SelectedOrchid?.Id);
        Press(Window, PhysicalKey.Tab);
        AssertHistoryFocus(entry, "Edit captions");
        Window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.Shift);
        Window.KeyReleaseQwerty(PhysicalKey.Tab, RawInputModifiers.Shift);
        Window.UpdateLayout();
        AssertHistoryFocus(entry, "Add photos");
    }
}
