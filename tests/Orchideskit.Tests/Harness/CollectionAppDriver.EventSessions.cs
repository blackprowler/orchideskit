using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    public string? SearchText => Find<TextBox>("SearchInput").Text;

    public void AssertCannotRecordEmptySelection()
    {
        AssertSelectionReview();
        Assert.DoesNotContain(Window.GetVisualDescendants().OfType<Button>(), b =>
            b.IsEffectivelyVisible && b.IsEffectivelyEnabled && b.Content is string text &&
            text.StartsWith("Add event", StringComparison.Ordinal));
    }

    public void OpenSelectionEvent(int count, bool byKeyboard = false)
    {
        var action = VisibleButton(Window, $"Add event to {Quantity(count)}");
        AssertInWindow(action);
        Assert.True(action.IsEffectivelyEnabled);
        Assert.Equal(action.Content, ControlAutomationPeer.CreatePeerForElement(action).GetName());
        if (byKeyboard)
        {
            Assert.True(action.Focus(NavigationMethod.Tab));
            Press(Window, PhysicalKey.Enter);
        }
        else
            Click(Window, action);
        EventDialog.UpdateLayout();
    }

    public void AssertSelectionEventFocused(int count) =>
        Assert.True(VisibleButton(Window, $"Add event to {Quantity(count)}").IsFocused);

    public void AssertRecipients(params Orchid[] plants)
    {
        AssertNamedPlants(EventDialog, "Event recipients", plants);
        Assert.True(SessionSaveButton(plants.Length).IsEffectivelyEnabled);
    }

    public void RemoveRecipient(Orchid plant)
    {
        var remove = Assert.Single(EventDialog.GetVisualDescendants().OfType<Button>(), b =>
            b.IsEffectivelyVisible && ControlAutomationPeer.CreatePeerForElement(b).GetName() ==
                $"Remove {plant.Name} #{plant.Id} from event");
        remove.BringIntoView();
        EventDialog.UpdateLayout();
        Click(EventDialog, remove);
    }

    public void FillSession(HistoryEntry draft)
    {
        PopulateEventDialog(EventDialog, draft.Kind, draft.Date ?? "", draft.Note, draft.Fertilizer);
        EventDialog.UpdateLayout();
    }

    public void AssertSessionDraft(HistoryEntry draft)
    {
        Assert.Equal(draft.Kind, Require(EventDialog.FindControl<ComboBox>("Kind")).SelectedItem);
        Assert.Equal(draft.Date ?? "", Require(EventDialog.FindControl<TextBox>("DateInput")).Text);
        Assert.Equal(draft.Note, Require(EventDialog.FindControl<TextBox>("NoteInput")).Text);
        if (draft.Kind == "Fertilizing")
            Assert.Equal(draft.Fertilizer, Require(EventDialog.FindControl<TextBox>("FertilizerInput")).Text);
    }

    public void AssertNoChildEntry()
    {
        Assert.Empty(ChildNames);
        Assert.DoesNotContain(EventDialog.GetVisualDescendants().OfType<Button>(),
            b => b.IsEffectivelyVisible && Equals(b.Content, "Add child"));
    }

    public async Task<string> AttemptRejectedSessionAsync(int count)
    {
        var dialog = EventDialog;
        var save = SessionSaveButton(count);
        Click(dialog, save);
        await WaitUntilAsync(() => save.IsEffectivelyEnabled || !dialog.IsVisible);
        Assert.True(dialog.IsVisible, "A rejected save must keep the draft open.");
        var message = Require(dialog.FindControl<TextBlock>("Message"));
        Assert.True(message.IsEffectivelyVisible);
        return Require(message.Text);
    }

    public async Task SaveSessionAsync(int count, Action? onClosing = null)
    {
        var dialog = EventDialog;
        if (onClosing is not null)
            dialog.Closing += (_, _) => onClosing();
        Assert.True(SessionSaveButton(count).Focus(NavigationMethod.Tab));
        await SubmitDialogAsync(dialog);
        await WaitForTimelineLoadedAsync();
    }

    public void RepeatSaveWhilePending(int count)
    {
        var save = SessionSaveButton(count);
        Assert.False(save.IsEffectivelyEnabled);
        Click(EventDialog, save);
        EventDialog.Close();
        Assert.True(EventDialog.IsVisible);
    }

    public void AssertSavedRecipients(string kind, params Orchid[] plants)
    {
        Assert.Empty(Window.OwnedWindows);
        Assert.False(HasVisibleChoices);
        Assert.True(VisibleButton(Window, "Select orchids").IsEffectivelyEnabled);
        var summary = $"{kind} saved to {Quantity(plants.Length)}.";
        Assert.Contains(summary, VisibleText(Window));
        // A long receipt can be collapsed, as in the workspace study.
        if (!NamedLists(Window, "Saved orchids").Any())
        {
            var show = Assert.Single(Window.GetVisualDescendants().OfType<Button>(), b =>
                b.IsEffectivelyVisible && ControlAutomationPeer.CreatePeerForElement(b).GetName() == summary);
            Assert.True(show.Focus(NavigationMethod.Tab));
            Press(Window, PhysicalKey.Enter);
        }
        AssertNamedPlants(Window, "Saved orchids", plants);
    }

    private static void AssertNamedPlants(Window window, string name, Orchid[] plants)
    {
        var list = Assert.Single(NamedLists(window, name));
        var rows = list.GetRealizedContainers().Select(VisibleText).ToArray();
        Assert.Equal(plants.Length, rows.Length);
        foreach (var plant in plants)
            Assert.Single(rows, row => row.Contains($"{plant.Name} #{plant.Id}") ||
                (row.Contains(plant.Name) && row.Contains($"#{plant.Id}")));
    }

    private static IEnumerable<ItemsControl> NamedLists(Window window, string name) =>
        window.GetVisualDescendants().OfType<ItemsControl>().Where(c =>
            c.IsEffectivelyVisible && AutomationProperties.GetName(c) == name);

    private Button SessionSaveButton(int count) => VisibleButton(EventDialog, $"Save to {Quantity(count)}");

    private static string Quantity(int count) => count == 1 ? "1 orchid" : $"{count} orchids";
}
