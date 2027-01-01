using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    // Locate the dated selector by its accessible purpose, independently of
    // whether the two albums share a selector or use separate ones.
    private SelectingItemsControl EventDates => Assert.Single(
        ProfileViewer.GetVisualDescendants().OfType<SelectingItemsControl>(), list =>
            list.IsEffectivelyVisible && AccessibleName(list).Contains("event", StringComparison.OrdinalIgnoreCase));

    private Control SelectedEventDate => Require(EventDates.ContainerFromIndex(EventDates.SelectedIndex));

    private IEnumerable<T> OutsideDates<T>() where T : Control
    {
        var dates = EventDates;
        return ProfileViewer.GetVisualDescendants().OfType<T>().Where(item =>
            item.IsEffectivelyVisible && !item.GetVisualAncestors().Contains(dates));
    }

    private Image EventDiaryPicture => Assert.Single(OutsideDates<Image>());

    private void AssertDiaryEvent(HistoryEntry entry, bool numbered)
    {
        var selected = SelectedEventDate;
        var name = AccessibleName(selected);
        var help = ControlAutomationPeer.CreatePeerForElement(selected).GetHelpText();
        var row = string.Join(" ", VisibleText(selected));
        var heading = string.Join(" ", OutsideDates<TextBlock>().Select(text => text.Text));
        Assert.False(string.IsNullOrWhiteSpace(name));
        AssertDestinationDetails(row, entry);
        AssertDestinationDetails($"{name} {help}", entry);
        AssertDestinationDetails(heading, entry);
        if (numbered)
        {
            AssertEventNumber(row, entry);
            AssertEventNumber(name, entry);
            AssertEventNumber(heading, entry);
        }
        Assert.DoesNotContain(MainLabel, heading, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(DiaryButtons(ChooseMain));
        Assert.Empty(DiaryButtons(MainLabel));
        AssertPlantLabel(ProfileViewer, Require(SelectedOrchid));
    }

    internal async Task AssertEventDiaryAsync(HistoryEntry entry, bool numbered = false)
    {
        Window.UpdateLayout();
        AssertDiaryEvent(entry, numbered);
        await WaitUntilAsync(() => OutsideDates<Image>().Any(image => image.Source is not null));
        Window.UpdateLayout();
        Assert.True(EventDiaryPicture.Bounds.Width > 0 && EventDiaryPicture.Bounds.Height > 0);
        AssertDiaryEvent(entry, numbered);
    }

    internal void AssertDiaryEventPixels(int width, int height, string quadrants) =>
        AssertDisplayedPicture(EventDiaryPicture, width, height, quadrants);

    private void FocusDiaryEvent()
    {
        var dates = EventDates;
        var visited = new HashSet<IInputElement?>();
        while (!dates.IsKeyboardFocusWithin && visited.Add(Window.FocusManager?.GetFocusedElement()))
            Press(Window, PhysicalKey.Tab);
        Assert.True(SelectedEventDate.IsKeyboardFocusWithin, "Tab did not reach the selected event.");
    }

    internal void SelectDiaryEvent(int index, bool keyboard)
    {
        var dates = EventDates;
        Assert.InRange(index, 0, dates.ItemCount - 1);
        if (keyboard)
        {
            FocusDiaryEvent();
            var distance = index - dates.SelectedIndex;
            for (var step = 0; step < Math.Abs(distance); step++)
                Press(Window, distance > 0 ? PhysicalKey.ArrowDown : PhysicalKey.ArrowUp);
        }
        else
        {
            dates.ScrollIntoView(index);
            Dispatcher.UIThread.RunJobs();
            Window.UpdateLayout();
            var item = Require(dates.ContainerFromIndex(index));
            ReachPhotoControl(Window, item, keyboard: false);
            Click(Window, item);
        }
        Assert.Equal(index, dates.SelectedIndex);
    }

    internal async Task AssertEventOrderAsync(bool keyboard, params HistoryEntry[] events)
    {
        Assert.Equal(events.Length, EventDates.ItemCount);
        for (var index = 0; index < events.Length; index++)
        {
            SelectDiaryEvent(index, keyboard);
            var expected = events[index];
            var matching = events.Any(other => other.EventId != expected.EventId &&
                other.Kind == expected.Kind && other.Date == expected.Date && other.Note == expected.Note);
            await AssertEventDiaryAsync(expected, matching);
        }
    }

    internal void AssertEventDiaryLayout(bool narrow)
    {
        FocusDiaryEvent();
        var dates = WindowBounds(EventDates);
        var picture = WindowBounds(EventDiaryPicture);
        if (narrow)
            Assert.True(dates.Top >= picture.Bottom, $"Dates {dates} should be below the picture {picture}.");
        else
        {
            Assert.True((dates.Right <= picture.Left || dates.Left >= picture.Right) &&
                dates.Top < picture.Bottom && dates.Bottom > picture.Top,
                $"Dates {dates} should be beside the picture {picture}.");
            Assert.True(Math.Max(picture.Width, picture.Height) > 192);
        }
        Assert.True(OrchidList.IsEffectivelyVisible);
        Assert.Equal(0, ProfileViewer.ScrollBarMaximum.X);
        var selected = SelectedEventDate;
        AssertInWindow(selected);
        foreach (var viewport in selected.GetVisualAncestors().OfType<ScrollViewer>())
            AssertFullyVisible(selected, viewport);
    }

    internal void ResizeEventDiary(bool narrow)
    {
        var selected = EventDates.SelectedIndex;
        var workspace = Find<Grid>("Workspace");
        workspace.Width = narrow ? 720 : 1280;
        workspace.Height = narrow ? 600 : 800;
        Window.UpdateLayout();
        Assert.Equal(new Size(workspace.Width, workspace.Height), workspace.Bounds.Size);
        Assert.Equal(selected, EventDates.SelectedIndex);
        Assert.True(SelectedEventDate.IsKeyboardFocusWithin);
        AssertEventDiaryLayout(narrow);
    }
}
