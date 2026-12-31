using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    // Measure the image after layout and transforms, within the clipping viewport.
    // The control's bounds alone can include letterboxing and omit the magnification.
    private Control PictureViewport =>
        SelectedPicture.GetVisualAncestors().OfType<Control>().First(control => control.ClipToBounds);

    private Rect DisplayedPhoto()
    {
        var image = SelectedPicture;
        var size = image.Stretch.CalculateSize(image.Bounds.Size, Require(image.Source).Size, image.StretchDirection);
        var content = new Rect(image.Bounds.Size).CenterRect(new Rect(size));
        return content.TransformToAABB(RequireValue(image.TransformToVisual(PictureViewport)));
    }

    internal void AssertFittedPicture()
    {
        AssertScale("Fit");
        Assert.True(ViewerCommand(OpenOriginal).IsEffectivelyEnabled);
        var viewport = new Rect(PictureViewport.Bounds.Size);
        var image = DisplayedPhoto();
        Assert.True(image.Width > 0 && image.Height > 0);
        Assert.Equal(Stretch.Uniform, SelectedPicture.Stretch);
        Assert.InRange(Math.Abs(image.Center.X - viewport.Center.X), 0, 0.5);
        Assert.InRange(Math.Abs(image.Center.Y - viewport.Center.Y), 0, 0.5);
        Assert.InRange(Math.Max(image.Width / viewport.Width, image.Height / viewport.Height), .99, 1.01);
    }

    internal void MagnifyPicture(bool keyboard)
    {
        if (keyboard)
            ViewerKey(PhysicalKey.Equal, RawInputModifiers.Shift);
        else
            UsePhotoControl(Window, ViewerCommand(ZoomIn), keyboard: false);
        AssertScale("125%");
    }

    internal void FitPicture(bool keyboard)
    {
        if (keyboard)
            Press(Window, PhysicalKey.Digit0);
        else
            UsePhotoControl(Window, ViewerCommand(FitToWindow), keyboard: false);
        AssertScale("Fit");
    }

    internal void InspectBothCorners(bool keyboard)
    {
        AssertFittedPicture();
        var fit = DisplayedPhoto();
        if (keyboard)
        {
            ViewerKey(PhysicalKey.Equal, RawInputModifiers.Control);
            ViewerKey(PhysicalKey.F, RawInputModifiers.Control);
            Assert.Equal(WindowState.Normal, Window.WindowState);
            AssertFittedPicture();
        }
        MagnifyPicture(keyboard);
        for (var scale = 150; scale <= 400; scale += 25)
        {
            if (keyboard)
                Press(Window, PhysicalKey.Equal);
            else
                UsePhotoControl(Window, ViewerCommand(ZoomIn), keyboard: false);
            AssertScale(scale.ToString(CultureInfo.InvariantCulture) + "%");
        }
        if (keyboard)
        {
            Press(Window, PhysicalKey.Equal);
            AssertScale("400%");
        }
        var zoom = DisplayedPhoto();
        Assert.InRange(Math.Abs(zoom.Width - fit.Width * 4), 0, 1);
        Assert.InRange(Math.Abs(zoom.Height - fit.Height * 4), 0, 1);
        PanToCorner(keyboard, bottomRight: true);
        PanToCorner(keyboard, bottomRight: false);
        Assert.Equal(2L, SelectedPhotoId);
        ResizeMagnifiedPicture();
        if (keyboard)
            Press(Window, PhysicalKey.Minus);
        else
            UsePhotoControl(Window, ViewerCommand(ZoomOut), keyboard: false);
        AssertScale("375%");
        Assert.True(DisplayedPhoto().Width < zoom.Width);
    }

    private void PanToCorner(bool keyboard, bool bottomRight)
    {
        var viewport = new Rect(PictureViewport.Bounds.Size);
        if (keyboard)
            PanWithArrows(bottomRight);
        else
            DragToCorner(bottomRight);
        var photo = DisplayedPhoto();
        Assert.True(photo.Width > viewport.Width && photo.Height > viewport.Height);
        Assert.InRange(Math.Abs(bottomRight ? photo.Right - viewport.Right : photo.Left), 0, 1);
        Assert.InRange(Math.Abs(bottomRight ? photo.Bottom - viewport.Bottom : photo.Top), 0, 1);
    }

    private void PanWithArrows(bool bottomRight)
    {
        var horizontal = bottomRight ? PhysicalKey.ArrowRight : PhysicalKey.ArrowLeft;
        var vertical = bottomRight ? PhysicalKey.ArrowDown : PhysicalKey.ArrowUp;
        for (var i = 0; i < 80; i++)
        {
            var previous = DisplayedPhoto();
            ViewerKey(horizontal, RawInputModifiers.Shift);
            ViewerKey(vertical, RawInputModifiers.Shift);
            if (previous == DisplayedPhoto())
                break;
        }
    }

    private void DragToCorner(bool bottomRight)
    {
        // Start the return drag away from the first press so it cannot be a double-click.
        var start = WindowBounds(PictureViewport).Center + new Vector(bottomRight ? -12 : 12, 0);
        var distance = bottomRight ? -4000 : 4000;
        var end = start + new Vector(distance, distance);
        Window.MouseDown(start, MouseButton.Left);
        Window.MouseMove(end, RawInputModifiers.LeftMouseButton);
        Window.MouseUp(end, MouseButton.Left);
        Window.UpdateLayout();
        var released = DisplayedPhoto();
        Window.MouseMove(start);
        Assert.Equal(released, DisplayedPhoto());
    }

    private void ResizeMagnifiedPicture()
    {
        var workspace = Find<Grid>("Workspace");
        foreach (var width in new[] { 720, 1280 })
        {
            workspace.Width = width;
            Window.UpdateLayout();
            AssertScale("400%");
            var viewport = new Rect(PictureViewport.Bounds.Size);
            var image = DisplayedPhoto();
            Assert.True(image.Left <= 1 && image.Top <= 1);
            Assert.True(image.Right >= viewport.Right - 1 && image.Bottom >= viewport.Bottom - 1);
            Assert.True(image.Center.X > viewport.Center.X && image.Center.Y > viewport.Center.Y);
        }
    }

    internal void AssertMagnifiedOriginal(int width, int height, string quadrants)
    {
        Assert.True(ViewerCommand(BackToPreview).IsEffectivelyEnabled);
        AssertScale("125%");
        AssertDisplayedPicture(SelectedPicture, width, height, quadrants);
        var viewport = PictureViewport.Bounds.Size;
        var image = DisplayedPhoto();
        Assert.InRange(Math.Max(image.Width / viewport.Width, image.Height / viewport.Height), 1.24, 1.26);
    }
}
