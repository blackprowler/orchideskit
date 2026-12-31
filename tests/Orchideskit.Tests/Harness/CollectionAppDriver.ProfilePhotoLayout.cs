using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Xunit;

namespace Orchideskit.Tests.Harness;

// Decode the actual review bitmap. The default headless drawing backend uses placeholder images.
internal static class SkiaPhotoReview
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}

public sealed partial class CollectionAppDriver
{
    // A synthetic click can miss after switching from headless drawing to Skia.
    // Enter on the identified row uses the real list command and confirms its destination.
    internal async Task OpenPhotoProfileByKeyboardAsync(long orchidId)
    {
        var plant = VisibleOrchids.Single(item => item.Id == orchidId);
        var row = Require(OrchidList.ContainerFromItem(plant));
        Assert.True(row.Focus(NavigationMethod.Tab));
        EnterSelectedProfile();
        await WaitForTimelineLoadedAsync();
        AssertSelectedProfile(plant);
    }

    internal Task ReviewPhotosByKeyboardAsync(string[] files) => ReviewSelectionAsync(files, keyboard: true);

    private ScrollViewer PhotoReviewViewer => Require(ReviewRows[0].FindAncestorOfType<ScrollViewer>());

    private Rect PhotoDialogBounds(Control control) =>
        new(RequireValue(control.TranslatePoint(default, PhotoDialog)), control.Bounds.Size);

    private Image ReviewPicture(int index) =>
        Assert.Single(ReviewRows[index].GetVisualDescendants().OfType<Image>(), image => image.IsEffectivelyVisible);

    internal PixelSize PhotoReviewPixels(int index) =>
        Assert.IsAssignableFrom<Bitmap>(ReviewPicture(index).Source).PixelSize;

    internal void AssertPhotoReviewOrder()
    {
        var rows = ReviewRows;
        for (var i = 1; i < rows.Length; i++)
            Assert.True(PhotoDialogBounds(rows[i - 1]).Bottom <= PhotoDialogBounds(rows[i]).Top,
                $"Photo {i + 1} should be below photo {i}.");
    }

    internal void AssertPhotoReviewRow(int index, string path, int side, bool narrow)
    {
        var row = ReviewRows[index];
        var viewer = PhotoReviewViewer;
        var picture = ReviewPicture(index);
        Assert.NotNull(picture.Source);
        Assert.Equal(new Size(side, side), picture.Bounds.Size);
        AssertFullyVisible(picture, viewer);
        var preview = PhotoDialogBounds(picture);

        var name = VisibleLabel(row, Path.GetFileName(path));
        var date = PhotoField(index, "Date");
        var calendar = VisibleButton(row, "Calendar");
        var caption = PhotoField(index, "Caption");
        Assert.True(calendar.IsEffectivelyEnabled);
        Assert.DoesNotContain(name.TextLayout.TextLines, line => line.HasCollapsed);
        foreach (var control in new Control[] { name, date, calendar, caption })
        {
            AssertFullyVisible(control, viewer);
            var bounds = PhotoDialogBounds(control);
            Assert.True(bounds.Left >= preview.Right && bounds.Top < preview.Bottom && bounds.Bottom > preview.Top,
                $"Expected {path} controls beside the preview at {preview}, got {bounds}.");
        }

        AssertPhotoReviewFields(PhotoDialogBounds(name), PhotoDialogBounds(date), PhotoDialogBounds(calendar),
            PhotoDialogBounds(caption), narrow);
    }

    private void AssertPhotoReviewFields(Rect name, Rect date, Rect calendar, Rect caption, bool narrow)
    {
        Assert.True(name.Bottom <= Math.Min(date.Top, Math.Min(calendar.Top, caption.Top)));
        Assert.True(date.Right <= calendar.Left && date.Top < calendar.Bottom && calendar.Top < date.Bottom);
        var stacked = caption.Top >= Math.Max(date.Bottom, calendar.Bottom);
        var inline = caption.Left >= calendar.Right && caption.Top < date.Bottom && date.Top < caption.Bottom;
        Assert.True(stacked || inline, "The caption overlaps the date or Calendar.");
        if (narrow)
            Assert.True(stacked, "The caption should sit below the date and Calendar at narrow width.");
        else if (ReviewRows.Length > 1)
            Assert.True(inline, "The batch caption should sit beside the date and Calendar at regular width.");
    }

    internal (Rect Add, Rect Cancel) AssertPhotoReviewActions(int count)
    {
        var viewer = PhotoReviewViewer;
        AssertInsideDialog(PhotoDialog, viewer);
        Assert.Equal(0, viewer.ScrollBarMaximum.X);
        var add = PhotoSave(count);
        var cancel = VisibleButton(PhotoDialog, "Cancel");
        foreach (var action in new[] { add, cancel })
        {
            Assert.True(action.IsEffectivelyEnabled);
            AssertInsideDialog(PhotoDialog, action);
            Assert.True(PhotoDialogBounds(action).Top >= PhotoDialogBounds(viewer).Bottom);
        }
        var bounds = (Add: PhotoDialogBounds(add), Cancel: PhotoDialogBounds(cancel));
        Assert.False(bounds.Add.Intersects(bounds.Cancel));
        return bounds;
    }

    internal void ScrollPhotoReview(bool toEnd)
    {
        var viewer = PhotoReviewViewer;
        Assert.True(viewer.ScrollBarMaximum.Y > 0);
        if (toEnd)
            viewer.ScrollToEnd();
        else
            viewer.ScrollToHome();
        PhotoDialog.UpdateLayout();
        Assert.Equal(toEnd ? viewer.ScrollBarMaximum.Y : 0, viewer.Offset.Y);
    }
}
