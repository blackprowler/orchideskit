using Avalonia;
using Avalonia.Controls;

namespace Orchideskit;

// Choose the most descriptive label that fits at the current font size.
internal sealed class BackLabel : Panel
{
    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (var label in Children)
            label.Measure(Size.Infinity);
        // The full destination can still fit on two lines in the header gap.
        var full = Children[0];
        var line = full.DesiredSize;
        if (availableSize.Width < line.Width && availableSize.Width >= line.Width / 2)
        {
            full.Measure(new Size(availableSize.Width, double.PositiveInfinity));
            if (full.DesiredSize.Height > 2 * line.Height)
                full.Measure(Size.Infinity);
        }
        return BestFit(availableSize.Width).DesiredSize;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var visible = BestFit(finalSize.Width);
        foreach (var label in Children)
            label.Arrange(label == visible ? new Rect(finalSize) : default);
        return finalSize;
    }

    private Control BestFit(double width) =>
        Children.FirstOrDefault(label => label.DesiredSize.Width <= width) ?? Children[^1];
}
