using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;

namespace Orchideskit;

// Fit the actual command labels, including larger text. Keep Remove at the trailing edge
// and preserve the same reading and Tab order when the commands wrap.
internal sealed class PhotoActions : Panel
{
    private const int Gap = 6;
    private double _height;
    private int _columns;

    internal static void MarkChoice(Button choice, bool selected)
    {
        choice.Classes.Set("current", selected);
        AutomationProperties.SetName(choice, selected ? $"{choice.Content}, selected" : $"{choice.Content}");
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var actions = Children.Where(action => action.IsVisible).ToArray();
        foreach (var action in actions)
            action.Measure(availableSize);

        var width = availableSize.Width;
        var line = actions.Sum(action => action.DesiredSize.Width) + (actions.Length - 1) * Gap + 16;
        if (line <= width)
            _columns = actions.Length;
        else if (width >= 24 * TextElement.GetFontSize(this))
        {
            // Give each pair the same space when Set as main changes to the shorter status.
            _columns = 2;
            var half = Math.Floor((width - Gap) / 2);
            foreach (var action in actions)
                action.Measure(availableSize.WithWidth(half));
        }
        else
            _columns = PairsFit(actions, width) ? 2 : 1;
        _height = actions.Max(action => action.DesiredSize.Height);
        var rows = (actions.Length + _columns - 1) / _columns;
        return new Size(Math.Min(width, line), rows * _height + (rows - 1) * Gap);
    }

    private static bool PairsFit(Control[] actions, double width)
    {
        for (var index = 1; index < actions.Length; index += 2)
        {
            if (actions[index - 1].DesiredSize.Width + Gap + actions[index].DesiredSize.Width > width)
                return false;
        }
        return true;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var left = 0d;
        var index = 0;
        foreach (var action in Children)
        {
            if (!action.IsVisible)
                continue;
            var width = action.DesiredSize.Width;
            if (index % _columns == 0)
                left = 0;
            // Only the profile's main choice forms a right-hand pair with Remove.
            if (action == Children[^1] || (_columns == 2 && action == Children[1]))
                left = finalSize.Width - width;
            action.Arrange(new Rect(left, index / _columns * (_height + Gap), width, _height));
            left += width + Gap;
            index++;
        }
        return finalSize;
    }
}
