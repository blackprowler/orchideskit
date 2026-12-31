using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;

namespace Orchideskit;

// Fit the actual command labels, including larger text. Keep Remove at the trailing edge
// and preserve the same reading and Tab order when the four commands split into pairs.
internal sealed class PhotoActions : Panel
{
    private const int Gap = 6;
    private double _height;
    private int _columns;

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (var action in Children)
            action.Measure(availableSize);

        var width = availableSize.Width;
        var line = Children.Sum(action => action.DesiredSize.Width) + 3 * Gap + 16;
        var pair = Math.Max(PairWidth(0), PairWidth(2));
        if (line <= width)
            _columns = 4;
        else if (width >= 24 * TextElement.GetFontSize(this))
        {
            // Give each pair the same space when Set as main changes to the shorter status.
            _columns = 2;
            var half = Math.Floor((width - Gap) / 2);
            foreach (var action in Children)
                action.Measure(availableSize.WithWidth(half));
        }
        else
            _columns = pair <= width ? 2 : 1;
        _height = Children.Max(action => action.DesiredSize.Height);
        var rows = 4 / _columns;
        return new Size(Math.Min(width, line), rows * _height + (rows - 1) * Gap);
    }

    private double PairWidth(int start) =>
        Children[start].DesiredSize.Width + Gap + Children[start + 1].DesiredSize.Width;

    protected override Size ArrangeOverride(Size finalSize)
    {
        var left = 0d;
        for (var index = 0; index < Children.Count; index++)
        {
            var action = Children[index];
            var width = action.DesiredSize.Width;
            if (index % _columns == 0)
                left = 0;
            if (index == 3 || (_columns == 2 && index == 1))
                left = finalSize.Width - width;
            action.Arrange(new Rect(left, index / _columns * (_height + Gap), width, _height));
            left += width + Gap;
        }
        return finalSize;
    }
}
