using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    public void ExpandActivityGroup(int index, bool byKeyboard = false)
    {
        if (byKeyboard)
        {
            AssertActivityFocus(index);
            Press(Window, PhysicalKey.Enter);
        }
        else
            ClickActivityGroup(index);
        SettleActivity();
    }

    private void SettleActivity()
    {
        Dispatcher.UIThread.RunJobs();
        Window.UpdateLayout();
    }

    public void RevealActivityGroup(int index)
    {
        Assert.IsAssignableFrom<ListBox>(Activity).ScrollIntoView(index);
        SettleActivity();
    }

    private Control ActivityMember(int index, Orchid plant)
    {
        var entries = Assert.Single(ActivityRow(index).GetVisualDescendants().OfType<ItemsControl>(),
            list => list.IsEffectivelyVisible);
        var member = Assert.Single(entries.GetRealizedContainers(), item => HasId(item, plant.Id));
        AssertPlantLabel(member, plant);
        return member;
    }

    // Only an individual entry can be the target. The outer session can have focus independently.
    private Control MemberChoice(int index, Orchid plant)
    {
        var member = ActivityMember(index, plant);
        var choice = member as ListBoxItem ?? member.GetVisualDescendants().OfType<Control>()
            .SingleOrDefault(c => c.IsEffectivelyVisible && c is ListBoxItem or ToggleButton);
        if (choice is null)
            Assert.Fail($"Cannot select {plant.Name} #{plant.Id} individually in Activity row {index}.");
        var name = ControlAutomationPeer.CreatePeerForElement(choice).GetName();
        Assert.Contains(plant.Name, name);
        Assert.Contains($"#{plant.Id}", name);
        return choice;
    }

    private static bool IsChosen(Control choice) => choice switch
    {
        ListBoxItem item => item.IsSelected,
        ToggleButton toggle => toggle.IsChecked == true,
        _ => throw new ArgumentException("Expected a selectable event.", nameof(choice))
    };

    public void AssertActivitySelection(int index, Orchid plant, bool selected) =>
        Assert.Equal(selected, IsChosen(MemberChoice(index, plant)));

    public void TabOutOfActivityList()
    {
        Press(Window, PhysicalKey.Tab);
        Assert.False(Activity.IsKeyboardFocusWithin);
    }

    public void SelectActivityMember(int index, Orchid plant, bool byKeyboard = false)
    {
        var choice = MemberChoice(index, plant);
        if (byKeyboard)
        {
            var group = ActivityRow(index);
            Assert.True(group.IsKeyboardFocusWithin);
            Press(Window, PhysicalKey.Tab);
            var visited = new HashSet<IInputElement?>();
            while (!choice.IsKeyboardFocusWithin && group.IsKeyboardFocusWithin &&
                visited.Add(Window.FocusManager?.GetFocusedElement()))
                Press(Window, PhysicalKey.ArrowDown);
            Assert.True(choice.IsKeyboardFocusWithin, $"Keyboard could not reach {plant.Name} #{plant.Id}.");
            if (!IsChosen(choice))
                Press(Window, PhysicalKey.Space);
        }
        else
        {
            choice.BringIntoView();
            SettleActivity();
            Click(Window, choice);
        }
        SettleActivity();
        AssertActivitySelection(index, plant, selected: true);
    }

    public (double Offset, double Top) FocusedMemberPosition(int index, Orchid plant)
    {
        SettleActivity();
        var member = ActivityMember(index, plant);
        var viewer = Require(ActivityRow(index).FindAncestorOfType<ScrollViewer>());
        Assert.True(member.IsKeyboardFocusWithin, $"Expected focus on {plant.Name} #{plant.Id} in group {index}.");
        AssertFullyVisible(member, viewer);
        return (viewer.Offset.Y, RequireValue(member.TranslatePoint(default, viewer)).Y);
    }

    public void AssertMemberDetails(int index, Orchid plant, HistoryEntry entry, string? absent = null)
    {
        var text = VisibleText(ActivityMember(index, plant));
        Assert.Contains(entry.Kind, text);
        Assert.Contains(entry.DateText, text);
        Assert.Contains(entry.Note, text);
        if (entry.Fertilizer.Length != 0)
            Assert.Contains(entry.Fertilizer, text);
        if (absent is not null)
            Assert.DoesNotContain(absent, text);
    }

    public void AssertMixedGroup(int index, params Orchid[] plants)
    {
        if (!ActivityText(index).Contains('#', StringComparison.Ordinal))
            ClickActivityGroup(index);
        AssertActivityMembers(index, plants);
        var summary = $"Multiple event types · {Quantity(plants.Length)}";
        Assert.Contains(summary, VisibleText(ActivityRow(index)));
        Assert.Contains(summary, ControlAutomationPeer.CreatePeerForElement(GroupAction(index)).GetName());
    }

    private static void ActivateAction(Window window, string label, bool byKeyboard, bool reverse = false)
    {
        var action = VisibleButton(window, label);
        Assert.True(action.IsEffectivelyEnabled);
        Assert.Contains(label, ControlAutomationPeer.CreatePeerForElement(action).GetName(), StringComparison.OrdinalIgnoreCase);
        if (!byKeyboard)
        {
            action.BringIntoView();
            window.UpdateLayout();
            Click(window, action);
            return;
        }

        var modifiers = reverse ? RawInputModifiers.Shift : RawInputModifiers.None;
        var visited = new HashSet<IInputElement?>();
        while (!action.IsFocused && visited.Add(window.FocusManager?.GetFocusedElement()))
        {
            window.KeyPressQwerty(PhysicalKey.Tab, modifiers);
            window.KeyReleaseQwerty(PhysicalKey.Tab, modifiers);
            window.UpdateLayout();
        }
        Assert.True(action.IsFocused, $"Could not reach {label} by keyboard.");
        Press(window, PhysicalKey.Enter);
    }

    public async Task InspectActivityPlantAsync(Orchid plant, bool byKeyboard = false)
    {
        ActivateAction(Window, "View orchid", byKeyboard);
        await WaitForTimelineLoadedAsync();
        Assert.Equal(plant, SelectedOrchid);
        AssertPlantLabel(Find<Control>("ProfileHeading"), plant);
    }

    public async Task ReturnFromInspectionAsync(bool byKeyboard = false)
    {
        ActivateAction(Window, "Activity", byKeyboard, reverse: true);
        await WaitUntilAsync(HasActivityRows);
        SettleActivity();
        Assert.Equal("Activity", CurrentSection);
    }

    public void AssertVisibleTimelineEditFocus(HistoryEntry entry)
    {
        var edit = TimelineAction(entry, "Edit");
        Assert.True(edit.IsFocused);
        AssertInWindow(edit);
        AssertFullyVisible(edit, Require(edit.FindAncestorOfType<ScrollViewer>()));
    }

    public void EditActivityEntry(Orchid plant, HistoryEntry original, bool byKeyboard = false)
    {
        ActivateAction(Window, "Edit", byKeyboard);
        EventDialog.UpdateLayout();
        AssertPlantLabel(EventDialog, plant);
        AssertSessionDraft(original);
        Assert.DoesNotContain(EventDialog.GetVisualDescendants().OfType<Button>(),
            button => button.IsEffectivelyVisible && button.IsEffectivelyEnabled && Equals(button.Content, "Apply changes"));
    }

    public void AssertLinkedDivisionExplanation() =>
        Assert.Contains(VisibleText(EventDialog), line =>
            line.Contains("type", StringComparison.OrdinalIgnoreCase) && line.Contains("child", StringComparison.OrdinalIgnoreCase));

    public void AssertRejectedPreview(Orchid plant, HistoryEntry draft)
    {
        ActivateAction(EventDialog, "Preview changes", byKeyboard: false);
        AssertPlantLabel(EventDialog, plant);
        AssertSessionDraft(draft);
        var error = Require(EventDialog.FindControl<TextBlock>("Message"));
        Assert.True(error.IsEffectivelyVisible);
        Assert.Contains("date", error.Text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(EventDialog.GetVisualDescendants().OfType<Button>(),
            button => button.IsEffectivelyVisible && button.IsEffectivelyEnabled && Equals(button.Content, "Apply changes"));
    }

    public void PreviewCorrection(Orchid plant, HistoryEntry draft, bool byKeyboard = false)
    {
        ActivateAction(EventDialog, "Preview changes", byKeyboard);
        AssertCorrectionPreview(plant, draft);
    }

    private void AssertCorrectionPreview(Orchid plant, HistoryEntry draft)
    {
        AssertPlantLabel(EventDialog, plant);
        var preview = string.Join("\n", EventDialog.GetVisualDescendants().OfType<TextBlock>()
            .Where(t => t.IsEffectivelyVisible && t.FindAncestorOfType<TextBox>() is null &&
                t.FindAncestorOfType<ComboBox>() is null)
            .Select(t => t.Text));
        Assert.Contains(draft.Kind, preview);
        Assert.True(preview.Contains(draft.DateText, StringComparison.Ordinal) ||
            draft.Date is not null && preview.Contains(draft.Date, StringComparison.Ordinal), preview);
        Assert.Contains(draft.Note, preview);
        if (draft.Fertilizer.Length > 0)
            Assert.Contains(draft.Fertilizer, preview);
        Assert.True(VisibleButton(EventDialog, "Apply changes").IsEffectivelyEnabled);
        Assert.True(VisibleButton(EventDialog, "Cancel").IsEffectivelyEnabled);
    }

    public void AssertFertilizerRemovalInPreview() =>
        Assert.Contains(VisibleText(EventDialog), line =>
            line.Contains("fertilizer", StringComparison.OrdinalIgnoreCase) &&
            (line.Contains("clear", StringComparison.OrdinalIgnoreCase) || line.Contains("remov", StringComparison.OrdinalIgnoreCase)));

    public async Task ExpectFailedApplyAsync(Orchid plant, HistoryEntry draft)
    {
        var dialog = EventDialog;
        ActivateAction(dialog, "Apply changes", byKeyboard: false);
        var error = Require(dialog.FindControl<TextBlock>("Message"));
        await WaitUntilAsync(() => !dialog.IsVisible ||
            error.IsEffectivelyVisible && error.Text?.Contains("try again", StringComparison.OrdinalIgnoreCase) == true);
        Assert.True(dialog.IsVisible);
        AssertCorrectionPreview(plant, draft);
    }

    public async Task ApplyCorrectionAsync(bool byKeyboard = false, bool repeatDuringSave = false, Action? onClosing = null)
    {
        var dialog = EventDialog;
        if (onClosing is not null)
            dialog.Closing += (_, _) => onClosing();
        var apply = VisibleButton(dialog, "Apply changes");
        if (byKeyboard || repeatDuringSave)
        {
            // Keep the save pending through key release and any second submission.
            using var writer = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = DatabasePath,
                Pooling = false
            }.ToString());
            await writer.OpenAsync();
            using var transaction = await writer.BeginTransactionAsync();
            ActivateAction(dialog, "Apply changes", byKeyboard);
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
            ActivateAction(dialog, "Apply changes", byKeyboard);
        await WaitUntilAsync(() => !dialog.IsVisible);
        await Task.Yield();
        await WaitUntilAsync(onClosing is null ? HasActivityRows : HasReloadAction);
        SettleActivity();
        Assert.Equal("Activity", CurrentSection);
    }

    public void AssertCorrectionSavedButRefreshFailed(Orchid plant)
    {
        Assert.False(HasActivityRows());
        var message = string.Join(" ", VisibleText(Window));
        Assert.Contains("saved", message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains($"#{plant.Id}", message);
        Assert.Contains("Reload Activity", message);
        Assert.True(VisibleButton(Window, "Reload Activity").IsEffectivelyEnabled);
    }
}
