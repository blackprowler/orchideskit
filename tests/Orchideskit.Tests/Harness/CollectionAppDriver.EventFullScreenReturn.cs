using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    internal void AssertEventHeadingName(HistoryEntry entry)
    {
        var heading = Assert.Single(ProfilePhotoScope.GetVisualDescendants().OfType<Control>(),
            control => control.IsEffectivelyVisible && AutomationProperties.GetHeadingLevel(control) == 3);
        // Read the heading's own automation peer. Descendant labels can look correct
        // even while a screen reader announces only the control type.
        var name = AccessibleName(heading);
        AssertEventNumber(name, entry);
        AssertDestinationDetails(name, entry);
    }

    internal async Task<int> OpenFullScreenEventGalleryAsync(HistoryEntry entry, int count, int index, string caption)
    {
        UsePhotoControl(Window, ViewerCommand("Gallery for this event"), keyboard: true);
        await WaitUntilAsync(() => SavedProfilePictures.Count() == count);
        Window.UpdateLayout();
        AssertEventScreenGrid(entry, count, index, caption);
        return GalleryColumns();
    }

    private int GalleryColumns()
    {
        var tiles = GalleryPictures.Select(PhotoTile).ToArray();
        var first = WindowBounds(tiles[0]);
        return tiles.TakeWhile(tile => WindowBounds(tile).Top < first.Bottom).Count();
    }

    internal void AssertReturnedEventTileInView(HistoryEntry entry, int index, string caption, int fullScreenColumns)
    {
        // Let the gallery wrap at the restored width. Focusing a tile or bringing
        // it into view here would repair the scroll position before we observe it.
        Dispatcher.UIThread.RunJobs();
        Window.UpdateLayout();
        AssertEventViewerActionFocused(FullScreen);
        Assert.True(GalleryColumns() < fullScreenColumns);
        var tile = PhotoTile(GalleryPictures[index]);
        var name = AccessibleName(tile);
        AssertEventNumber(name, entry);
        Assert.Contains(caption, name, StringComparison.Ordinal);
        var gallery = Require(tile.FindAncestorOfType<ScrollViewer>());
        Assert.NotSame(ProfileViewer, gallery);
        Assert.True(gallery.ScrollBarMaximum.Y > 0);
        AssertFullyVisible(tile, gallery);
        AssertDiaryControlInView(tile);
    }
}
