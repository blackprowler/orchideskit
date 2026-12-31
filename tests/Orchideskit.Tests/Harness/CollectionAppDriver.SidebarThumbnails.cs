using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Xunit;
using IconPath = Avalonia.Controls.Shapes.Path;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    private ListBoxItem SidebarRow(long id)
    {
        var plant = Assert.Single(VisibleOrchids, item => item.Id == id);
        return Assert.IsType<ListBoxItem>(OrchidList.ContainerFromItem(plant));
    }

    private Control VisibleSidebarRow(long id) => OrchidList.IsEffectivelyVisible
        ? SidebarRow(id)
        : Choice(Assert.Single(VisibleOrchids, plant => plant.Id == id));

    // Measure the occupied space, including when neither a picture nor a sprout has arrived.
    // The drawing and its clip can both be square, so take the outermost matching control.
    private static Control ReservedSidebarSquare(Control row)
    {
        var square = row.GetVisualDescendants().OfType<Control>().FirstOrDefault(control =>
            control.IsEffectivelyVisible && control.Bounds.Size == new Size(32, 32));
        if (square is null)
            Assert.Fail($"Expected a reserved 32 DIP photo or sprout square for {AccessibleName(row)}.");
        return square;
    }

    internal static void AssertSidebarNamePosition(Window window, ListBoxItem row, TextBlock name)
    {
        var square = ReservedSidebarSquare(row);
        var left = RequireValue(square.TranslatePoint(default, window)).X;
        Assert.Equal(22, left);
        Assert.Equal(left + square.Bounds.Width + 8, RequireValue(name.TranslatePoint(default, window)).X);
    }

    private Control SidebarSquare(long id)
    {
        Window.UpdateLayout();
        var square = ReservedSidebarSquare(VisibleSidebarRow(id));
        AssertInWindow(square);
        return square;
    }

    private static Image? SidebarPicture(Control row) => row.GetVisualDescendants().OfType<Image>()
        .SingleOrDefault(image => image.IsEffectivelyVisible && image.Source is Bitmap);

    private async Task<Image> SidebarPictureAsync(long id)
    {
        var square = WindowBounds(SidebarSquare(id));
        var row = VisibleSidebarRow(id);
        await WaitUntilAsync(() => SidebarPicture(row) is not null);
        Assert.Same(row, VisibleSidebarRow(id));
        Assert.Equal(square, WindowBounds(SidebarSquare(id)));
        var image = Require(SidebarPicture(row));
        Assert.Equal(square, WindowBounds(image));
        Assert.True(image.Stretch is Stretch.UniformToFill or Stretch.Uniform);
        return image;
    }

    internal async Task AssertSidebarPixelsAsync(long id, string quadrants)
    {
        var image = await SidebarPictureAsync(id);
        var size = Assert.IsAssignableFrom<Bitmap>(image.Source).PixelSize;
        // The diary grid uses 384-pixel thumbnails. A 32 DIP sidebar slot should
        // not retain a grid-sized bitmap or the full optimized picture.
        Assert.InRange(Math.Max(size.Width, size.Height), 32, 383);
        AssertDisplayedPicture(image, size.Width, size.Height, quadrants);
    }

    internal async Task AssertSidebarSproutAsync(long id)
    {
        var square = SidebarSquare(id);
        var row = VisibleSidebarRow(id);
        // A checkbox has a separate check mark outside the photo slot.
        IEnumerable<Control> Contents() => square.GetVisualDescendants().OfType<Control>().Prepend(square);
        await WaitUntilAsync(() => Contents().Any(IsSprout));
        Window.UpdateLayout();
        Assert.Null(SidebarPicture(row));
        var sprout = Assert.Single(Contents(), IsSprout);
        var glyph = WindowBounds(sprout);
        var frame = WindowBounds(square);
        Assert.True(glyph.Width > 0 && glyph.Height > 0 && frame.Contains(glyph));
        Assert.InRange(Math.Abs(glyph.Center.X - frame.Center.X), 0, 0.5);
        Assert.InRange(Math.Abs(glyph.Center.Y - frame.Center.Y), 0, 0.5);

        static bool IsSprout(Control item) => item.IsEffectivelyVisible && item is
            IconPath { Data: not null } or Border { Background: DrawingBrush { Drawing: not null } } or
            Image { Source: DrawingImage };
    }

    private static void AssertOneSidebarTarget(Control row, Orchid plant)
    {
        var peer = ControlAutomationPeer.CreatePeerForElement(row);
        Assert.Equal($"{plant.Name}, ID {plant.Id}", peer.GetName());
        Assert.DoesNotContain(row.GetVisualDescendants().OfType<Control>(), child =>
            child.IsEffectivelyVisible && child.Focusable);
        Assert.DoesNotContain(Children(peer), child =>
            child.IsControlElement() && !string.IsNullOrWhiteSpace(child.GetName()));

        static IEnumerable<AutomationPeer> Children(AutomationPeer parent) =>
            parent.GetChildren().SelectMany(child => Children(child).Prepend(child));
    }

    private int AssertSidebarRows(Orchid[] plants)
    {
        var viewer = SidebarScroll;
        Assert.True(viewer.ScrollBarMaximum.Y > 0);
        Assert.Equal(0, viewer.ScrollBarMaximum.X);
        var right = new List<double>();
        foreach (var plant in plants)
        {
            var row = SidebarRow(plant.Id);
            var frame = WindowBounds(SidebarSquare(plant.Id));
            AssertOneSidebarTarget(row, plant);
            AssertFullyVisible(row, viewer);
            var bounds = WindowBounds(row);
            var name = ReadableLabel(row, plant.Name, allowWrapping: true);
            var number = ReadableLabel(row, $"#{plant.Id}");
            Assert.True(bounds.Height >= 40 && bounds.Contains(frame));
            Assert.InRange(Math.Abs(frame.Center.Y - bounds.Center.Y), 0, 0.5);
            Assert.True(frame.Right < WindowBounds(name).Left);
            Assert.True(WindowBounds(name).Right < WindowBounds(number).Left);
            Assert.True(bounds.Contains(WindowBounds(number)));
            right.Add(WindowBounds(number).Right);
        }
        Assert.Single(right.Distinct());
        return VisibleLabel(SidebarRow(plants[^1].Id), plants[^1].Name).TextLayout.TextLines.Count;
    }

    internal async Task ExerciseSidebarRowsAsync(bool dark)
    {
        ShowHistoryTheme(dark);
        var plants = VisibleOrchids.Take(3).ToArray();
        var first = plants[0];
        var second = plants[1];
        await SidebarPictureAsync(first.Id);
        await AssertSidebarSproutAsync(second.Id);
        Assert.Equal(40, SidebarRow(first.Id).Bounds.Height);
        EnlargeProfileText();
        Click(Window, SidebarSquare(first.Id));
        AssertSelectedProfile(first);
        Assert.False(ProfileHeadingFocused);
        Press(Window, PhysicalKey.ArrowDown);
        AssertSelectedProfile(second);
        var row = SidebarRow(second.Id);
        Assert.True(row.IsFocused && row.IsSelected);
        var focus = Assert.IsAssignableFrom<ISolidColorBrush>(row.BorderBrush).Color;
        var grid = Require(VisibleLabel(row, second.Name).FindAncestorOfType<Grid>());
        var marker = Assert.Single(grid.Children.OfType<Border>(), border =>
            border.IsEffectivelyVisible && Grid.GetColumn(border) == 0);
        Assert.Equal(3, marker.Bounds.Width);
        Assert.True(WindowBounds(marker).Right < WindowBounds(SidebarSquare(second.Id)).Left);
        Press(Window, PhysicalKey.Tab);
        var divider = Find<Thumb>("Divider");
        Assert.True(divider.IsFocused && row.IsSelected && marker.IsEffectivelyVisible);
        Assert.NotEqual(focus, (row.BorderBrush as ISolidColorBrush)?.Color);

        Press(Window, PhysicalKey.End);
        var regular = AssertSidebarRows(plants);
        Press(Window, PhysicalKey.Home);
        Assert.Equal(240, Find<Grid>("Workspace").ColumnDefinitions[0].ActualWidth);
        Assert.True(AssertSidebarRows(plants) > regular, "The long name should wrap onto more lines at 240 DIPs.");
        Assert.True(SidebarRow(plants[^1].Id).Bounds.Height > 40);
        Press(Window, PhysicalKey.End);
        Assert.Equal(regular, AssertSidebarRows(plants));
        Assert.True(divider.IsFocused && row.IsSelected && marker.IsEffectivelyVisible);

        Click(Window, SidebarSquare(second.Id));
        var photo = SidebarSquare(first.Id);
        Click(Window, photo);
        Click(Window, photo);
        Assert.True(ProfileHeadingFocused);
        AssertSelectedProfile(first);
    }
}
