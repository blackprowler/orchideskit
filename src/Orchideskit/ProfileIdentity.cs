using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;

namespace Orchideskit;

// Keep the heading and facts beside the square. Fit actions by their actual text
// and use any space below them for a short note without adding another scrollbar.
internal sealed class ProfileIdentity : Panel
{
    private Control Frame => Children[0];
    private Control Heading => Children[1];
    private ProfileFacts Facts => (ProfileFacts)Children[2];
    private StackPanel Commands => (StackPanel)Children[3];
    private Control Notes => Children[4];

    private double _side;
    private double _inset;
    private bool _actionsBelow;
    private bool _notesBeside;

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = availableSize.Width;
        var font = TextElement.GetFontSize(this);
        var gap = width >= 680 ? 24 : 14;
        var limit = width >= 680 ? 384 : 228;
        _side = Frame.IsVisible ? Math.Clamp(Math.Floor(width - gap - 11 * font), 0, limit) : 0;
        _inset = _side > 0 ? _side + gap : 0;
        var beside = availableSize.WithWidth(width - _inset);
        Frame.Measure(new Size(_side, _side));
        Heading.Measure(beside);
        Facts.StackValues(Frame.IsVisible && beside.Width < 24 * font);
        Facts.Measure(beside);

        _actionsBelow = Frame.IsVisible && !ActionsFit(beside.Width);
        Commands.Measure(_actionsBelow ? availableSize : beside);
        var bottom = CommandsTop + Commands.DesiredSize.Height;
        var contentWidth = Math.Max(Heading.DesiredSize.Width, Facts.DesiredSize.Width) + _inset;
        contentWidth = Math.Max(contentWidth, Commands.DesiredSize.Width + (_actionsBelow ? 0 : _inset));

        _notesBeside = false;
        if (bottom < _side)
        {
            Notes.Measure(beside);
            _notesBeside = bottom + Notes.DesiredSize.Height <= _side;
        }
        if (!_notesBeside)
        {
            Notes.Measure(availableSize);
            return new Size(Math.Max(contentWidth, Notes.DesiredSize.Width), Math.Max(bottom, _side) + Notes.DesiredSize.Height);
        }
        return new Size(Math.Max(contentWidth, _inset + Notes.DesiredSize.Width), _side);
    }

    private bool ActionsFit(double width)
    {
        var actions = (WrapPanel)Commands.Children[0];
        foreach (var button in actions.Children.Append(Commands.Children[1]))
        {
            button.Measure(Size.Infinity);
            if (button.DesiredSize.Width > width)
                return false;
        }
        return true;
    }

    private double CommandsTop
    {
        get
        {
            var bottom = Heading.DesiredSize.Height + Facts.DesiredSize.Height;
            return _actionsBelow ? Math.Max(_side, bottom) + 8 : bottom;
        }
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        void Place(Control control, double top, double left) =>
            control.Arrange(new Rect(left, top, Math.Max(0, finalSize.Width - left), control.DesiredSize.Height));

        Frame.Arrange(new Rect(0, 0, _side, _side));
        Place(Heading, 0, _inset);
        Place(Facts, Heading.DesiredSize.Height, _inset);
        Place(Commands, CommandsTop, _actionsBelow ? 0 : _inset);
        var bottom = CommandsTop + Commands.DesiredSize.Height;
        Place(Notes, _notesBeside ? bottom : Math.Max(_side, bottom), _notesBeside ? _inset : 0);
        return finalSize;
    }
}
