using Avalonia;
using Avalonia.Headless;
using Avalonia.Input;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    internal void DragInsideMagnifiedPicture()
    {
        for (var i = 0; i < 3; i++)
            UsePhotoControl(Window, ViewerCommand(ZoomIn), keyboard: false);
        AssertScale("175%");
        var viewport = WindowBounds(PictureViewport);
        var start = viewport.Center;
        var drag = new Vector(60, 0);
        var end = start + drag;
        Assert.True(viewport.Contains(end));
        Assert.True(DisplayedPhoto().Contains(new Rect(viewport.Size).Center + drag));
        var before = DisplayedPhoto().Center;
        Window.MouseDown(start, MouseButton.Left);
        Window.MouseMove(end, RawInputModifiers.LeftMouseButton);
        Window.MouseUp(end, MouseButton.Left);
        Window.UpdateLayout();
        Assert.True(DisplayedPhoto().Center.X > before.X);
    }

    internal void PanOriginalWithShiftRight()
    {
        var before = DisplayedPhoto().Center;
        ViewerKey(PhysicalKey.ArrowRight, RawInputModifiers.Shift);
        Assert.True(DisplayedPhoto().Center.X < before.X);
        AssertScale("175%");
    }

    internal void AssertOriginalCentered()
    {
        Assert.True(ViewerCommand(BackToPreview).IsEffectivelyEnabled);
        AssertScale("Fit");
        var center = new Rect(PictureViewport.Bounds.Size).Center;
        var photo = DisplayedPhoto();
        Assert.InRange(Math.Abs(photo.Center.X - center.X), 0, 0.5);
        Assert.InRange(Math.Abs(photo.Center.Y - center.Y), 0, 0.5);
    }
}
