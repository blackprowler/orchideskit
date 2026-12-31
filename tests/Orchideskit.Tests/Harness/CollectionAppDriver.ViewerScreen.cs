using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Styling;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    internal void EnterFullScreen(bool keyboard, bool maximized = false)
    {
        if (maximized)
            Window.WindowState = WindowState.Maximized;
        if (keyboard)
            Press(Window, PhysicalKey.F);
        else
            UsePhotoControl(Window, ViewerCommand(FullScreen), keyboard: false);
        AssertFullScreen();
    }

    internal void DoubleClickPicture()
    {
        Click(Window, PictureViewport);
        Assert.Equal(WindowState.Normal, Window.WindowState);
        Click(Window, PictureViewport);
        AssertFullScreen();
    }

    private void AssertFullScreen()
    {
        Assert.Equal(WindowState.FullScreen, Window.WindowState);
        Assert.Empty(Window.OwnedWindows);
        Assert.False(OrchidList.IsEffectivelyVisible);
        Assert.False(Find<TextBox>("SearchInput").IsEffectivelyVisible);
        Assert.Empty(NamedLists(Window, "Profile photos"));
        Assert.Empty(PhotoButtons(Window, BackToProfile));
        Assert.Empty(PhotoButtons(Window, "Add photos"));
        var exit = ViewerCommand(ExitFullScreenLabel);
        Assert.Equal(ThemeVariant.Dark, exit.ActualThemeVariant);
        Assert.True(exit.IsEffectivelyEnabled);
        AssertPlantLabel(Window, Require(SelectedOrchid));
        AssertFullScreenFocus();
    }

    private Control AssertFullScreenFocus()
    {
        var focused = Assert.IsAssignableFrom<Control>(Window.FocusManager?.GetFocusedElement());
        Assert.True(focused.IsEffectivelyVisible && focused.IsEffectivelyEnabled);
        Assert.True(ProfileViewer.IsKeyboardFocusWithin || ViewerCommand(ExitFullScreenLabel).IsFocused);
        AssertInWindow(focused);
        return focused;
    }

    internal void TabAroundFullScreen()
    {
        var visited = new HashSet<Control>();
        while (visited.Add(AssertFullScreenFocus()))
            Press(Window, PhysicalKey.Tab);
        foreach (var name in new[] { ExitFullScreenLabel, OpenGallery, ZoomIn, OpenOriginal, "Edit photo", RemovePicture })
            Assert.Contains(ViewerCommand(name), visited);
        ViewerKey(PhysicalKey.Tab, RawInputModifiers.Shift);
        Assert.Contains(AssertFullScreenFocus(), visited);
    }

    private Button ScreenAction(long id, string label)
    {
        var command = ViewerCommand(label);
        Assert.Contains($"#{id}", PhotoWords(AccessibleName(command)));
        Assert.True(command.IsEffectivelyEnabled);
        return command;
    }

    internal void AssertFullScreenPhoto(long id, string date, string caption, string position, bool main)
    {
        AssertFullScreen();
        var labels = VisibleText(Window);
        Assert.Contains($"Photo #{id}", labels);
        Assert.Contains(position, labels);
        Assert.Contains(date, labels);
        if (caption.Length > 0)
            Assert.Contains(caption, labels);
        var edit = ScreenAction(id, "Edit photo");
        Control choice = main ? VisibleLabel(Window, MainLabel) : ScreenAction(id, ChooseMain);
        if (main)
        {
            Assert.False(choice.Focusable);
            Assert.Empty(DiaryButtons(ChooseMain));
        }
        AssertDiaryOrder(edit, choice, ScreenAction(id, ReplacePicture), ScreenAction(id, RemovePicture));
        if (position == "1 of 1")
        {
            Assert.Empty(DiaryButtons(OpenGallery));
            Assert.Empty(DiaryButtons(PreviousPhoto));
            Assert.Empty(DiaryButtons(NextPhoto));
        }
        else
            Assert.True(ViewerCommand(OpenGallery).IsEffectivelyEnabled);
    }

    internal void StepInFullScreen(bool keyboard)
    {
        Assert.False(ViewerCommand(PreviousPhoto).IsEffectivelyEnabled);
        if (keyboard)
            Press(Window, PhysicalKey.ArrowRight);
        else
            UsePhotoControl(Window, ViewerCommand(NextPhoto), keyboard: false);
        Assert.False(ViewerCommand(NextPhoto).IsEffectivelyEnabled);
        Assert.True(ViewerCommand(PreviousPhoto).IsEffectivelyEnabled);
        AssertScale("Fit");
    }

    internal void PickNextFullScreenTile()
    {
        Assert.Empty(DiaryButtons(ZoomIn));
        Assert.Empty(DiaryButtons(OpenOriginal));
        Assert.Empty(DiaryButtons("Edit photo"));
        var tiles = GalleryPictures.Select(PhotoTile).ToArray();
        Assert.True(tiles[0].IsFocused);
        Press(Window, PhysicalKey.Equal);
        Press(Window, PhysicalKey.ArrowRight);
        Assert.True(tiles[1].IsFocused);
        Press(Window, PhysicalKey.Enter);
        AssertScale("Fit");
        Assert.True(ViewerCommand(OpenOriginal).IsEffectivelyEnabled);
    }

    internal void ExitFullScreen(bool escape, bool keyboard = true, bool maximized = false)
    {
        if (keyboard)
            Press(Window, escape ? PhysicalKey.Escape : PhysicalKey.F);
        else
            UsePhotoControl(Window, ViewerCommand(ExitFullScreenLabel), keyboard: false);
        Assert.Equal(maximized ? WindowState.Maximized : WindowState.Normal, Window.WindowState);
        Assert.True(OrchidList.IsEffectivelyVisible);
        var expand = ViewerCommand(FullScreen);
        Assert.True(expand.IsFocused);
        AssertFullyVisible(expand, ProfileViewer);
        AssertInWindow(expand);
        Assert.Equal(Require(Application.Current).ActualThemeVariant, expand.ActualThemeVariant);
    }
}
