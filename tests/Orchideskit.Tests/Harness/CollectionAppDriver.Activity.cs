using System.Globalization;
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
    public void AssertSectionNavigation(string current)
    {
        var header = Find<Control>("Header");
        var title = Assert.Single(header.GetVisualDescendants().OfType<TextBlock>(),
            t => t.IsEffectivelyVisible && AutomationProperties.GetHeadingLevel(t) == 1);
        Assert.Equal(current, title.Text);
        var underline = Assert.Single(header.GetVisualDescendants().OfType<Border>(),
            b => b.IsEffectivelyVisible && b.BorderThickness.Bottom > b.BorderThickness.Top);
        Assert.Contains(title, underline.GetVisualDescendants());

        Control Section(string name) => name == current ? title : VisibleButton(header, name);
        var home = Section("My orchids");
        var activity = Section("Activity");
        var archive = Section("Archive");
        foreach (var section in new[] { home, activity, archive })
        {
            Assert.True(section.IsEffectivelyEnabled);
            AssertInWindow(section);
        }
        Assert.True(RequireValue(home.TranslatePoint(new Point(home.Bounds.Width, 0), activity)).X <= 0);
        Assert.True(RequireValue(activity.TranslatePoint(new Point(activity.Bounds.Width, 0), archive)).X <= 0);
    }

    public Task OpenActivityAsync(bool byKeyboard = false) =>
        EnterActivityAsync("Activity", byKeyboard, backwards: true);

    public Task ReviewEntriesAsync(bool byKeyboard) =>
        EnterActivityAsync("Review entries", byKeyboard, backwards: false);

    private const string NoEvents = "No events yet.";
    private const string Reload = "Reload Activity";

    private bool HasActivityRows() => NamedLists(Window, "Activity").Any(list => list.ItemCount > 0);

    private bool HasReloadAction() => Window.GetVisualDescendants().OfType<Button>()
        .Any(b => b.IsEffectivelyVisible && Equals(b.Content, Reload));

    public async Task OpenEmptyActivityAsync()
    {
        await EnterActivityAsync("Activity", byKeyboard: false, backwards: true,
            ready: () => VisibleText(Window).Contains(NoEvents));
        var hint = Assert.Single(Window.GetVisualDescendants().OfType<TextBlock>(),
            t => t.IsEffectivelyVisible && t.Text == NoEvents);
        AssertInWindow(hint);
        Assert.False(HasActivityRows());
        Assert.False(HasReloadAction());
    }

    public async Task OpenActivityExpectingReadFailureAsync(string previousNote)
    {
        await EnterActivityAsync("Activity", byKeyboard: false, backwards: true, ready: HasReloadAction);
        Assert.False(HasActivityRows());
        var text = VisibleText(Window);
        Assert.DoesNotContain(NoEvents, text);
        Assert.DoesNotContain(text, line => line.Contains(previousNote, StringComparison.Ordinal));
        var error = Assert.Single(Window.GetVisualDescendants().OfType<TextBlock>(), t =>
            t.IsEffectivelyVisible && t.Text?.Contains("access", StringComparison.OrdinalIgnoreCase) == true &&
            t.Text.Contains(Reload, StringComparison.Ordinal));
        AssertInWindow(error);
        var retry = VisibleButton(Window, Reload);
        AssertInWindow(retry);
        Assert.True(retry.IsEffectivelyEnabled);
        Assert.Equal(Reload, ControlAutomationPeer.CreatePeerForElement(retry).GetName());
    }

    public async Task ReloadActivityAsync()
    {
        var retry = VisibleButton(Window, Reload);
        Assert.True(retry.Focus(NavigationMethod.Tab));
        Press(Window, PhysicalKey.Enter);
        await WaitUntilAsync(HasActivityRows);
        Window.UpdateLayout();
        Assert.Equal("Activity", CurrentSection);
        AssertActivityFeedbackCleared();
    }

    private void AssertActivityFeedbackCleared()
    {
        Assert.False(HasReloadAction());
        Assert.DoesNotContain(VisibleText(Window), line => line == NoEvents || line.Contains(Reload, StringComparison.Ordinal));
    }

    private async Task EnterActivityAsync(string label, bool byKeyboard, bool backwards, Func<bool>? ready = null)
    {
        var action = VisibleButton(Window, label);
        Assert.Contains(label, ControlAutomationPeer.CreatePeerForElement(action).GetName(), StringComparison.OrdinalIgnoreCase);
        if (byKeyboard)
        {
            TabDirectlyTo(() => action.IsFocused, backwards);
            AssertInWindow(action);
            Press(Window, PhysicalKey.Enter);
        }
        else
        {
            action.BringIntoView();
            Window.UpdateLayout();
            Click(Window, action);
        }
        await WaitUntilAsync(ready ?? HasActivityRows);
        Window.UpdateLayout();
        Assert.Equal("Activity", CurrentSection);
        if (ready is null)
            AssertActivityFeedbackCleared();
    }

    private ItemsControl Activity => Assert.Single(NamedLists(Window, "Activity"));
    public int ActivityCount => Activity.ItemCount;

    private Control ActivityRow(int index) => Require(Activity.ContainerFromIndex(index));
    public string ActivityText(int index) => string.Join(" ", VisibleText(ActivityRow(index)));

    public void AssertRecordedAt(int index, DateTime utc) => AssertRecordingLabel(ActivityText(index), utc);

    public void AssertGroupRecording(int index, DateTime utc)
    {
        AssertRecordedAt(index, utc);
        AssertRecordingLabel(Require(ControlAutomationPeer.CreatePeerForElement(GroupAction(index)).GetName()), utc);
    }

    private static void AssertRecordingLabel(string text, DateTime utc)
    {
        var local = utc.ToLocalTime();
        Assert.Contains(local.ToString("d MMMM yyyy", CultureInfo.InvariantCulture), text);
        Assert.Contains(local.ToString("HH:mm", CultureInfo.InvariantCulture), text);
        Assert.DoesNotMatch(@"\d{1,2}:\d{2}:\d{2}", text);
    }

    public void AssertActivityEntry(int index, Orchid plant, HistoryEntry entry)
    {
        var row = ActivityRow(index);
        AssertPlantLabel(row, plant);
        var text = ActivityText(index);
        Assert.Contains(entry.Kind, text);
        Assert.Contains(entry.DateText, text);
        Assert.Contains(entry.Note, text);
        if (entry.Fertilizer.Length > 0)
            Assert.Contains(entry.Fertilizer, text);
    }

    public void AssertActivityFocus(int index)
    {
        var row = ActivityRow(index);
        Assert.True(row.IsKeyboardFocusWithin, $"Expected focus on Activity row {index}: {ActivityText(index)}.");
        AssertInWindow(row);
        AssertFullyVisible(row, Require(row.FindAncestorOfType<ScrollViewer>()));
    }

    public void AssertCollapsedGroup(int index, string kind, int count)
    {
        var text = ActivityText(index);
        Assert.Contains(kind, text);
        Assert.Contains(Quantity(count), text);
        Assert.DoesNotContain("#", text);
        var action = GroupAction(index);
        var name = ControlAutomationPeer.CreatePeerForElement(action).GetName();
        Assert.Contains(kind, name);
        Assert.Contains(Quantity(count), name);
    }

    public void ClickActivityGroup(int index)
    {
        var action = GroupAction(index);
        action.BringIntoView();
        Window.UpdateLayout();
        Click(Window, action);
    }

    private Button GroupAction(int index) =>
        Assert.Single(ActivityRow(index).GetVisualDescendants().OfType<Button>(), b => b.IsEffectivelyVisible);

    public void AssertActivityMembers(int index, params Orchid[] plants)
    {
        var members = Assert.Single(ActivityRow(index).GetVisualDescendants().OfType<ItemsControl>(),
            list => list.IsEffectivelyVisible);
        Assert.Equal(plants.Length, members.ItemCount);
        var rows = members.GetRealizedContainers().ToArray();
        Assert.Equal(plants.Length, rows.Length);
        foreach (var plant in plants)
            AssertPlantLabel(Assert.Single(rows, row => HasId(row, plant.Id)), plant);
    }

    private static bool HasId(Control row, long id) =>
        VisibleText(row).Any(label => label == $"#{id}" || label.EndsWith($" #{id}", StringComparison.Ordinal));

    private static void AssertPlantLabel(Control row, Orchid plant)
    {
        var labels = VisibleText(row);
        Assert.Contains(labels, label => label == plant.Name || label == $"{plant.Name} #{plant.Id}");
        Assert.True(HasId(row, plant.Id), $"Missing #{plant.Id} in {string.Join(" ", labels)}.");
    }

    public async Task GoToLastOrchidByKeyboardAsync()
    {
        Assert.True(Find<TextBox>("SearchInput").IsFocused);
        Press(Window, PhysicalKey.Tab);
        Assert.True(OrchidList.IsKeyboardFocusWithin);
        Press(Window, PhysicalKey.End);
        await WaitForTimelineLoadedAsync();
        AssertOrchidFocused(VisibleOrchids[^1]);
        Assert.True(Require(OrchidList.Scroll).Offset.Y > 0);
    }

    public void GoToLastActivityGroupByKeyboard()
    {
        TabDirectlyTo(() => Activity.IsKeyboardFocusWithin, backwards: false);
        Press(Window, PhysicalKey.End);
        AssertActivityFocus(ActivityCount - 1);
    }

    public void ToggleFocusedActivityGroup()
    {
        AssertActivityFocus(ActivityCount - 1);
        Press(Window, PhysicalKey.Enter);
    }

    public async Task ReturnToOrchidByKeyboardAsync(Orchid plant)
    {
        var home = VisibleButton(Window, "My orchids");
        TabDirectlyTo(() => home.IsFocused, backwards: true);
        Press(Window, PhysicalKey.Enter);
        Assert.Equal("My orchids", CurrentSection);
        TabDirectlyTo(() => OrchidList.IsKeyboardFocusWithin, backwards: false);
        await WaitForTimelineLoadedAsync();
        AssertOrchidFocused(plant);
    }

    private void AssertOrchidFocused(Orchid plant)
    {
        Assert.Equal(plant, SelectedOrchid);
        var row = Require(OrchidList.ContainerFromItem(plant));
        Assert.True(row.IsKeyboardFocusWithin);
        AssertInWindow(row);
        AssertFullyVisible(row, Require(row.FindAncestorOfType<ScrollViewer>()));
    }

    // Allow the header and search controls, never a walk through the other rows.
    private void TabDirectlyTo(Func<bool> reached, bool backwards)
    {
        var modifiers = backwards ? RawInputModifiers.Shift : RawInputModifiers.None;
        for (var i = 0; i < 8 && !reached(); i++)
        {
            Window.KeyPressQwerty(PhysicalKey.Tab, modifiers);
            Window.KeyReleaseQwerty(PhysicalKey.Tab, modifiers);
            Window.UpdateLayout();
            if (!reached())
            {
                Assert.False(OrchidList.IsKeyboardFocusWithin);
                Assert.DoesNotContain(NamedLists(Window, "Activity"), list => list.IsKeyboardFocusWithin);
            }
        }
        Assert.True(reached(), $"Could not reach the next command directly. Focus is on {Window.FocusManager?.GetFocusedElement()}.");
    }
}
