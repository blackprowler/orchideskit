using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Xunit;
using IconPath = Avalonia.Controls.Shapes.Path;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    internal void AssertDiaryIconCentered(string command)
    {
        var button = DiaryButton(command);
        var icon = Assert.Single(button.GetVisualDescendants().OfType<IconPath>(), path => path.IsEffectivelyVisible);
        Assert.NotNull(icon.Data);
        Assert.True(icon.Bounds.Width > 0 && icon.Bounds.Height > 0);
        var glyph = RequireValue(icon.TranslatePoint(new Rect(icon.Bounds.Size).Center, button));
        var center = new Rect(button.Bounds.Size).Center;
        Assert.True(Math.Abs(glyph.X - center.X) <= 0.5 && Math.Abs(glyph.Y - center.Y) <= 0.5,
            $"Expected the {command} icon at {center} within half a DIP of layout rounding, found {glyph}.");
    }

    internal (Rect Previous, Rect Next) DiaryArrowPositions() =>
        (WindowBounds(DiaryButton(PreviousPhoto)), WindowBounds(DiaryButton(NextPhoto)));

    internal void StepWithoutScrolling(bool next, bool keyboard)
    {
        if (keyboard)
        {
            StepInViewer(next, keyboard: true);
            return;
        }
        var arrow = DiaryButton(next ? NextPhoto : PreviousPhoto);
        Assert.True(arrow.IsEffectivelyEnabled);
        AssertFullyVisible(arrow, ProfileViewer);
        Click(Window, arrow);
    }

    internal void AssertDatedRowBelowCommands(bool backFocused = false)
    {
        // The row can be fully visible inside the list while the list itself is off screen.
        // Observe the completed layout before anything can scroll the row into view.
        Dispatcher.UIThread.RunJobs();
        Window.UpdateLayout();
        var row = SelectedEntry;
        var remove = PhotoCommand(SelectedPhotoId, RemovePicture);
        Assert.True(WindowBounds(row).Top >= WindowBounds(remove).Bottom);
        AssertFullyVisible(row, Require(row.FindAncestorOfType<ScrollViewer>()));
        AssertFullyVisible(row, ProfileViewer);
        AssertInWindow(row);
        if (backFocused)
        {
            var back = VisibleButton(Window, BackToProfile);
            Assert.True(back.IsFocused);
            AssertFullyVisible(back, ProfileViewer);
        }
    }

    internal void CheckMoreAfterDiaryReturn(bool enter)
    {
        var more = VisibleButton(Window, "More");
        Click(Window, more);
        var menu = Assert.IsType<MenuFlyout>(more.Flyout);
        Assert.True(menu.IsOpen);
        var backup = Assert.Single(menu.Items.Cast<MenuItem>(), item => Equals(item.Header, "Back up"));
        var recover = Assert.Single(menu.Items.Cast<MenuItem>(), item => Equals(item.Header, "Recover"));
        var popup = Require(TopLevel.GetTopLevel(recover));
        popup.UpdateLayout();
        var parked = recover.PointToScreen(new Rect(recover.Bounds.Size).Center);
        Press(popup, PhysicalKey.Escape);
        Assert.False(menu.IsOpen);
        Assert.True(more.IsFocused);

        Window.MouseMove(Window.PointToClient(parked));
        Press(Window, enter ? PhysicalKey.Enter : PhysicalKey.Space);
        Assert.True(menu.IsOpen);
        popup = Require(TopLevel.GetTopLevel(recover));
        popup.UpdateLayout();
        Assert.True(backup.IsFocused, "Opening More by keyboard should focus Back up.");

        // A newly mapped X11 popup can receive motion at the same screen coordinates.
        // Replay the position in the popup's coordinate space before moving within Recover.
        var stationary = popup.PointToClient(parked);
        Assert.Equal(parked, popup.PointToScreen(stationary));
        popup.MouseMove(stationary);
        Dispatcher.UIThread.RunJobs();
        Assert.True(recover.IsPointerOver);
        Assert.True(backup.IsFocused, "A stationary pointer over Recover stole focus from Back up.");

        popup.MouseMove(popup.PointToClient(new PixelPoint(parked.X + 2, parked.Y)));
        Dispatcher.UIThread.RunJobs();
        Assert.True(recover.IsPointerOver && recover.IsFocused, "Moving within Recover should transfer focus.");
        Press(popup, PhysicalKey.ArrowUp);
        Assert.True(backup.IsFocused && recover.IsPointerOver);
        Press(popup, PhysicalKey.ArrowDown);
        Assert.True(recover.IsFocused && recover.IsPointerOver);
        Press(popup, PhysicalKey.Escape);
        Assert.False(menu.IsOpen);
        Assert.True(more.IsFocused);
        AssertInWindow(more);
        Assert.Empty(Window.OwnedWindows);
    }
}
