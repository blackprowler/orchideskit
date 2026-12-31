using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.VisualTree;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    private ScrollViewer ProfileViewer => Find<ScrollViewer>("Profile");
    private Rect NotesRule => WindowBounds(Find<Border>("NotesSection"));
    private Rect HistoryRule => WindowBounds(Find<Border>("HistorySection"));

    internal void AssertProfileFillsPane()
    {
        var pane = WindowBounds(Find<Border>("ProfileSurface"));
        var viewer = WindowBounds(ProfileViewer);
        Assert.True(pane.Right - viewer.Right is >= 0 and <= 24,
            $"Expected only window padding beyond the profile, found {pane.Right - viewer.Right} DIPs.");
        Assert.Equal(WindowBounds(Find<Control>("ReadingArea")).Left, viewer.Left);
    }

    internal (double Left, double Right) AssertStackedProfileEdges(bool overflowing)
    {
        var viewer = ProfileViewer;
        var notes = NotesRule;
        var history = HistoryRule;
        Assert.True(history.Top > notes.Bottom, $"Expected History {history} below Notes {notes}.");
        Assert.Equal(notes.Left, history.Left);
        Assert.Equal(notes.Right, history.Right);
        Assert.Equal(WindowBounds(viewer).Left, notes.Left);
        Assert.Equal(notes.Right, WindowBounds(Find<Control>("ProfileHeading")).Right);
        Assert.Equal(notes.Right, WindowBounds(Find<Control>("Facts")).Right);
        Assert.Equal(history.Right, WindowBounds(VisibleButton(viewer, "Add event")).Right);
        Assert.Equal(history.Right, WindowBounds(TimelineAction(TimelineEntries[0], "Edit")).Right);
        Assert.Equal(0, viewer.ScrollBarMaximum.X);
        Assert.Equal(overflowing, viewer.ScrollBarMaximum.Y > 0);

        var bars = viewer.GetVisualDescendants().OfType<ScrollBar>().Where(b => b.IsEffectivelyVisible);
        if (overflowing)
        {
            var bar = Assert.Single(bars);
            Assert.Equal(Orientation.Vertical, bar.Orientation);
            var track = WindowBounds(bar);
            Assert.Equal(WindowBounds(viewer).Right, track.Right);
            Assert.InRange(track.Left - history.Right, 0, 16);
        }
        else
            Assert.Empty(bars);
        return (notes.Left, notes.Right);
    }

    internal void EnlargeProfileText(double scale = 1.25)
    {
        var resources = Require(Application.Current).Resources;
        string[] sizes = ["CaptionSize", "ControlContentThemeFontSize", "SectionSize", "PlantTitleSize", "ProfileIdSize"];
        foreach (var key in sizes)
            resources[key] = scale * Assert.IsType<double>(resources[key]);
        Window.UpdateLayout();
    }

    internal void AssertWrappedProfileAndTabToActions(Orchid plant)
    {
        var viewer = ProfileViewer;
        var name = VisibleLabel(viewer, plant.Name);
        var notes = VisibleLabel(viewer, plant.Notes);
        foreach (var label in new[] { name, notes })
        {
            Assert.True(label.TextLayout.TextLines.Count > 1);
            Assert.DoesNotContain(label.TextLayout.TextLines, line => line.HasCollapsed);
            Assert.True(label.Bounds.Height >= label.TextLayout.Height && label.Bounds.Width >= label.TextLayout.Width);
            var bounds = WindowBounds(label);
            Assert.True(bounds.Left >= NotesRule.Left && bounds.Right <= NotesRule.Right);
        }

        TabTo(VisibleButton(viewer, "Edit profile"));
        TabTo(VisibleButton(viewer, "Add photos"));
        TabTo(VisibleButton(viewer, "Archive orchid"));
        Press(Window, PhysicalKey.Tab);
        Assert.True(viewer.IsFocused);
        TabTo(VisibleButton(viewer, "Add event"));
        TabTo(TimelineAction(Assert.Single(TimelineEntries), "Edit"));

        void TabTo(Button action)
        {
            Press(Window, PhysicalKey.Tab);
            Assert.True(action.IsFocused, $"Expected Tab to reach {action.Content}.");
            AssertFullyVisible(action, viewer);
            AssertInWindow(action);
            Assert.Equal(0, viewer.Offset.X);
        }
    }

    internal void ReadStackedEvent(string marker, string resize)
    {
        Assert.True(ReadingFocus(resize).Focus(NavigationMethod.Tab));
        SetProfileSpace(resize, wide: false);
        var viewer = ProfileViewer;
        var top = WindowBounds(VisibleLabel(viewer, marker)).Top - WindowBounds(viewer).Top;
        Assert.True(top > viewer.Viewport.Height);
        viewer.Offset = new Vector(0, top - 80);
        Window.UpdateLayout();
    }

    private Control ReadingFocus(string resize) => resize == "divider" ? Find<Thumb>("Divider") : ProfileViewer;

    internal void SetProfileSpace(string resize, bool wide)
    {
        if (resize == "divider")
            Press(Window, wide ? PhysicalKey.Home : PhysicalKey.End);
        else
        {
            // Headless ignores window resizing after Show. Resize its workspace instead.
            Find<Grid>("Workspace").Width = wide ? 1440 : 1280;
            Window.UpdateLayout();
        }
    }

    internal void AssertReadingPosition(Orchid plant, string marker, string resize, bool wide)
    {
        Assert.Equal(plant.Id, SelectedOrchid?.Id);
        Assert.True(ReadingFocus(resize).IsFocused);
        var viewer = ProfileViewer;
        var label = VisibleLabel(viewer, marker);
        AssertFullyVisible(label, viewer);
        Assert.InRange(WindowBounds(label).Top - WindowBounds(viewer).Top, 40, 120);
        if (wide)
        {
            Assert.True(HistoryRule.Left > NotesRule.Right);
            Assert.InRange((HistoryRule.Left - WindowBounds(viewer).Left) / viewer.Viewport.Width, .37, .43);
        }
        else
            AssertStackedProfileEdges(overflowing: true);
    }
}
