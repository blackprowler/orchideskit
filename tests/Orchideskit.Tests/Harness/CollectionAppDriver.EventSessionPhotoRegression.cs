using Avalonia.Controls;
using Avalonia.VisualTree;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    internal void TabToRemoveAndAssertWholeRecipientVisible(Orchid plant)
    {
        TabToRemoveAndAssertRecipientVisible(plant);
        var row = RecipientRow(plant);
        var viewer = Require(row.FindAncestorOfType<ScrollViewer>());
        Assert.True(viewer.Offset.Y > 0);
        AssertFullyVisible(VisibleButton(row, "Add photos"), viewer);
        AssertFullyVisible(VisibleLabel(row, "No photos"), viewer);
        AssertFullyVisible(row, viewer);
    }
}
