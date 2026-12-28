using Avalonia;
using Avalonia.Controls;

namespace Orchideskit;

// Keep the mark and tabs at the left. Add and More wrap as a pair before any label wraps.
internal sealed class CollectionHeader : Panel
{
    private const double SectionGap = 18;
    private const double ActionGap = 4;
    private const double BackSpace = 80;
    private Control Mark => Children[0];
    private Button Back => (Button)Children[^2];
    private StackPanel Actions => (StackPanel)Children[^1];

    // The active heading takes the column of its button without changing the keyboard order.
    private IEnumerable<Control> Sections => Children
        .Where(c => c.IsVisible && Grid.GetColumn(c) > 0).OrderBy(Grid.GetColumn);

    private double RowHeight(Control[] tabs) =>
        Math.Max(60, Math.Max(Back.DesiredSize.Height, tabs.Max(tab => tab.DesiredSize.Height)));

    protected override Size MeasureOverride(Size availableSize)
    {
        Mark.Measure(availableSize);
        Actions.Measure(availableSize);
        var tabs = Sections.ToArray();
        foreach (var tab in tabs)
            tab.Measure(Size.Infinity);

        var fixedWidth = Mark.DesiredSize.Width + tabs.Length * SectionGap;
        var width = fixedWidth + tabs.Sum(tab => tab.DesiredSize.Width);
        if (width > availableSize.Width || (Back.IsVisible && width + BackSpace > availableSize.Width))
        {
            // At extreme text sizes share the remaining space and keep room for the short Back label.
            var shortBack = 40 + 4 * Back.FontSize; // Icon, padding and four letters.
            var limit = Math.Max(0, (availableSize.Width - fixedWidth - shortBack - 2 * ActionGap) / tabs.Length);
            foreach (var tab in tabs)
                tab.Measure(availableSize.WithWidth(limit));
            width = fixedWidth + tabs.Sum(tab => tab.DesiredSize.Width);
        }

        var gap = availableSize.Width - width - 2 * ActionGap;
        // With Add open there is no need to push More down for an unused Back button.
        var reserve = Back.IsVisible || Actions.Children[0].IsVisible ? BackSpace : 0;
        var actions = Actions.DesiredSize;
        var wrap = gap < reserve + actions.Width;
        Back.Measure(availableSize.WithWidth(Math.Max(0, wrap ? gap : gap - actions.Width)));
        var height = RowHeight(tabs);
        return wrap ? new Size(Math.Max(width, actions.Width), height + actions.Height)
            : new Size(width + reserve + 2 * ActionGap + actions.Width, Math.Max(height, actions.Height));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var actions = Actions.DesiredSize;
        var tabs = Sections.ToArray();
        var height = RowHeight(tabs);
        var wrap = finalSize.Height >= height + actions.Height;
        var x = Mark.DesiredSize.Width;
        Mark.Arrange(new Rect(0, 0, x, height));
        foreach (var tab in tabs)
        {
            x += SectionGap;
            tab.Arrange(new Rect(x, 0, tab.DesiredSize.Width, height));
            x += tab.DesiredSize.Width;
        }
        var end = finalSize.Width - (wrap ? 0 : actions.Width);
        Back.Arrange(new Rect(x + ActionGap, 0, Math.Max(0, end - x - 2 * ActionGap), height));
        Actions.Arrange(new Rect(finalSize.Width - actions.Width, wrap ? height : 0,
            actions.Width, wrap ? actions.Height : height));
        return finalSize;
    }
}
