using System.Reflection;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    // Install the existing picker before the editor opens, in case it captures the owner's picker.
    // The test supplies paths only. The real commands do the review, attachment and save.
    private readonly List<FilePickerOpenOptions> _eventPhotoRequests = [];
    private Task<string[]> _eventSelection = Task.FromResult(Array.Empty<string>());

    internal int EventPhotoPickerRequests => _eventPhotoRequests.Count;

    private void InstallEventPhotoPicker()
    {
        var property = Require(typeof(MainWindow).GetProperty("PickPhotoPaths",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance));
        Func<FilePickerOpenOptions, Task<string[]>> choose = options =>
        {
            _eventPhotoRequests.Add(options);
            return _eventSelection;
        };
        property.SetValue(Window, choose);
    }

    internal void BeginPhotographedEvent(HistoryEntry draft)
    {
        InstallEventPhotoPicker();
        OpenTimelineEvent(Require(SelectedOrchid));
        FillSession(draft);
        AssertSessionDraft(draft);
    }

    // Only the existing shared review's accessible list and commands are bound here.
    // A review opened from the editor may belong to that editor instead of the workspace.
    private IEnumerable<Window> EventReviews() =>
        Window.OwnedWindows.Concat(Window.OwnedWindows.SelectMany(owner => owner.OwnedWindows))
            .Where(dialog => dialog.IsLoaded && NamedLists(dialog, "Selected photos").Any());

    private Window EventReview => Assert.Single(EventReviews());

    private static Control EventFileRow(Window review, string path) =>
        Assert.Single(Assert.Single(NamedLists(review, "Selected photos")).GetRealizedContainers(),
            row => VisibleText(row).Contains(Path.GetFileName(path), StringComparer.Ordinal));

    private async Task ChooseEventFilesAsync(HistoryEntry? saved, string[] paths, bool keyboard, Orchid? recipient = null)
    {
        if (saved is not null)
            InstallEventPhotoPicker();
        var owner = saved is null ? EventDialog : Window;
        var scope = recipient is null ? owner : RecipientRow(recipient);
        var action = saved is null ? VisibleButton(scope, "Add photos") : EventAction(saved, "Add photos");
        Assert.Contains("Add photos", AccessibleName(action), StringComparison.OrdinalIgnoreCase);
        var requestsBefore = EventPhotoPickerRequests;
        _eventSelection = Task.FromResult(paths);
        UsePhotoControl(owner, action, keyboard);
        await WaitUntilAsync(() => EventPhotoPickerRequests > requestsBefore);
        if (paths.Length == 0)
        {
            await WaitUntilAsync(() => action.IsEffectivelyEnabled && action.IsFocused);
            Assert.Empty(EventReviews());
        }
        else
        {
            await WaitForEventReviewAsync(paths, recipient);
        }
        Assert.True(Assert.Single(_eventPhotoRequests.Skip(requestsBefore)).AllowMultiple);
    }

    private async Task WaitForEventReviewAsync(string[] paths, Orchid? recipient = null)
    {
        await WaitUntilAsync(() => EventReviews().Any());
        var review = EventReview;
        review.UpdateLayout();
        AssertPlantLabel(review, recipient ?? Require(SelectedOrchid));
        Assert.Contains(VisibleText(review), label => label.Contains("Event photos", StringComparison.Ordinal));
        Assert.True(review.IsKeyboardFocusWithin);
        Assert.True(HoldsCollectionLease);
        AssertNoPhotoDateField(review);
        var rows = Assert.Single(NamedLists(review, "Selected photos")).GetRealizedContainers().ToArray();
        Assert.Equal(paths.Length, rows.Length);
        for (var index = 0; index < paths.Length; index++)
            Assert.Contains(Path.GetFileName(paths[index]), VisibleText(rows[index]));
    }

    private static void AssertNoPhotoDateField(Window review)
    {
        Assert.DoesNotContain(review.GetVisualDescendants().OfType<TextBox>(), field =>
            field.IsEffectivelyVisible && AccessibleName(field).StartsWith("Date", StringComparison.OrdinalIgnoreCase));
        Assert.Empty(PhotoButtons(review, "Calendar"));
    }

    internal Task ReviewDraftPhotosAsync(params string[] paths) =>
        ChooseEventFilesAsync(null, paths, keyboard: false);

    internal Task ReviewHistoryPhotosAsync(HistoryEntry entry, string[] paths, bool keyboard = false) =>
        ChooseEventFilesAsync(entry, paths, keyboard);

    internal Task CancelEventPickerAsync(HistoryEntry? entry = null) =>
        ChooseEventFilesAsync(entry, [], keyboard: true);

    internal void AssertUnreadableEventFile(string path, bool onlyFile = false)
    {
        var review = EventReview;
        var row = EventFileRow(review, path);
        Assert.DoesNotContain(row.GetVisualDescendants().OfType<TextBox>(), field =>
            field.IsEffectivelyVisible && field.IsEffectivelyEnabled);
        Assert.Contains(VisibleText(row), text => text.Contains("read", StringComparison.OrdinalIgnoreCase)
            && !text.Contains("ready", StringComparison.OrdinalIgnoreCase));
        if (onlyFile)
        {
            Assert.DoesNotContain(review.GetVisualDescendants().OfType<Button>(), button =>
                button.IsEffectivelyVisible && button.IsEffectivelyEnabled && button is not CheckBox &&
                button.Content is string text && text.StartsWith("Add ", StringComparison.Ordinal));
            Assert.Contains(VisibleText(review), text => text.Contains("choose", StringComparison.OrdinalIgnoreCase));
        }
    }

    internal void AssertEventRepeat(string path, bool include)
    {
        var review = EventReview;
        var row = EventFileRow(review, path);
        Assert.Contains(VisibleText(row), text => text.Contains("already", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("duplicate", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("repeat", StringComparison.OrdinalIgnoreCase));
        var box = Assert.Single(row.GetVisualDescendants().OfType<CheckBox>(), check => check.IsEffectivelyVisible);
        Assert.Contains("Add anyway", AccessibleName(box), StringComparison.OrdinalIgnoreCase);
        Assert.False(box.IsChecked);
        if (include)
        {
            UsePhotoControl(review, box, keyboard: false);
            Assert.True(box.IsChecked);
        }
    }

    internal void AssertNoEventRepeat(string path)
    {
        var row = EventFileRow(EventReview, path);
        Assert.DoesNotContain(row.GetVisualDescendants().OfType<CheckBox>(), check => check.IsEffectivelyVisible);
        Assert.DoesNotContain(VisibleText(row), text => text.Contains("already", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("duplicate", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("repeat", StringComparison.OrdinalIgnoreCase));
    }

    internal void CaptionEventFile(string path, string caption)
    {
        var review = EventReview;
        var field = Assert.Single(EventCaptionFields(EventFileRow(review, path)));
        Assert.True(field.IsEffectivelyEnabled);
        Assert.Equal("", field.Text ?? "");
        ReachPhotoControl(review, field, keyboard: true);
        review.KeyTextInput(caption);
        Assert.Equal(caption, field.Text);
    }

    internal async Task FinishEventReviewAsync(int accepted, bool keyboard = false)
    {
        var review = EventReview;
        var label = accepted switch
        {
            0 => "Cancel",
            1 => "Add 1 photo",
            _ => $"Add {accepted} photos"
        };
        UsePhotoControl(review, VisibleButton(review, label), keyboard);
        await WaitUntilAsync(() => !review.IsVisible);
        Window.UpdateLayout();
    }

    private static Image[] EventPictures(Control scope) =>
        scope.GetVisualDescendants().OfType<Image>().Where(image => image.IsEffectivelyVisible &&
            image.Source is not null && image.Bounds.Width > 0 && image.Bounds.Height > 0).ToArray();

    private static Button[] DraftRemovals(Window editor) => PhotoButtons(editor, "Remove from draft").ToArray();

    internal async Task AssertEventAssignmentsAsync(HistoryEntry draft, int count)
    {
        var editor = EventDialog;
        await WaitUntilAsync(() =>
        {
            editor.UpdateLayout();
            return VisibleButton(editor, "Add photos").IsEffectivelyEnabled && EventPictures(editor).Length == count;
        });
        AssertPlantLabel(editor, Require(SelectedOrchid));
        AssertSessionDraft(draft);
        var removals = DraftRemovals(editor);
        Assert.Equal(count, removals.Length);
        Assert.Distinct(removals.Select(AccessibleName));
        Assert.All(removals, button =>
        {
            Assert.True(button.IsEffectivelyEnabled);
            Assert.Contains("Remove from draft", AccessibleName(button), StringComparison.OrdinalIgnoreCase);
        });
        var counts = VisibleText(editor).Where(label => label.EndsWith(" in this draft", StringComparison.Ordinal));
        if (count == 0)
            Assert.Empty(counts);
        else
            Assert.Equal(count == 1 ? "1 photo in this draft" : $"{count} photos in this draft", Assert.Single(counts));
        foreach (var label in new[] { "Save changes", "Cancel" })
            AssertInsideDialog(editor, VisibleButton(editor, label));
    }

    internal void RemoveDraftPicture(int index, bool keyboard)
    {
        var editor = EventDialog;
        var before = DraftRemovals(editor);
        UsePhotoControl(editor, before[index], keyboard);
        var after = DraftRemovals(editor);
        Assert.Equal(before.Length - 1, after.Length);
        var focused = Assert.Single(after.Append(VisibleButton(editor, "Add photos")), button => button.IsFocused);
        AssertInsideDialog(editor, focused);
        if (focused.FindAncestorOfType<ScrollViewer>() is { } viewer)
            AssertFullyVisible(focused, viewer);
    }

    private Control? CurrentEventRow(long eventId)
    {
        var entry = TimelineEntries.SingleOrDefault(item => item.EventId == eventId);
        return entry is null ? null : Find<ItemsControl>("Timeline").ContainerFromItem(entry);
    }

    private Control EventRow(HistoryEntry entry) => Require(CurrentEventRow(RequireValue(entry.EventId)));

    private Button EventAction(HistoryEntry entry, string label) => VisibleButton(EventRow(entry), label);

    internal async Task AssertEventPicturesAsync(HistoryEntry entry, int count, bool returnToAction = false)
    {
        var id = RequireValue(entry.EventId);
        await WaitForTimelineLoadedAsync();
        if (CurrentEventRow(id) is { } initial)
            VisibleButton(initial, "Add photos");
        await WaitUntilAsync(() =>
        {
            Window.UpdateLayout();
            return CurrentEventRow(id) is { } row && EventPictures(row).Length == count &&
                (!returnToAction || PhotoButtons(row, "Add photos").Any(button => button.IsFocused));
        });
        var current = EventRow(entry);
        Assert.Equal(entry, Assert.Single(TimelineEntries, item => item.EventId == id));
        AssertEventDetails(current, entry);
        var add = VisibleButton(current, "Add photos");
        Assert.True(add.IsEffectivelyEnabled);
        Assert.True(VisibleButton(current, "Edit").IsEffectivelyEnabled);
        if (returnToAction)
            AssertHistoryFocus(entry, "Add photos");
        if (count == 0)
        {
            Assert.Empty(PhotoButtons(current, "Edit captions"));
            Assert.DoesNotContain(VisibleText(current), label => label == "1 photo" ||
                label.EndsWith(" photos", StringComparison.Ordinal) && char.IsDigit(label[0]));
            return;
        }

        Assert.True(VisibleButton(current, "Edit captions").IsEffectivelyEnabled);
        AssertEventGeometry(entry, EventPictures(current));
    }

    private void AssertHistoryFocus(HistoryEntry entry, string label)
    {
        var action = EventAction(entry, label);
        Assert.True(action.IsFocused);
        AssertFullyVisible(action, ProfileViewer);
        AssertInWindow(action);
    }

    internal void AssertDistinctPhotoTargets(HistoryEntry first, HistoryEntry second)
    {
        foreach (var entry in new[] { first, second })
        {
            var row = EventRow(entry);
            var expected = $"#{RequireValue(entry.EventId)}";
            AssertNumber(string.Join(" ", VisibleText(row)));
            foreach (var action in row.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible))
                AssertNumber(AccessibleName(action));

            void AssertNumber(string text)
            {
                var words = PhotoWords(text);
                var index = Array.FindIndex(words, word => word.Equals("Event", StringComparison.OrdinalIgnoreCase));
                Assert.True(index >= 0 && index + 1 < words.Length, $"Missing Event {expected} in {text}.");
                Assert.Equal(expected, words[index + 1]);
                Assert.Single(words, word => word.StartsWith('#'));
            }
        }
        Assert.NotEqual(AccessibleName(EventAction(first, "Add photos")), AccessibleName(EventAction(second, "Add photos")));
    }

    internal void AssertAutomaticHistoryReadOnly()
    {
        var automatic = TimelineEntries.Where(entry => entry.EventId is null).ToArray();
        Assert.Contains(automatic, entry => entry.Kind == "Restored");
        Assert.Contains(automatic, entry => entry.Kind.StartsWith("Archived:", StringComparison.Ordinal));
        foreach (var entry in automatic)
        {
            var row = Assert.Single(Find<ItemsControl>("Timeline").GetRealizedContainers(),
                item => ReferenceEquals(item.DataContext, entry));
            Assert.DoesNotContain(row.GetVisualDescendants().OfType<Button>(), action => action.IsEffectivelyVisible);
            Assert.Empty(EventPictures(row));
        }
    }
}
