using Avalonia;
using Avalonia.Controls;

namespace Orchideskit;

internal sealed partial class ProfileFacts : Grid
{
    private bool _stacked;

    public ProfileFacts() => InitializeComponent();

    // On a narrow profile, give each value the entire width next to the square.
    internal void StackValues(bool stacked)
    {
        if (stacked == _stacked)
            return;
        _stacked = stacked;
        RowDefinitions = new RowDefinitions(stacked ? "Auto,Auto,Auto,Auto,Auto,Auto" : "Auto,Auto,Auto");
        foreach (var item in Children)
        {
            // The icon and label share column zero. Values in column one move to the next row.
            var row = GetRow(item);
            SetRow(item, stacked ? 2 * row + GetColumn(item) : row / 2);
            SetColumn(item, stacked ? 0 : row % 2);
            SetColumnSpan(item, stacked ? 2 : 1);
        }

        if (stacked)
        {
            Margin = new Thickness(0, 12, 0, 14);
            RowSpacing = 4;
        }
        else
        {
            ClearValue(MarginProperty);
            ClearValue(RowSpacingProperty);
        }
    }
}
