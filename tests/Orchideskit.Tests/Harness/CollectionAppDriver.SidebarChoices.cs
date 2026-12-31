using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.VisualTree;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    internal async Task AssertNarrowPhotoChoicesAsync(Orchid pictured, Orchid empty)
    {
        var divider = Find<Thumb>("Divider");
        Assert.True(divider.Focus(NavigationMethod.Tab));
        Press(Window, PhysicalKey.Home);
        Assert.Equal(240, Find<Grid>("Workspace").ColumnDefinitions[0].ActualWidth);
        await SidebarPictureAsync(pictured.Id);
        await AssertSidebarSproutAsync(empty.Id);
        Assert.Equal(AssertReadablePhotoChoice(pictured), AssertReadablePhotoChoice(empty));
    }

    private double AssertReadablePhotoChoice(Orchid plant)
    {
        var box = Choice(plant);
        AssertOneSidebarTarget(box, plant);
        Assert.Equal(plant.Notes, ControlAutomationPeer.CreatePeerForElement(box).GetHelpText());
        var scroll = Require(box.FindAncestorOfType<ScrollViewer>());
        Assert.Equal(0, scroll.ScrollBarMaximum.X);
        AssertFullyVisible(box, scroll);
        var frame = WindowBounds(SidebarSquare(plant.Id));
        var name = ReadableLabel(box, plant.Name, allowWrapping: true);
        var id = ReadableLabel(box, $"#{plant.Id}");
        var note = ReadableLabel(box, plant.Notes, allowWrapping: true);
        Assert.True(name.TextLayout.TextLines.Count > 1);
        Assert.True(frame.Right < WindowBounds(name).Left);
        Assert.True(WindowBounds(name).Right < WindowBounds(id).Left);
        Assert.True(WindowBounds(note).Top >= WindowBounds(name).Bottom);
        Assert.False(frame.Intersects(WindowBounds(note)));
        var bounds = WindowBounds(box);
        Assert.True(bounds.Contains(frame) && bounds.Contains(WindowBounds(name)));
        Assert.True(bounds.Contains(WindowBounds(id)) && bounds.Contains(WindowBounds(note)));
        return WindowBounds(id).Right;
    }

    internal void ClickChoicePhotoOnce(Orchid plant)
    {
        var box = Choice(plant);
        Assert.False(box.IsChecked);
        Assert.NotNull(SidebarPicture(box));
        var changes = 0;
        void Observe(object? sender, AvaloniaPropertyChangedEventArgs change)
        {
            if (change.Property == ToggleButton.IsCheckedProperty)
                changes++;
        }

        box.PropertyChanged += Observe;
        try
        {
            Click(Window, SidebarSquare(plant.Id));
            Assert.Equal(1, changes);
            Assert.True(box.IsChecked);
        }
        finally
        {
            box.PropertyChanged -= Observe;
        }
    }

    internal void TabOutOfPhotoChoices()
    {
        Assert.Contains(VisibleChoices, box => box.IsFocused);
        Press(Window, PhysicalKey.Tab);
        Assert.True(Find<Thumb>("Divider").IsFocused);
        Assert.DoesNotContain(VisibleChoices, box => box.IsKeyboardFocusWithin);
    }
}
