using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    // The full-screen heading and picture must stand on their own. The dated list
    // that supplies the windowed diary assertions is hidden here.
    private void AssertEventScreenHeading(HistoryEntry entry, string position)
    {
        AssertFullScreen();
        Assert.Empty(NamedLists(Window, "Event photos"));
        foreach (var label in new[] { "Back to History", "Profile photos", "Event photos", ChooseMain, MovePicture })
            Assert.Empty(DiaryButtons(label));
        var labels = VisibleAlbumText;
        var heading = string.Join(" ", labels);
        AssertDestinationDetails(heading, entry);
        AssertEventNumber(heading, entry);
        Assert.Contains(position, labels);
        Assert.DoesNotContain(MainLabel, labels);
        Assert.Equal(0, ProfileViewer.ScrollBarMaximum.X);
    }

    internal async Task AssertFullScreenEventAsync(HistoryEntry entry, long id, int position, int count, string caption)
    {
        var image = await SelectedPreviewAsync();
        AssertEventScreenHeading(entry, $"{position} of {count}");
        Assert.Contains(caption, VisibleAlbumText);
        Assert.Matches($@"(?i)\bphoto\s*#{id}\b", AccessibleName(image));
        var edit = ScreenAction(id, "Edit photo");
        var replace = ScreenAction(id, ReplacePicture);
        var remove = ScreenAction(id, RemovePicture);
        foreach (var action in new[] { edit, replace, remove })
            AssertEventNumber(AccessibleName(action), entry);
        AssertDiaryOrder(edit, replace, remove);
        if (count == 1)
            AssertSingleEventPicture();
        else
        {
            Assert.Equal(position > 1, ViewerCommand(PreviousPhoto).IsEffectivelyEnabled);
            Assert.Equal(position < count, ViewerCommand(NextPhoto).IsEffectivelyEnabled);
            Assert.True(ViewerCommand("Gallery for this event").IsEffectivelyEnabled);
        }
    }

    internal void AssertFullScreenEventPixels(int width, int height, string quadrants) =>
        AssertDisplayedPicture(SelectedPicture, width, height, quadrants);

    internal void AssertEventScreenGrid(HistoryEntry entry, int count, int index, string caption)
    {
        AssertEventScreenHeading(entry, $"{count} photos");
        var tiles = GalleryPictures.Select(PhotoTile).ToArray();
        Assert.Equal(count, tiles.Length);
        Assert.All(tiles, tile => AssertEventNumber(AccessibleName(tile), entry));
        Assert.True(tiles[index].IsFocused);
        Assert.Contains(caption, AccessibleName(tiles[index]), StringComparison.Ordinal);
        AssertDiaryControlInView(tiles[index]);
        foreach (var label in new[] { "Edit photo", ReplacePicture, RemovePicture, OpenOriginal, ZoomIn })
            Assert.Empty(DiaryButtons(label));
    }

    internal void TabAroundEventScreen()
    {
        var visited = new HashSet<Control>();
        while (visited.Add(AssertFullScreenFocus()))
            Press(Window, PhysicalKey.Tab);
        string[] labels = [ExitFullScreenLabel, "Gallery", ZoomIn, FitToWindow, OpenOriginal,
            "Edit photo", ReplacePicture, RemovePicture];
        foreach (var label in labels)
            Assert.Contains(ViewerCommand(label), visited);
        ViewerKey(PhysicalKey.Tab, RawInputModifiers.Shift);
        Assert.Contains(AssertFullScreenFocus(), visited);
    }

    internal void AssertRestoredEventWindow()
    {
        Assert.Equal(WindowState.Normal, Window.WindowState);
        Assert.True(OrchidList.IsEffectivelyVisible);
        Assert.True(Find<TextBox>("SearchInput").IsEffectivelyVisible);
        Assert.Empty(DiaryButtons(ExitFullScreenLabel));
        Assert.Equal(Require(Application.Current).ActualThemeVariant, Window.ActualThemeVariant);
    }

    internal void AssertEventScreenNotice(string result, long id)
    {
        var notice = Assert.Single(VisibleAnnouncements(), text =>
            text.Contains(result, StringComparison.OrdinalIgnoreCase));
        Assert.Contains($"#{id}", PhotoWords(notice));
    }

    internal async Task CancelScreenEventDialogAsync(string action, bool keyboard)
    {
        CancelCorrection(PhotoDialog, keyboard);
        await WaitForScreenActionAsync();
        AssertEventViewerActionFocused(action);
    }

    internal async Task SaveScreenEventDialogAsync(string command, bool keyboard)
    {
        // The usual FinishPictureChangeAsync waits for the More button, which
        // is hidden in full screen. Wait for the owner's workspace instead.
        var dialog = PhotoDialog;
        UsePhotoControl(dialog, VisibleButton(dialog, command), keyboard);
        await WaitUntilAsync(() => Window.OwnedWindows.Count == 0 && Find<Control>("Workspace").IsEnabled);
        await WaitForTimelineLoadedAsync();
        Assert.True(Window.IsVisible);
        Assert.True(HoldsCollectionLease);
    }

    internal async Task RemoveBeforeFailedScreenRefreshAsync()
    {
        // Interrupt only the read after commit, as in RemoveBeforeFailedDiaryRefreshAsync.
        var offline = DatabasePath + ".offline";
        var dialog = PhotoDialog;
        void Interrupt(object? sender, WindowClosingEventArgs args)
        {
            File.Move(DatabasePath, offline);
            Directory.CreateDirectory(DatabasePath);
        }

        dialog.Closing += Interrupt;
        try
        {
            await SaveScreenEventDialogAsync("Remove", keyboard: true);
            await WaitUntilAsync(() => DiaryButtons("Reload History").Any());
        }
        finally
        {
            dialog.Closing -= Interrupt;
            if (File.Exists(offline))
            {
                if (Directory.Exists(DatabasePath))
                    Directory.Delete(DatabasePath);
                File.Move(offline, DatabasePath);
            }
        }
    }
}
