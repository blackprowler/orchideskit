using Avalonia;
using Avalonia.Controls;

namespace Orchideskit;

// Keep the ID and classification together, centered on the name's first line, not the whole paragraph.
internal sealed partial class ProfileTitle : Panel
{
    private const double Gap = 4; // Each child leaves 4 DIPs on either side for focus.
    private const double RowGap = 8;

    public ProfileTitle() => InitializeComponent();

    private TextBlock NameLabel => (TextBlock)Children[0];
    private Grid Identity => (Grid)Children[1];

    protected override Size MeasureOverride(Size availableSize)
    {
        Identity.Measure(availableSize);
        var pair = Identity.DesiredSize;
        // Preserve the name's normal wrapping beside the ID. If the badge won't fit there
        // too, give the name the full line and move both items down.
        var idWidth = Identity.Children[0].DesiredSize.Width + Identity.Margin.Left + Identity.Margin.Right;
        NameLabel.Measure(availableSize.WithWidth(Math.Max(0, availableSize.Width - Gap - idWidth)));
        var name = NameLabel.DesiredSize;
        var width = name.Width + Gap + pair.Width;
        if (width <= availableSize.Width)
            return new Size(width, Math.Max(name.Height, pair.Height));

        NameLabel.Measure(availableSize);
        name = NameLabel.DesiredSize;
        return new Size(Math.Max(name.Width, pair.Width), name.Height + RowGap + pair.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var name = NameLabel.DesiredSize;
        var pair = Identity.DesiredSize;
        NameLabel.Arrange(new Rect(name));
        // A space at the wrap point counts toward DesiredSize but leaves no visible ink.
        var text = NameLabel.TextLayout;
        var visibleWidth = Math.Ceiling(text.Width) + NameLabel.Margin.Left + NameLabel.Margin.Right;
        var position = name.Width + Gap + pair.Width <= finalSize.Width
            ? new Point(visibleWidth + Gap, Math.Max(0, (text.TextLines[0].Height - pair.Height) / 2))
            : new Point(0, name.Height + RowGap);
        Identity.Arrange(new Rect(position, pair));
        return finalSize;
    }
}
