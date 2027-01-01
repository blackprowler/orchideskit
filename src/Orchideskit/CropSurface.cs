using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Orchideskit;

internal sealed class CropSurface : Panel
{
    private const double PaddingAroundImage = 10;
    private readonly Image _photo = new() { Stretch = Stretch.Fill, UseLayoutRounding = false };
    private readonly Outline _outline = new() { UseLayoutRounding = false };
    private sealed record Drag(IPointer Pointer, Point Start, PhotoSelection Selection, (bool Left, bool Top)? Corner);
    private Drag? _drag;

    public CropSurface()
    {
        Children.Add(_photo);
        Children.Add(_outline);
        AutomationProperties.SetAccessibilityView(_outline, AccessibilityView.Raw);
        PointerPressed += BeginDrag;
        PointerMoved += DragSelection;
        PointerReleased += (_, e) =>
        {
            if (_drag?.Pointer == e.Pointer)
                e.Pointer.Capture(null);
        };
        PointerCaptureLost += (_, _) => _drag = null;
        SizeChanged += (_, _) => EndDrag();
    }

    internal event Action<PhotoSelection>? Changed;

    internal void SetPhoto(Bitmap picture, long id)
    {
        _photo.Source = picture;
        AutomationProperties.SetName(_photo, $"Whole photo #{id}");
    }

    internal void Release()
    {
        EndDrag();
        var picture = _photo.Source as Bitmap;
        _photo.Source = null;
        picture?.Dispose();
    }

    internal void Show(PhotoSelection selection)
    {
        if (_outline.Selection?.Turns != selection.Turns)
        {
            EndDrag();
            _photo.RenderTransform = new RotateTransform(selection.Turns * 90);
            InvalidateArrange();
        }
        _outline.Selection = selection;
        _outline.InvalidateVisual();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        _photo.Measure(Size.Infinity);
        _outline.Measure(availableSize);
        return default;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (_outline.Selection is not { } selection)
            return finalSize;

        // Fit using the exact oriented dimensions, even if the bounded raster was rounded.
        var scale = Math.Max(0, Math.Min((finalSize.Width - 2 * PaddingAroundImage) / selection.Width,
            (finalSize.Height - 2 * PaddingAroundImage) / selection.Height));
        var displayWidth = selection.Width * scale;
        var displayHeight = selection.Height * scale;
        var imageSize = selection.Turns % 2 == 0
            ? new Size(displayWidth, displayHeight)
            : new Size(displayHeight, displayWidth);
        var bounds = new Rect(finalSize);
        _photo.Arrange(bounds.CenterRect(new Rect(imageSize)));
        _outline.Arrange(bounds.CenterRect(new Rect(0, 0, displayWidth, displayHeight)));
        return finalSize;
    }

    private void EndDrag() => _drag?.Pointer.Capture(null);

    private void BeginDrag(object? sender, PointerPressedEventArgs e)
    {
        if (_drag is not null || _outline.Selection is not { } selection ||
            !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;

        var start = e.GetPosition(_outline);
        var box = _outline.Box(selection);
        var corner = CornerAt(box, start);
        if (corner is null && !box.Contains(start))
            return;

        e.Pointer.Capture(this);
        _drag = new(e.Pointer, start, selection, corner);
        e.Handled = true;
    }

    private static (bool Left, bool Top)? CornerAt(Rect box, Point point)
    {
        var left = point.X <= box.Center.X;
        var top = point.Y <= box.Center.Y;
        var dx = Math.Abs(point.X - (left ? box.Left : box.Right));
        var dy = Math.Abs(point.Y - (top ? box.Top : box.Bottom));
        // Even a small selection has a centre to drag. Keep the outside of each handle available.
        var reachX = point.X > box.Left && point.X < box.Right ? Math.Min(12, box.Width / 3) : 12;
        var reachY = point.Y > box.Top && point.Y < box.Bottom ? Math.Min(12, box.Height / 3) : 12;
        return dx <= reachX && dy <= reachY ? (left, top) : null;
    }

    private void DragSelection(object? sender, PointerEventArgs e)
    {
        if (_drag is not { } drag || e.Pointer != drag.Pointer)
            return;

        var delta = e.GetPosition(_outline) - drag.Start;
        var start = drag.Selection;
        var dx = (int)Math.Round(Math.Clamp(delta.X / _outline.Bounds.Width, -1, 1) * start.Width);
        var dy = (int)Math.Round(Math.Clamp(delta.Y / _outline.Bounds.Height, -1, 1) * start.Height);
        Changed?.Invoke(drag.Corner is { } corner
            ? start.Resize(corner.Left, corner.Top, dx, dy)
            : start.Move(dx, dy));
        e.Handled = true;
    }

    private sealed class Outline : Control
    {
        private readonly Pen _outer = new(Brushes.Black, 4);
        private readonly Pen _inner = new(Brushes.White, 2);
        private readonly Pen _handle = new(Brushes.Black, 2);
        internal PhotoSelection? Selection { get; set; }

        internal Rect Box(PhotoSelection selection)
        {
            var trim = selection.Trim;
            var x = Bounds.Width / selection.Width;
            var y = Bounds.Height / selection.Height;
            return new Rect(trim.Left * x, trim.Top * y,
                (selection.Width - trim.Left - trim.Right) * x, (selection.Height - trim.Top - trim.Bottom) * y);
        }

        public override void Render(DrawingContext context)
        {
            if (Selection is not { } selection)
                return;

            var area = Box(selection);
            using (context.PushOpacity(0.4))
            {
                Shade(context, 0, 0, Bounds.Width, area.Top);
                Shade(context, 0, area.Bottom, Bounds.Width, Bounds.Height - area.Bottom);
                Shade(context, 0, area.Top, area.Left, area.Height);
                Shade(context, area.Right, area.Top, Bounds.Width - area.Right, area.Height);
            }

            // Outline both tones against the photograph, including on an all-black or white edge.
            context.DrawRectangle(null, _outer, area);
            context.DrawRectangle(null, _inner, area);
            DrawHandle(context, area.TopLeft);
            DrawHandle(context, area.TopRight);
            DrawHandle(context, area.BottomLeft);
            DrawHandle(context, area.BottomRight);
        }

        private static void Shade(DrawingContext context, double x, double y, double width, double height)
        {
            if (width > 0 && height > 0)
                context.DrawRectangle(Brushes.Black, null, new Rect(x, y, width, height));
        }

        private void DrawHandle(DrawingContext context, Point corner) =>
            context.DrawRectangle(Brushes.White, _handle, new Rect(corner.X - 6, corner.Y - 6, 12, 12));
    }
}
