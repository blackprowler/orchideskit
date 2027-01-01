using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Orchideskit;

internal sealed partial class ProfileAlbum
{
    private readonly MatrixTransform _transform = new();
    private Bitmap? _original;
    private int _scale = 100;
    private Vector _pan;
    private IPointer? _drag;
    private Point _origin;

    internal bool LoadingOriginal { get; private set; }
    internal bool HasSelection => Selected is not null || EventPreview is not null;
    internal Button ReturnAction => ExitScreen.IsVisible ? ExitScreen : BackAction;
    internal event Action? ScreenRequested;

    private void WireViewer()
    {
        Picture.RenderTransform = _transform;
        Picture.SizeChanged += (_, _) => TransformPicture();
        Stage.SizeChanged += (_, _) => TransformPicture();
        Stage.PointerPressed += PressStage;
        Stage.PointerMoved += DragPicture;
        Stage.PointerReleased += (_, e) =>
        {
            if (e.Pointer == _drag)
                e.Pointer.Capture(null);
        };
        Stage.PointerCaptureLost += (_, _) => _drag = null;
        ZoomOut.Click += (_, _) => Zoom(_scale - 25);
        ZoomIn.Click += (_, _) => Zoom(_scale + 25);
        FitAction.Click += (_, _) => Zoom(100);
        OriginalAction.Click += (_, _) =>
        {
            if (BackToPreview())
                return;
            LoadingOriginal = true;
            ViewerNotice.Text = "Opening original…";
            OriginalAction.Content = "Back to preview";
            PicturesRequested?.Invoke();
        };
        EnterScreen.Click += (_, _) => ScreenRequested?.Invoke();
        ExitScreen.Click += (_, _) => ScreenRequested?.Invoke();
    }

    internal void ShowScreenNotice(string notice)
    {
        if (ExitScreen.IsVisible)
            ScreenNotice.Text = notice;
    }

    internal void SetFullScreen(bool full)
    {
        ExitScreen.IsVisible = full;
        ScreenNotice.Text = null;
        BackAction.IsVisible = AlbumHeading.IsVisible = Rows.IsVisible = EnterScreen.IsVisible = !full;
        TitleBar.MinHeight = full ? 56 : 0;
        Commands.MaxWidth = Tools.MaxWidth = full ? 620 : double.PositiveInfinity;
        Viewer.Classes.Set("expanded", full);
        KeyboardNavigation.SetTabNavigation(this, full ? KeyboardNavigationMode.Cycle : KeyboardNavigationMode.Continue);
        Gallery.Height = double.NaN;
        Gallery.MaxHeight = double.PositiveInfinity;
        LayoutDiary(Diary.Bounds.Width);
    }

    internal void FocusScreen()
    {
        if (Gallery.IsVisible)
            FocusControl(Tiles.Children[PhotoIndex]);
        else if (Next.IsEnabled || Previous.IsEnabled)
            FocusControl(Next.IsEnabled ? Next : Previous);
        else
            FocusControl(ZoomIn.IsEnabled ? ZoomIn : ZoomOut);
    }

    // Copy directly from the oriented pixels. Never encode a second, lossy copy or
    // use the preview cache for the unedited image.
    internal static Bitmap DecodeOriginal(byte[] bytes)
    {
        using var image = PhotoImage.Original(bytes);
        return CopyPixels(image);
    }

    internal static Bitmap CopyPixels(SkiaSharp.SKImage image)
    {
        using var pixels = image.PeekPixels() ?? throw new IOException("Could not read the picture.");
        var format = pixels.ColorType == SkiaSharp.SKColorType.Bgra8888 ? PixelFormat.Bgra8888 : PixelFormat.Rgba8888;
        return new Bitmap(format, AlphaFormat.Premul, pixels.GetPixels(), new PixelSize(image.Width, image.Height),
            new Vector(96, 96), pixels.RowBytes);
    }

    internal void ShowOriginal(Bitmap original)
    {
        LoadingOriginal = false;
        ViewerNotice.Text = null;
        _original = original;
        DisplayPicture();
        Zoom(100);
    }

    internal void OriginalFailed()
    {
        LoadingOriginal = false;
        OriginalAction.Content = "Open original";
        ViewerNotice.Text = "Couldn’t open the original. Check the stored photo and try again.";
    }

    internal bool BackToPreview()
    {
        if (_original is null && !LoadingOriginal)
            return false;

        var pending = LoadingOriginal;
        ResetInspection(showPreview: true);
        if (pending)
            PicturesRequested?.Invoke();
        return true;
    }

    private void ResetInspection(bool showPreview = false)
    {
        var old = _original;
        _original = null;
        if (showPreview)
            DisplayPicture();
        else
            Picture.Source = null;
        old?.Dispose();
        LoadingOriginal = false;
        OriginalAction.Content = "Open original";
        ViewerNotice.Text = null;
        Zoom(100);
    }

    private bool InspectKey(KeyEventArgs e)
    {
        if (e.KeyModifiers is not (KeyModifiers.None or KeyModifiers.Shift))
            return false;
        if (e.KeyModifiers == KeyModifiers.Shift && _scale > 100 && PanWithKey(e.Key))
            return true;

        var scale = e.Key switch
        {
            Key.OemPlus or Key.Add => _scale + 25,
            Key.OemMinus or Key.Subtract => _scale - 25,
            Key.D0 or Key.NumPad0 => 100,
            _ => ScaleFromText(e.KeyText)
        };
        if (scale is null)
            return false;
        Zoom(scale.Value);
        return true;
    }

    private int? ScaleFromText(string? text) => text switch
    {
        "+" or "=" => _scale + 25,
        "-" => _scale - 25,
        "0" => 100,
        _ => null
    };

    private bool PanWithKey(Key key)
    {
        var distance = key switch
        {
            Key.Right => new Vector(-45, 0),
            Key.Left => new Vector(45, 0),
            Key.Down => new Vector(0, -45),
            Key.Up => new Vector(0, 45),
            _ => default
        };
        if (distance == default)
            return false;
        _pan += distance;
        TransformPicture();
        return true;
    }

    private void PressStage(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(Stage).Properties.IsLeftButtonPressed || _drag is not null)
            return;
        if (e.ClickCount == 2)
        {
            e.Handled = true;
            ScreenRequested?.Invoke();
        }
        else if (_scale > 100)
        {
            Stage.Focus(NavigationMethod.Pointer);
            _origin = e.GetPosition(Stage) - _pan;
            e.Pointer.Capture(Stage);
            _drag = e.Pointer;
            e.Handled = true;
        }
    }

    private void DragPicture(object? sender, PointerEventArgs e)
    {
        if (e.Pointer != _drag)
            return;
        _pan = e.GetPosition(Stage) - _origin;
        TransformPicture();
    }

    private void Zoom(int percent)
    {
        _scale = Math.Clamp(percent, 100, 400);
        if (_scale == 100)
        {
            _drag?.Capture(null);
            _pan = default;
        }
        var moveFocus = (ZoomOut.IsFocused && _scale == 100) || (ZoomIn.IsFocused && _scale == 400);
        ZoomOut.IsEnabled = _scale > 100;
        ZoomIn.IsEnabled = _scale < 400;
        ScaleLabel.Text = _scale == 100 ? "Fit" : _scale.ToString(CultureInfo.InvariantCulture) + "%";
        TransformPicture();
        if (moveFocus)
            FocusControl(ZoomIn.IsEnabled ? ZoomIn : ZoomOut);
    }

    private void TransformPicture()
    {
        var factor = _scale / 100d;
        if (Picture.Source is { } source && Stage.Bounds.Height > 0 && Picture.Bounds.Width > 0)
        {
            var fit = Picture.Stretch.CalculateSize(Picture.Bounds.Size, source.Size, Picture.StretchDirection);
            var x = Math.Max(0, (fit.Width * factor - Stage.Bounds.Width) / 2);
            var y = Math.Max(0, (fit.Height * factor - Stage.Bounds.Height) / 2);
            _pan = new Vector(Math.Clamp(_pan.X, -x, x), Math.Clamp(_pan.Y, -y, y));
        }
        _transform.Matrix = new Matrix(factor, 0, 0, factor, _pan.X, _pan.Y);
    }
}
