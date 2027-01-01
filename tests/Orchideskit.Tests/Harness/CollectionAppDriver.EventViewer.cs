using Avalonia.Controls;
using Avalonia.Input;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    internal async Task OpenEventGalleryAsync(int count, int index, string caption, bool keyboard)
    {
        var gallery = ViewerCommand("Gallery");
        Assert.Contains("event", AccessibleName(gallery), StringComparison.OrdinalIgnoreCase);
        var selected = EventDates.SelectedIndex;
        UsePhotoControl(Window, gallery, keyboard);
        await WaitUntilAsync(() => SavedProfilePictures.Count() == count);
        Window.UpdateLayout();
        Assert.Equal(selected, EventDates.SelectedIndex);
        Assert.Contains($"{count} photos", VisibleAlbumText);
        Assert.True(DiaryButton(ShowSelected).IsEffectivelyEnabled);
        var tiles = GalleryPictures.Select(PhotoTile).ToArray();
        Assert.Equal(count, tiles.Length);
        Assert.Distinct(tiles.Select(AccessibleName));
        Assert.All(tiles, tile => Assert.False(string.IsNullOrWhiteSpace(AccessibleName(tile))));
        Assert.Contains(caption, AccessibleName(tiles[index]), StringComparison.Ordinal);
        Assert.True(tiles[index].IsFocused);
        AssertDiaryControlInView(tiles[index]);
        AssertAlbumSquare(index, 192);
        foreach (var label in new[] { ZoomIn, OpenOriginal, BackToPreview, "Edit photo", ReplacePicture, RemovePicture })
            Assert.Empty(DiaryButtons(label));
    }

    internal void FocusNextEventTile(bool tryNextRow)
    {
        var tiles = GalleryPictures.Select(PhotoTile).ToArray();
        var current = Assert.Single(tiles, tile => tile.IsFocused);
        if (tryNextRow)
        {
            Press(Window, PhysicalKey.ArrowDown);
            var below = Assert.Single(tiles, tile => tile.IsFocused);
            Assert.True(WindowBounds(below).Top > WindowBounds(current).Top);
            AssertDiaryControlInView(below);
            Press(Window, PhysicalKey.ArrowUp);
            Assert.True(current.IsFocused);
        }
        Press(Window, PhysicalKey.ArrowRight);
        var next = tiles[Array.IndexOf(tiles, current) + 1];
        Assert.True(next.IsFocused);
        AssertDiaryControlInView(next);
    }

    internal void ActivateEventTile(int index, bool keyboard, bool enter = false)
    {
        var tile = PhotoTile(GalleryPictures[index]);
        if (keyboard)
        {
            Assert.True(tile.IsFocused);
            Press(Window, enter ? PhysicalKey.Enter : PhysicalKey.Space);
        }
        else
            UsePhotoControl(Window, tile, keyboard: false);
        AssertViewerArrowFocused();
    }

    internal void ShowCurrentEventPhoto(bool keyboard)
    {
        UsePhotoControl(Window, DiaryButton(ShowSelected), keyboard);
        AssertViewerArrowFocused();
    }

    internal void AssertSingleEventPicture()
    {
        Assert.True(ViewerCommand(OpenOriginal).IsEffectivelyEnabled);
        foreach (var label in new[] { "Gallery", ShowSelected, PreviousPhoto, NextPhoto })
            Assert.Empty(DiaryButtons(label));
    }

    internal void AssertEventViewerCommands(long photoId)
    {
        var gallery = ViewerCommand("Gallery");
        var scale = AssertScale("Fit");
        Assert.Matches($@"(?i)\bphoto\s*#{photoId}\b", AccessibleName(EventDiaryPicture));
        var zoom = ViewerCommand(ZoomIn);
        var fit = ViewerCommand(FitToWindow);
        var original = ViewerCommand(OpenOriginal);
        var edit = ViewerCommand("Edit photo");
        var replace = ViewerCommand(ReplacePicture);
        var remove = ViewerCommand(RemovePicture);
        var expand = ViewerCommand(FullScreen);
        AssertDiaryOrder(gallery, ViewerCommand(ZoomOut), scale, zoom, fit, original, expand, edit, replace, remove);
        foreach (var label in new[] { ChooseMain, MovePicture })
            Assert.Empty(DiaryButtons(label));
        ReachPhotoControl(Window, gallery, keyboard: true);
        EnterFullScreen(keyboard: true);
        ExitFullScreen(escape: false);
        ReachPhotoControl(Window, gallery, keyboard: true);
        // Zoom out is disabled at Fit. Check actual Tab order through the wrapped actions.
        foreach (var button in new[] { zoom, fit, original, expand, edit, replace, remove })
        {
            Press(Window, PhysicalKey.Tab);
            Assert.True(button.IsFocused, $"Expected Tab to reach {AccessibleName(button)}.");
            AssertDiaryControlInView(button);
        }
        Assert.Equal(0, ProfileViewer.ScrollBarMaximum.X);
    }

    internal void InspectEventCorners(bool keyboard)
    {
        AssertFittedPicture();
        var initial = DisplayedPhoto();
        MagnifyPicture(keyboard);
        for (var scale = 150; scale <= 400; scale += 25)
        {
            if (keyboard)
                Press(Window, PhysicalKey.Equal);
            else
                UsePhotoControl(Window, ViewerCommand(ZoomIn), keyboard: false);
        }
        AssertScale("400%");
        Assert.InRange(Math.Abs(DisplayedPhoto().Width - initial.Width * 4), 0, 1);
        PanToCorner(keyboard, bottomRight: true);
        PanToCorner(keyboard, bottomRight: false);
        if (keyboard)
            Press(Window, PhysicalKey.Minus);
        else
            UsePhotoControl(Window, ViewerCommand(ZoomOut), keyboard: false);
        AssertScale("375%");
        FitPicture(keyboard);
        AssertFittedPicture();
    }
}
