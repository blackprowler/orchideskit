using Avalonia.Controls;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    public void OpenTimelineEvent(Orchid plant)
    {
        Assert.Equal(plant, SelectedOrchid);
        ActivateAction(Window, "Add event", byKeyboard: false);
        EventDialog.UpdateLayout();
        AssertPlantLabel(EventDialog, plant);
    }

    public void AssertEventChoices(params string[] expected)
    {
        var picker = Require(EventDialog.FindControl<ComboBox>("Kind"));
        Assert.True(picker.IsKeyboardFocusWithin);
        Assert.True(picker.IsEffectivelyEnabled);
        Assert.Equal("Event type", AccessibleName(picker));
        Assert.Equal(expected, picker.Items.Cast<string>());
    }

    public void AssertNoFertilizerField() =>
        Assert.False(Require(EventDialog.FindControl<TextBox>("FertilizerInput")).IsEffectivelyVisible);

    public async Task RecordSessionAsync(HistoryEntry draft, params Orchid[] recipients)
    {
        BeginOrchidSelection();
        foreach (var plant in recipients)
            ClickChoice(plant);
        OpenSelectionEvent(recipients.Length);
        AssertRecipients(recipients);
        FillSession(draft);
        AssertSessionDraft(draft);
        await SaveSessionAsync(recipients.Length);
        AssertSavedRecipients(draft.Kind, recipients);
    }

    public void AssertOnlyTimelineEvent(Orchid plant, HistoryEntry entry)
    {
        Assert.Equal(plant, SelectedOrchid);
        AssertPlantLabel(Find<Control>("ProfileHeading"), plant);
        var saved = Assert.Single(TimelineEntries);
        Assert.Equal(entry, saved);
        var row = Require(Find<ItemsControl>("Timeline").ContainerFromItem(saved));
        AssertEventDetails(row, entry);
        Assert.Equal($"Edit {entry.Kind}, {entry.DateText}", AccessibleName(VisibleButton(row, "Edit")));
        Assert.DoesNotContain("Add child", VisibleText(row));
    }
}
