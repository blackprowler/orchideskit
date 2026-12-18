using System.Text.Json.Serialization;
using Avalonia;

namespace Orchideskit;

public sealed record WindowPlacement(int X, int Y, double Width, double Height, bool Maximized, double? ListShare)
{
    public WindowPlacement Fit(PixelRect area, double scale, Size minimum)
    {
        // Position and the work area are physical pixels; client and frame sizes are DIPs.
        // Before mapping we can only estimate the system frame.
        var width = Math.Max(minimum.Width, Math.Min(Width, area.Width / scale - 16));
        var height = Math.Max(minimum.Height, Math.Min(Height, area.Height / scale - 48));
        var right = area.Right - (int)Math.Ceiling((width + 16) * scale);
        var bottom = area.Bottom - (int)Math.Ceiling((height + 48) * scale);
        return this with
        {
            X = Math.Clamp(X, area.X, Math.Max(area.X, right)),
            Y = Math.Clamp(Y, area.Y, Math.Max(area.Y, bottom)),
            Width = width,
            Height = height
        };
    }
}

[JsonSerializable(typeof(WindowPlacement))]
internal sealed partial class PlacementJson : JsonSerializerContext;
