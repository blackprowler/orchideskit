using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using Xunit;
using IconPath = Avalonia.Controls.Shapes.Path;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    public void BeginRemovedSelection(bool byKeyboard = false)
    {
        const string label = "Select removed entries";
        AssertInWindow(VisibleButton(Window, label));
        ActivateAction(Window, label, byKeyboard);
        SettleActivity();
        AssertNoEnabledAction("Restore entries");
        AssertNoEnabledAction("Edit entries");
        AssertNoEnabledAction("Remove entries");
    }

    public void CheckRemovedEntry(int index, Orchid plant, HistoryEntry entry, bool byKeyboard = false)
    {
        var list = Assert.IsAssignableFrom<ListBox>(RemovedList);
        if (byKeyboard)
        {
            TabDirectlyTo(() => list.IsKeyboardFocusWithin, backwards: false);
            Press(Window, PhysicalKey.Home);
            for (var i = 0; i < index; i++)
                Press(Window, PhysicalKey.ArrowDown);
            Assert.True(Require(list.ContainerFromIndex(index)).IsKeyboardFocusWithin);
        }
        else
        {
            list.ScrollIntoView(index);
            SettleActivity();
        }

        var row = Require(list.ContainerFromIndex(index));
        AssertPlantLabel(row, plant);
        AssertEventDetails(row, entry);
        var check = Assert.Single(row.GetVisualDescendants().OfType<CheckBox>(), c => c.IsEffectivelyVisible);
        Assert.Contains(plant.Name, AccessibleName(check));
        Assert.Contains($"#{plant.Id}", AccessibleName(check));
        Assert.Contains(entry.Kind, AccessibleName(check));
        Assert.False(check.IsChecked);
        if (byKeyboard)
            Press(Window, PhysicalKey.Space);
        else
        {
            check.BringIntoView();
            SettleActivity();
            Click(Window, check);
        }
        SettleActivity();
        Assert.True(check.IsChecked);
    }

    public void ReviewCheckedEntries(bool restoring, bool byKeyboard = false)
    {
        var label = restoring ? "Restore entries" : "Remove entries";
        AssertInWindow(VisibleButton(Window, label));
        ActivateAction(Window, label, byKeyboard);
        EventDialog.UpdateLayout();
        Assert.True(VisibleButton(EventDialog, "Cancel").IsEffectivelyEnabled);
        if (!restoring)
            Assert.DoesNotContain(EventDialog.GetVisualDescendants().OfType<Button>(), b =>
                IsChangeAction(b) && (b.IsDefault || b.IsFocused));
    }

    public void AssertSelectionPreview(bool restoring, params (Orchid Plant, HistoryEntry Entry)[] targets)
    {
        AssertBatchTargets(targets.Select(t => (t.Plant, t.Entry.Kind)).ToArray());
        var rows = Assert.Single(NamedLists(EventDialog, "Selected entries")).GetRealizedContainers().ToArray();
        foreach (var (plant, entry) in targets)
        {
            var row = Assert.Single(rows, item => HasId(item, plant.Id) && VisibleText(item).Contains(entry.Kind));
            AssertEventDetails(row, entry);
        }
        var apply = ConfirmationAction();
        Assert.True(apply.IsEffectivelyEnabled);
        Assert.StartsWith(restoring ? "Restore" : "Remove", AccessibleName(apply), StringComparison.OrdinalIgnoreCase);
        if (!restoring)
        {
            Assert.Contains(RecentlyRemoved, BatchPreview, StringComparison.OrdinalIgnoreCase);
            Assert.False(apply.IsDefault);
        }
    }

    public void AssertPairProtected(params Orchid[] children)
    {
        const string outcome = "Neither entry was removed";
        Assert.Contains(outcome, BatchPreview);
        Assert.Contains("division", BatchPreview, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("child", BatchPreview, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("link", BatchPreview, StringComparison.OrdinalIgnoreCase);
        var visible = EventDialog.GetVisualDescendants().OfType<Control>().Where(c => c.IsEffectivelyVisible).ToArray();
        Assert.Contains(visible, c => c is IconPath or PathIcon &&
            c.FindAncestorOfType<Button>() is null && c.Bounds.Width > 0 && c.Bounds.Height > 0);
        var labels = visible.OfType<TextBlock>().ToArray();
        Assert.Contains(labels, t => AccessibleName(t).Contains(outcome, StringComparison.Ordinal));
        var emphasized = labels.Where(t => (int)t.FontWeight >= (int)FontWeight.SemiBold).Select(t => t.Text).ToArray();
        foreach (var child in children)
        {
            Assert.Contains(emphasized, label => label == child.Name || label == $"{child.Name} #{child.Id}");
            Assert.Contains(emphasized, label => label == $"#{child.Id}" || label == $"{child.Name} #{child.Id}");
        }
        Assert.DoesNotContain(visible.OfType<Button>(), b => IsChangeAction(b) && b.IsEffectivelyEnabled);
    }
}
