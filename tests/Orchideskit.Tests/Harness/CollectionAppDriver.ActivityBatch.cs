using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    // Keep checking events independent of the current member used for View orchid and Edit.
    public void BeginActivitySelection(bool byKeyboard = false)
    {
        ActivateAction(Window, "Select entries", byKeyboard);
        SettleActivity();
    }

    private static string AccessibleName(Control control) =>
        ControlAutomationPeer.CreatePeerForElement(control).GetName() ?? "";

    private CheckBox GroupCheck(int index)
    {
        var row = ActivityRow(index);
        var group = Assert.Single(row.GetVisualDescendants().OfType<CheckBox>(), box =>
            box.IsEffectivelyVisible && box.FindAncestorOfType<ItemsControl>() == Activity);
        Assert.False(string.IsNullOrWhiteSpace(AccessibleName(group)));
        return group;
    }

    public void CheckActivityGroup(int index, bool byKeyboard = false)
    {
        var group = GroupCheck(index);
        Assert.False(group.IsChecked);
        if (byKeyboard)
        {
            var row = ActivityRow(index);
            var visited = new HashSet<IInputElement?>();
            while (!row.IsKeyboardFocusWithin && visited.Add(Window.FocusManager?.GetFocusedElement()))
                Press(Window, PhysicalKey.Tab);
            Assert.True(row.IsKeyboardFocusWithin);
            Press(Window, PhysicalKey.Space);
        }
        else
            Click(Window, group);
        SettleActivity();
        Assert.True(GroupCheck(index).IsChecked);
    }

    private CheckBox MemberCheck(int index, Orchid plant)
    {
        var member = ActivityMember(index, plant);
        var check = Assert.Single(member.GetVisualDescendants().OfType<CheckBox>(), c => c.IsEffectivelyVisible);
        var name = AccessibleName(check);
        Assert.Contains(plant.Name, name);
        Assert.Contains($"#{plant.Id}", name);
        return check;
    }

    public void ToggleActivityCheck(int index, Orchid plant)
    {
        var check = MemberCheck(index, plant);
        var before = check.IsChecked;
        check.BringIntoView();
        SettleActivity();
        Click(Window, check);
        SettleActivity();
        Assert.Equal(!before, MemberCheck(index, plant).IsChecked);
    }

    public void AssertActivityChecked(int index, Orchid plant, bool expected) =>
        Assert.Equal(expected, MemberCheck(index, plant).IsChecked);

    public void ShowBatchMembers(int index)
    {
        if (ActivityText(index).Contains('#', StringComparison.Ordinal))
            return;
        var expand = Assert.Single(ActivityRow(index).GetVisualDescendants().OfType<Button>(), button =>
            button.IsEffectivelyVisible && button is not CheckBox);
        Click(Window, expand);
        SettleActivity();
    }

    public void EditCheckedEntries(bool byKeyboard = false)
    {
        ActivateAction(Window, "Edit entries", byKeyboard);
        EventDialog.UpdateLayout();
        AssertCannotApplyBatch();
        Assert.True(VisibleButton(EventDialog, "Preview changes").IsEffectivelyEnabled);
        Assert.True(VisibleButton(EventDialog, "Cancel").IsEffectivelyEnabled);
    }

    private void AssertCannotApplyBatch() =>
        Assert.DoesNotContain(EventDialog.GetVisualDescendants().OfType<Button>(), b =>
            b.IsEffectivelyVisible && b.IsEffectivelyEnabled && Equals(b.Content, "Apply changes"));

    // Match each event to its own visible row. Two entries for one orchid still need two rows.
    public void AssertBatchTargets(params (Orchid Plant, string Kind)[] expected)
    {
        var list = Assert.Single(NamedLists(EventDialog, "Selected entries"));
        Assert.Equal(expected.Length, list.ItemCount);
        var rows = list.GetRealizedContainers().ToList();
        foreach (var (plant, kind) in expected)
        {
            var match = Assert.Single(rows, row => HasId(row, plant.Id) &&
                VisibleText(row).Any(line => line.Contains(kind, StringComparison.Ordinal)));
            AssertPlantLabel(match, plant);
            rows.Remove(match);
        }
    }

    private IEnumerable<TextBox> BatchFields => EventDialog.GetVisualDescendants().OfType<TextBox>()
        .Where(input => input.IsEffectivelyVisible);

    private TextBox BatchField(string label) => Assert.Single(BatchFields, field =>
        AccessibleName(field).Contains(label, StringComparison.OrdinalIgnoreCase));

    public void AssertSharedFields(bool fertilizer)
    {
        Assert.True(BatchField("date").IsEffectivelyEnabled);
        Assert.True(BatchField("note").IsEffectivelyEnabled);
        if (fertilizer)
            Assert.True(BatchField("fertilizer").IsEffectivelyEnabled);
        else
            Assert.DoesNotContain(BatchFields, field =>
                AccessibleName(field).Contains("fertilizer", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(EventDialog.GetVisualDescendants().OfType<ComboBox>(),
            combo => combo.IsEffectivelyVisible && combo.IsEffectivelyEnabled);
        Assert.DoesNotContain(EventDialog.GetVisualDescendants().OfType<Button>(), button =>
            button.IsEffectivelyVisible && button.IsEffectivelyEnabled &&
            AccessibleName(button).Contains("event type", StringComparison.OrdinalIgnoreCase));
    }

    public void AssertMultipleValues(string label)
    {
        var field = BatchField(label);
        Assert.True(string.IsNullOrEmpty(field.Text));
        Assert.Equal("Multiple values", field.PlaceholderText);
    }

    public void AssertBatchValue(string label, string value) => Assert.Equal(value, BatchField(label).Text);

    public void EnterBatchValue(string label, string value, bool byKeyboard = false)
    {
        var field = BatchField(label);
        if (byKeyboard)
        {
            var visited = new HashSet<IInputElement?>();
            while (!field.IsFocused && visited.Add(EventDialog.FocusManager?.GetFocusedElement()))
                Press(EventDialog, PhysicalKey.Tab);
            Assert.True(field.IsFocused);
        }
        else
        {
            field.BringIntoView();
            EventDialog.UpdateLayout();
            Click(EventDialog, field);
        }
        field.SelectAll();
        EventDialog.KeyTextInput(value);
        EventDialog.UpdateLayout();
        AssertBatchValue(label, value);
    }

    public void UndoBatchTyping()
    {
        EventDialog.KeyPressQwerty(PhysicalKey.Z, RawInputModifiers.Control);
        EventDialog.KeyReleaseQwerty(PhysicalKey.Z, RawInputModifiers.Control);
        EventDialog.UpdateLayout();
    }

    public void ClearBatchField(string label)
    {
        var clear = Assert.Single(EventDialog.GetVisualDescendants().OfType<Button>(), button =>
            button.IsEffectivelyVisible && AccessibleName(button).Contains("clear", StringComparison.OrdinalIgnoreCase) &&
            AccessibleName(button).Contains(label, StringComparison.OrdinalIgnoreCase));
        clear.BringIntoView();
        EventDialog.UpdateLayout();
        Click(EventDialog, clear);
    }

    public void RejectBatchDate()
    {
        ActivateAction(EventDialog, "Preview changes", byKeyboard: false);
        AssertCannotApplyBatch();
        Assert.Contains(VisibleText(EventDialog), line =>
            line.Contains("date", StringComparison.OrdinalIgnoreCase) &&
            (line.Contains("valid", StringComparison.OrdinalIgnoreCase) ||
                line.Contains("today", StringComparison.OrdinalIgnoreCase)));
    }

    public void PreviewBatch(bool byKeyboard = false)
    {
        ActivateAction(EventDialog, "Preview changes", byKeyboard);
        AssertBatchReadyToApply();
    }

    private void AssertBatchReadyToApply()
    {
        Assert.True(VisibleButton(EventDialog, "Apply changes").IsEffectivelyEnabled);
        Assert.True(VisibleButton(EventDialog, "Cancel").IsEffectivelyEnabled);
    }

    public string BatchPreview => string.Join("\n", EventDialog.GetVisualDescendants().OfType<TextBlock>()
        .Where(t => t.IsEffectivelyVisible && t.FindAncestorOfType<TextBox>() is null)
        .Select(t => t.Text));

    public void AssertBatchNote(Orchid plant, string note)
    {
        var list = Assert.Single(NamedLists(EventDialog, "Selected entries"));
        var row = Assert.Single(list.GetRealizedContainers(), item => HasId(item, plant.Id));
        Assert.Contains(note, string.Join("\n", VisibleText(row)));
    }

    public void AssertPreviewClears(string field) =>
        Assert.Contains(VisibleText(EventDialog), line =>
            line.Contains("clear", StringComparison.OrdinalIgnoreCase) &&
            line.Contains(field, StringComparison.OrdinalIgnoreCase));

    public async Task ExpectBatchFailureAsync(bool missingTarget = false)
    {
        var dialog = EventDialog;
        var feedback = missingTarget ? "no longer" : "try again";
        ActivateAction(dialog, "Apply changes", byKeyboard: false);
        await WaitUntilAsync(() => !dialog.IsVisible || BatchPreview.Contains(feedback, StringComparison.OrdinalIgnoreCase));
        Assert.True(dialog.IsVisible);
        Assert.True(VisibleButton(dialog, "Cancel").IsEffectivelyEnabled);
        if (!missingTarget)
            AssertBatchReadyToApply();
    }

    public void AssertBatchSavedButRefreshFailed()
    {
        Assert.False(HasActivityRows());
        var message = string.Join(" ", VisibleText(Window));
        Assert.Contains("saved", message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(Reload, message);
        Assert.True(VisibleButton(Window, Reload).IsEffectivelyEnabled);
    }
}
