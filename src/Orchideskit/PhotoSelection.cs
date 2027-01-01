namespace Orchideskit;

internal enum TrimEdge { Left, Top, Right, Bottom }

internal readonly record struct PhotoTrim(int Left, int Top, int Right, int Bottom);

// Dimensions and insets are whole original pixels in the displayed orientation.
// Only the view maps them to the smaller editing image and screen coordinates.
internal sealed record PhotoSelection(int Width, int Height, PhotoTrim Trim, int Turns)
{
    internal static PhotoSelection Open(int width, int height, PhotoCrop crop, int turns)
    {
        var trim = new PhotoTrim((int)crop.X, (int)crop.Y,
            width - (int)(crop.X + crop.Width), height - (int)(crop.Y + crop.Height));
        var selection = new PhotoSelection(width, height, trim, 0);
        for (var index = 0; index < turns; index++)
            selection = selection.Rotate(right: true);
        return selection;
    }

    internal PhotoSelection Rotate(bool right)
    {
        var trim = right
            ? new PhotoTrim { Left = Trim.Bottom, Top = Trim.Left, Right = Trim.Top, Bottom = Trim.Right }
            : new PhotoTrim { Left = Trim.Top, Top = Trim.Right, Right = Trim.Bottom, Bottom = Trim.Left };
        return this with { Width = Height, Height = Width, Trim = trim, Turns = (Turns + (right ? 1 : 3)) % 4 };
    }

    private PhotoSelection CameraOrientation()
    {
        var selection = this;
        while (selection.Turns != 0)
            selection = selection.Rotate(right: false);
        return selection;
    }

    internal PhotoSelection Reset() => CameraOrientation() with { Trim = default };

    internal PhotoFrame ApplyTo(PhotoFrame opening)
    {
        var camera = CameraOrientation();
        var trim = camera.Trim;
        var crop = trim == default ? null : new PhotoCrop(trim.Left, trim.Top,
            camera.Width - trim.Left - trim.Right, camera.Height - trim.Top - trim.Bottom);
        return opening with { Crop = crop, Turns = Turns };
    }

    internal PhotoSelection SetEdge(TrimEdge edge, int value)
    {
        var trim = edge switch
        {
            TrimEdge.Left => Trim with { Left = Math.Clamp(value, 0, Width - Trim.Right - 1) },
            TrimEdge.Top => Trim with { Top = Math.Clamp(value, 0, Height - Trim.Bottom - 1) },
            TrimEdge.Right => Trim with { Right = Math.Clamp(value, 0, Width - Trim.Left - 1) },
            TrimEdge.Bottom => Trim with { Bottom = Math.Clamp(value, 0, Height - Trim.Top - 1) },
            _ => throw new ArgumentOutOfRangeException(nameof(edge))
        };
        return this with { Trim = trim };
    }

    internal PhotoSelection Move(int dx, int dy)
    {
        dx = Math.Clamp(dx, -Trim.Left, Trim.Right);
        dy = Math.Clamp(dy, -Trim.Top, Trim.Bottom);
        return this with { Trim = new(Trim.Left + dx, Trim.Top + dy, Trim.Right - dx, Trim.Bottom - dy) };
    }

    internal PhotoSelection Resize(bool left, bool top, int dx, int dy)
    {
        var horizontal = left ? SetEdge(TrimEdge.Left, Trim.Left + dx) : SetEdge(TrimEdge.Right, Trim.Right - dx);
        return top ? horizontal.SetEdge(TrimEdge.Top, Trim.Top + dy) : horizontal.SetEdge(TrimEdge.Bottom, Trim.Bottom - dy);
    }
}
