using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    public (Rect Add, Rect More, string Route) CollectionHeaderAndPathToActivity()
    {
        var header = Find<Control>("Header");
        var add = VisibleButton(header, "Add orchid");
        var more = VisibleButton(header, "More");
        var action = VisibleButton(header, "Activity");
        Rect Bounds(Control control) => new(RequireValue(control.TranslatePoint(default, Window)), control.Bounds.Size);
        AssertInWindow(add);
        AssertInWindow(more);
        var path = new List<string>();
        while (!action.IsFocused && path.Count < 8)
        {
            Window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.Shift);
            Window.KeyReleaseQwerty(PhysicalKey.Tab, RawInputModifiers.Shift);
            Window.UpdateLayout();
            var focused = Assert.IsAssignableFrom<Control>(Window.FocusManager?.GetFocusedElement());
            path.Add(Require(ControlAutomationPeer.CreatePeerForElement(focused).GetName()));
        }
        Assert.True(action.IsFocused);
        Assert.Contains("Add orchid", path);
        Assert.Contains("More", path);
        Assert.Contains("Select orchids", path);
        return (Bounds(add), Bounds(more), string.Join(" → ", path));
    }

    public void GoToFirstActivityByKeyboard()
    {
        Press(Window, PhysicalKey.Home);
        AssertActivityFocus(0);
    }

    public void PageActivityAndContinueByArrow(bool backwards)
    {
        Press(Window, backwards ? PhysicalKey.PageUp : PhysicalKey.PageDown);
        Dispatcher.UIThread.RunJobs();
        Window.UpdateLayout();
        var focused = Assert.Single(Activity.GetRealizedContainers(), item => item.IsKeyboardFocusWithin);
        var index = Activity.IndexFromContainer(focused);
        AssertActivityFocus(index);
        Assert.InRange(index, 2, ActivityCount - 3);
        Press(Window, backwards ? PhysicalKey.ArrowUp : PhysicalKey.ArrowDown);
        AssertActivityFocus(index + (backwards ? -1 : 1));

        // The extra arrow step puts the starting row a little over one page away.
        var back = backwards ? PhysicalKey.PageDown : PhysicalKey.PageUp;
        Press(Window, back);
        Press(Window, back);
        AssertActivityFocus(backwards ? ActivityCount - 1 : 0);
        Press(Window, backwards ? PhysicalKey.PageUp : PhysicalKey.PageDown);
    }

    public Func<AutomationPeer[]> ObserveAccessibleActivity()
    {
        var list = ControlAutomationPeer.CreatePeerForElement(Activity);
        static IEnumerable<AutomationPeer> Descendants(AutomationPeer peer) =>
            peer.GetChildren().SelectMany(child => Descendants(child).Prepend(child));

        // AT-SPI retains the children from its last query until the list announces a change.
        var peers = Descendants(list).ToArray();
        list.ChildrenChanged += (_, _) => peers = Descendants(list).ToArray();
        return () => peers;
    }

    public void AssertAccessibleActivityFocus(AutomationPeer[] peers, int index, params Orchid[] members)
    {
        var focused = Assert.Single(peers, peer => peer.HasKeyboardFocus());
        Assert.Same(ControlAutomationPeer.CreatePeerForElement(ActivityRow(index)), focused);
        foreach (var member in members)
            Assert.Contains(peers, peer => peer.GetName() == $"{member.Name} #{member.Id}");
    }

    public void AssertCanReadWholeActivityGroupByKeyboard(int count)
    {
        Dispatcher.UIThread.RunJobs();
        Window.UpdateLayout();
        var last = ActivityRow(ActivityCount - 1);
        var viewer = Require(last.FindAncestorOfType<ScrollViewer>());
        var heading = Assert.Single(last.GetVisualDescendants().OfType<TextBlock>(), label =>
            label.IsEffectivelyVisible && label.Text?.Contains(Quantity(count), StringComparison.Ordinal) == true);
        var members = Assert.Single(last.GetVisualDescendants().OfType<ItemsControl>(), c => c.IsEffectivelyVisible);
        Assert.Equal(count, members.ItemCount);
        AssertFullyVisible(heading, viewer);
        AssertFullyVisible(Require(members.ContainerFromIndex(0)), viewer);
        var finalMember = Require(members.ContainerFromIndex(count - 1));
        while (RequireValue(finalMember.TranslatePoint(default, viewer)).Y + finalMember.Bounds.Height > viewer.Viewport.Height)
        {
            var offset = viewer.Offset.Y;
            Press(Window, PhysicalKey.PageDown);
            Dispatcher.UIThread.RunJobs();
            Window.UpdateLayout();
            Assert.True(viewer.Offset.Y > offset, $"Page Down stopped at {viewer.Offset.Y}.");
        }
        AssertFullyVisible(finalMember, viewer);
    }

    public HashSet<string> ReadFullLabelsWhilePagingGroup(bool down)
    {
        var group = ActivityRow(ActivityCount - 1);
        var viewer = Require(group.FindAncestorOfType<ScrollViewer>());
        var key = down ? PhysicalKey.PageDown : PhysicalKey.PageUp;
        var read = new HashSet<string>();
        while (true)
        {
            Dispatcher.UIThread.RunJobs();
            Window.UpdateLayout();
            Assert.True(group.IsKeyboardFocusWithin);
            var viewport = new Rect(viewer.Viewport);
            foreach (var label in group.GetVisualDescendants().OfType<TextBlock>())
            {
                if (label.IsEffectivelyVisible && label.Text is { } text &&
                    viewport.Contains(new Rect(RequireValue(label.TranslatePoint(default, viewer)), label.Bounds.Size)))
                    read.Add(text);
            }

            var top = RequireValue(group.TranslatePoint(default, viewer)).Y;
            if (down ? top + group.Bounds.Height <= viewport.Height : top >= 0)
                return read;
            var before = viewer.Offset.Y;
            Press(Window, key);
            Assert.True(down ? viewer.Offset.Y > before : viewer.Offset.Y < before, $"{key} stopped at {before}.");
        }
    }
}
