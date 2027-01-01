using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    private const string OpenGallery = "Gallery for profile photos";
    private const string ShowSelected = "Show selected photo";

    private Image[] GalleryPictures => ProfilePhotoScope.GetVisualDescendants().OfType<Image>()
        .Where(image => image.IsEffectivelyVisible).ToArray();

    private static Control PhotoTile(Image image) =>
        Require(image.GetVisualAncestors().OfType<Control>().FirstOrDefault(control => control.Focusable));

    internal async Task OpenDiaryGridAsync(bool keyboard)
    {
        var gallery = DiaryButton(OpenGallery);
        var index = DiaryDates.SelectedIndex;
        var id = SelectedPhotoId;
        var count = DiaryDates.ItemCount;
        UsePhotoControl(Window, gallery, keyboard);
        await WaitUntilAsync(() => SavedProfilePictures.Count() == count);
        Window.UpdateLayout();
        Assert.True(DiaryButton(ShowSelected).IsEffectivelyEnabled);
        Assert.Equal(id, SelectedPhotoId);
        var pictures = GalleryPictures;
        Assert.Equal(count, pictures.Length);
        var tiles = pictures.Select(PhotoTile).ToArray();
        Assert.Distinct(tiles.Select(AccessibleName));
        Assert.All(tiles, tile => Assert.False(string.IsNullOrWhiteSpace(AccessibleName(tile))));
        Assert.True(tiles[index].IsFocused);
        AssertInWindow(pictures[index]);
        foreach (var label in new[] { "Edit photo", ChooseMain, ReplacePicture, RemovePicture })
            Assert.Empty(PhotoButtons(ProfileViewer, label));
    }

    internal void FocusAdjacentTile(bool next, bool vertical = false)
    {
        var selected = DiaryDates.SelectedIndex;
        var tiles = GalleryPictures.Select(PhotoTile).ToArray();
        var before = Assert.Single(tiles, tile => tile.IsFocused);
        var key = next ? PhysicalKey.ArrowRight : PhysicalKey.ArrowLeft;
        if (vertical)
            key = next ? PhysicalKey.ArrowDown : PhysicalKey.ArrowUp;
        Press(Window, key);
        var after = Assert.Single(tiles, tile => tile.IsFocused);
        if (vertical)
        {
            // Compare both tiles after scrolling. A single-column grid can move an entire row.
            var start = WindowBounds(before);
            Assert.Equal(start.Left, WindowBounds(after).Left);
            Assert.True(next ? WindowBounds(after).Top > start.Top : WindowBounds(after).Top < start.Top);
        }
        else
            Assert.Equal(Array.IndexOf(tiles, before) + (next ? 1 : -1), Array.IndexOf(tiles, after));
        Assert.Equal(selected, DiaryDates.SelectedIndex);
    }

    internal void PickDiaryTile(int index, bool keyboard, bool enter = false)
    {
        var target = PhotoTile(GalleryPictures[index]);
        if (keyboard)
        {
            Assert.True(target.IsFocused);
            Press(Window, enter ? PhysicalKey.Enter : PhysicalKey.Space);
        }
        else
            UsePhotoControl(Window, target, keyboard: false);
        Assert.Equal(index, DiaryDates.SelectedIndex);
        AssertViewerArrowFocused();
    }

    internal void ShowSelectedPhoto(bool keyboard)
    {
        var id = SelectedPhotoId;
        UsePhotoControl(Window, DiaryButton(ShowSelected), keyboard);
        Assert.Equal(id, SelectedPhotoId);
        AssertViewerArrowFocused();
    }

    internal void AssertAlbumSquare(int index, int side)
    {
        var picture = GalleryPictures[index];
        picture.BringIntoView();
        Window.UpdateLayout();
        Assert.Equal(new Size(side, side), picture.Bounds.Size);
        Assert.NotNull(picture.Source);
        AssertInWindow(picture);
        foreach (var viewer in picture.GetVisualAncestors().OfType<ScrollViewer>())
            AssertFullyVisible(picture, viewer);
    }

    internal PixelSize AlbumPreviewPixels(int index)
    {
        var picture = GalleryPictures[index];
        Assert.True(picture.Stretch is Stretch.Uniform or Stretch.UniformToFill);
        return Assert.IsAssignableFrom<Bitmap>(picture.Source).PixelSize;
    }

    internal void AssertSelectedTilePixels(int width, int height, string quadrants) =>
        AssertDisplayedPicture(GalleryPictures[DiaryDates.SelectedIndex], width, height, quadrants);
}
