using Avalonia;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    internal (Point Details, Point Crop) PhotoTabCenters(bool cropSelected)
    {
        PhotoDialog.UpdateLayout();
        return (PhotoTabCenter(DetailsTab, !cropSelected), PhotoTabCenter(CropTab, cropSelected));
    }

    private Point PhotoTabCenter(string label, bool selected)
    {
        var tab = EditTab(label);
        AssertInsideDialog(PhotoDialog, tab);
        Assert.True(tab.IsEffectivelyEnabled);
        Assert.Equal(selected, PhotoWords(AccessibleName(tab)).Contains("selected", StringComparer.OrdinalIgnoreCase));
        // A tab can move with its entire header while its own local bounds stay unchanged.
        return PhotoDialogBounds(tab).Center;
    }

    private static bool IsPhotoSaveNotice(string text) => text.Contains("saved", StringComparison.OrdinalIgnoreCase);

    internal void AssertFullScreenPhotoSaved(long id)
    {
        var notice = Assert.Single(VisibleAnnouncements(), IsPhotoSaveNotice);
        Assert.Matches($@"(?i)\bphoto\s*#{id}\b", notice);
        AssertDiaryControlInView(ReadableLabel(Window, notice, allowWrapping: true));
    }

    internal void AssertNoFullScreenSaveNotice() => Assert.DoesNotContain(VisibleAlbumText, IsPhotoSaveNotice);
}
