using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using Xunit;
using IconPath = Avalonia.Controls.Shapes.Path;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    private const string RecentlyRemoved = "Recently removed";
    private const string RecordedEvents = "Recorded events";

    public void AssertRecentlyRemovedAvailable()
    {
        var action = VisibleButton(Window, RecentlyRemoved);
        AssertInWindow(action);
        Assert.True(action.IsEffectivelyEnabled);
        Assert.Contains(RecentlyRemoved, AccessibleName(action), StringComparison.OrdinalIgnoreCase);
    }

    public void AssertNoRecordedEvents()
    {
        Assert.Equal("Activity", CurrentSection);
        Assert.False(HasActivityRows());
        Assert.Contains(NoEvents, VisibleText(Window));
        Assert.False(HasReloadAction());
        AssertRecentlyRemovedAvailable();
        AssertNoEnabledAction("Remove");
    }

    public void AssertNoEnabledAction(string label) =>
        Assert.DoesNotContain(Window.GetVisualDescendants().OfType<Button>(), b =>
            b.IsEffectivelyVisible && b.IsEffectivelyEnabled && Equals(b.Content, label));

    public async Task OpenRecentlyRemovedAsync(bool byKeyboard = false)
    {
        AssertRecentlyRemovedAvailable();
        ActivateAction(Window, RecentlyRemoved, byKeyboard);
        await WaitUntilAsync(() => HasRemovedRows() || HasEmptyRemovalMessage() || HasReloadAction());
        SettleActivity();
        Assert.Equal("Activity", CurrentSection);
        Assert.False(HasReloadAction());
        Assert.False(HasActivityRows());
        AssertInWindow(VisibleButton(Window, RecordedEvents));
    }

    private bool HasRemovedRows() => NamedLists(Window, RecentlyRemoved).Any(list => list.ItemCount > 0);

    private bool HasEmptyRemovalMessage() => VisibleText(Window).Any(line =>
        line.Contains("removed", StringComparison.OrdinalIgnoreCase) &&
        (line.Contains("no ", StringComparison.OrdinalIgnoreCase) ||
            line.Contains("nothing", StringComparison.OrdinalIgnoreCase)));

    public void AssertNothingRemoved()
    {
        Assert.False(HasRemovedRows());
        Assert.True(HasEmptyRemovalMessage());
        AssertNoEnabledAction("Restore");
    }

    public async Task ShowRecordedEventsAsync(bool byKeyboard = false)
    {
        if (!HasActivityRows())
        {
            ActivateAction(Window, RecordedEvents, byKeyboard);
            await WaitUntilAsync(HasActivityRows);
            SettleActivity();
        }
        AssertRecentlyRemovedAvailable();
        Assert.False(HasRemovedRows());
    }

    private ItemsControl RemovedList => Assert.Single(NamedLists(Window, RecentlyRemoved));

    public int RemovedCount => RemovedList.ItemCount;

    public void AssertRemovedEntry(int index, Orchid plant, HistoryEntry entry)
    {
        var list = Assert.IsAssignableFrom<ListBox>(RemovedList);
        list.ScrollIntoView(index);
        SettleActivity();
        var row = Require(list.ContainerFromIndex(index));
        AssertPlantLabel(row, plant);
        Assert.Contains(plant.Name, AccessibleName(row));
        Assert.Contains($"#{plant.Id}", AccessibleName(row));
        AssertEventDetails(row, entry);
    }

    public void SelectRemovedEntry(int index, Orchid plant, HistoryEntry entry, bool byKeyboard = false)
    {
        AssertRemovedEntry(index, plant, entry);
        var list = Assert.IsAssignableFrom<ListBox>(RemovedList);
        var row = Require(list.ContainerFromIndex(index));
        if (byKeyboard)
        {
            TabDirectlyTo(() => list.IsKeyboardFocusWithin, backwards: false);
            Press(Window, PhysicalKey.Home);
            for (var i = 0; i < index; i++)
                Press(Window, PhysicalKey.ArrowDown);
            Assert.True(row.IsKeyboardFocusWithin);
            AssertFullyVisible(row, Require(row.FindAncestorOfType<ScrollViewer>()));
        }
        else
            Click(Window, row);
        Assert.Equal(index, list.SelectedIndex);
        AssertNoEnabledAction("Edit");
        AssertNoEnabledAction("Select entries");
        AssertNoEnabledAction("Remove");
        AssertNoEnabledAction("Add child");
        AssertInWindow(VisibleButton(Window, "Restore"));
    }

    public void PreviewRemoval(Orchid plant, HistoryEntry entry, bool byKeyboard = false)
    {
        AssertRecentlyRemovedAvailable();
        AssertInWindow(VisibleButton(Window, "Remove"));
        ActivateAction(Window, "Remove", byKeyboard);
        AssertChangePreview("Remove", plant, entry);
        Assert.Contains(RecentlyRemoved, BatchPreview, StringComparison.OrdinalIgnoreCase);
    }

    public void PreviewRestoration(Orchid plant, HistoryEntry entry, bool byKeyboard = false)
    {
        ActivateAction(Window, "Restore", byKeyboard);
        AssertChangePreview("Restore", plant, entry);
    }

    public async Task CancelEventChangeAsync(bool byKeyboard)
    {
        if (byKeyboard)
        {
            await CancelEventAsync();
            return;
        }

        var dialog = EventDialog;
        ActivateAction(dialog, "Cancel", byKeyboard: false);
        await WaitUntilAsync(() => !dialog.IsVisible);
        SettleActivity();
        Assert.Empty(Window.OwnedWindows);
    }

    private static void AssertEventDetails(Control scope, HistoryEntry entry)
    {
        var text = string.Join("\n", VisibleText(scope));
        Assert.Contains(entry.Kind, text);
        Assert.Contains(entry.DateText, text);
        Assert.Contains(entry.Note, text);
        if (entry.Fertilizer.Length != 0)
            Assert.Contains(entry.Fertilizer, text);
    }

    private void AssertChangePreview(string verb, Orchid plant, HistoryEntry entry)
    {
        EventDialog.UpdateLayout();
        AssertPlantLabel(EventDialog, plant);
        AssertEventDetails(EventDialog, entry);
        Assert.True(VisibleButton(EventDialog, "Cancel").IsEffectivelyEnabled);
        var apply = ConfirmationAction();
        Assert.StartsWith(verb, AccessibleName(apply), StringComparison.OrdinalIgnoreCase);
        Assert.True(apply.IsEffectivelyEnabled);
        if (verb == "Remove")
        {
            Assert.False(apply.IsDefault);
            Assert.False(apply.IsFocused);
        }
    }

    private static bool IsChangeAction(Button button) =>
        button.IsEffectivelyVisible && button.Content is string label &&
        (label.StartsWith("Remove", StringComparison.Ordinal) || label.StartsWith("Restore", StringComparison.Ordinal));

    private Button ConfirmationAction() =>
        Assert.Single(EventDialog.GetVisualDescendants().OfType<Button>(), IsChangeAction);

    public void TryRemovingLinkedDivision()
    {
        AssertRecentlyRemovedAvailable();
        ActivateAction(Window, "Remove", byKeyboard: false);
        EventDialog.UpdateLayout();
    }

    public void AssertDivisionProtected(params Orchid[] children)
    {
        var text = BatchPreview;
        Assert.Contains("division", text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("child", text, StringComparison.OrdinalIgnoreCase);
        Assert.Matches("(?i)(no entr(y was|ies were)|nothing was|entry was not) removed", text);
        var visible = EventDialog.GetVisualDescendants().OfType<Control>().Where(c => c.IsEffectivelyVisible).ToArray();
        Assert.Contains(visible, c => c is IconPath or PathIcon &&
            c.FindAncestorOfType<Button>() is null && c.Bounds.Width > 0 && c.Bounds.Height > 0);
        var emphasized = visible.OfType<TextBlock>()
            .Where(t => (int)t.FontWeight >= (int)FontWeight.SemiBold).Select(t => t.Text).ToArray();
        foreach (var child in children)
        {
            AssertPlantLabel(EventDialog, child);
            Assert.Contains(emphasized, label => label == child.Name || label == $"{child.Name} #{child.Id}");
            Assert.Contains(emphasized, label => label == $"#{child.Id}" || label == $"{child.Name} #{child.Id}");
        }
        Assert.DoesNotContain(visible.OfType<Button>(), b => IsChangeAction(b) && b.IsEffectivelyEnabled);
    }

    public async Task ExpectEventChangeFailureAsync(string feedback)
    {
        var dialog = EventDialog;
        var apply = ConfirmationAction();
        var cancel = VisibleButton(dialog, "Cancel");
        var preview = BatchPreview;
        Click(dialog, apply);
        await WaitUntilAsync(() => !dialog.IsVisible || BatchPreview != preview &&
            cancel.IsEffectivelyVisible && cancel.IsEffectivelyEnabled);
        Assert.True(dialog.IsVisible);
        dialog.UpdateLayout();
        Assert.Contains(feedback, BatchPreview, StringComparison.OrdinalIgnoreCase);
    }

    public void AssertRetryTargets(Orchid plant, HistoryEntry entry)
    {
        AssertPlantLabel(EventDialog, plant);
        AssertEventDetails(EventDialog, entry);
        Assert.True(ConfirmationAction().IsEffectivelyEnabled);
    }

    public async Task ConfirmEventChangeAsync(bool byKeyboard = false, bool repeatDuringSave = false,
        Action? onClosing = null)
    {
        var dialog = EventDialog;
        if (onClosing is not null)
            dialog.Closing += (_, _) => onClosing();
        var apply = ConfirmationAction();
        var label = Assert.IsType<string>(apply.Content);
        if (byKeyboard || repeatDuringSave)
        {
            // Hold the writer across key release and any duplicate click or close request.
            using var writer = Connection(DatabasePath);
            await writer.OpenAsync();
            using var transaction = await writer.BeginTransactionAsync();
            ActivateAction(dialog, label, byKeyboard);
            if (repeatDuringSave)
            {
                Assert.False(apply.IsEffectivelyEnabled);
                Click(dialog, apply);
                dialog.Close();
                Assert.True(dialog.IsVisible);
            }
            await transaction.RollbackAsync();
        }
        else
            ActivateAction(dialog, label, byKeyboard);
        await WaitUntilAsync(() => !dialog.IsVisible);
        await Task.Yield();
        await WaitUntilAsync(onClosing is null ? HasLoadedEventView : HasReloadAction);
        SettleActivity();
        Assert.Equal("Activity", CurrentSection);
    }

    private bool HasLoadedEventView() =>
        HasActivityRows() || HasRemovedRows() || VisibleText(Window).Contains(NoEvents) || HasEmptyRemovalMessage();

    public async Task ReloadAfterEventChangeAsync(bool restoring)
    {
        Assert.False(HasActivityRows());
        Assert.False(HasRemovedRows());
        Assert.Contains(VisibleText(Window), line => line.Contains(Reload, StringComparison.Ordinal) &&
            line.Contains(restoring ? "restored" : "removed", StringComparison.OrdinalIgnoreCase));
        ActivateAction(Window, Reload, byKeyboard: true);
        await WaitUntilAsync(HasLoadedEventView);
        SettleActivity();
        Assert.False(HasReloadAction());
    }
}
