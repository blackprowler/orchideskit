using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Xunit;

namespace Orchideskit.Tests;

public sealed partial class CollectionWindowTests
{
    private static Button ProfileAddPhotos(Window window) =>
        VisibleButton(window.FindControl<Panel>("ProfileActions")!, "Add photos");

    private static Button TimelineAddPhotos(ItemsControl timeline, int index) =>
        VisibleButton(timeline.ContainerFromIndex(index)!, "Add photos");

    private static void AssertTimelineActions(ItemsControl timeline, params string[] events)
    {
        var actions = timeline.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible);
        Assert.Equal(events.SelectMany(entry => new[] { $"Edit {entry}", $"Add photos to {entry}" }),
            actions.Select(action => ControlAutomationPeer.CreatePeerForElement(action).GetName()));
    }

    private static void AssertOnlyManualActions(ItemsControl timeline, int index)
    {
        var actions = timeline.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible);
        var edit = TimelineEdit(timeline, index);
        var add = TimelineAddPhotos(timeline, index);
        Assert.Collection(actions, first => Assert.Same(edit, first), second => Assert.Same(add, second));
        Assert.True(edit.IsEffectivelyEnabled);
        Assert.True(add.IsEffectivelyEnabled);
    }

    private static void TabThroughHistory(Window window, ItemsControl timeline, int last)
    {
        for (var index = 0; index <= last; index++)
        {
            Press(window, PhysicalKey.Tab);
            Assert.True(TimelineEdit(timeline, index).IsFocused);
            if (index == last)
                return;
            Press(window, PhysicalKey.Tab);
            Assert.True(TimelineAddPhotos(timeline, index).IsFocused);
        }
    }

    private static void TabPastPhotoPicker(Window editor)
    {
        Press(editor, PhysicalKey.Tab);
        Assert.True(VisibleButton(editor, "Add photos").IsFocused);
        Press(editor, PhysicalKey.Tab);
        Assert.True(VisibleButton(editor, "Save changes").IsFocused);
    }
}
