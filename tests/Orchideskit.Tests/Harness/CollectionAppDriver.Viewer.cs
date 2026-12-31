using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    private const string ZoomOut = "Zoom out";
    private const string ZoomIn = "Zoom in";
    private const string FitToWindow = "Fit to window";
    private const string OpenOriginal = "Open original";
    private const string BackToPreview = "Back to preview";
    private const string FullScreen = "Full screen";
    private const string ExitFullScreenLabel = "Exit full screen";

    private Button ViewerCommand(string label)
    {
        var matches = Window.GetVisualDescendants().OfType<Button>().Where(button => button.IsEffectivelyVisible &&
            AccessibleName(button).StartsWith(label, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (matches.Length == 0)
            Assert.Fail($"Expected a visible {label} command.");
        return Assert.Single(matches);
    }

    private TextBlock AssertScale(string expected)
    {
        Assert.Equal(expected != "Fit", ViewerCommand(ZoomOut).IsEffectivelyEnabled);
        Assert.Equal(expected != "400%", ViewerCommand(ZoomIn).IsEffectivelyEnabled);
        var indicator = VisibleLabel(Window, expected);
        Assert.False(indicator.Focusable);
        Assert.Equal(expected, AccessibleName(indicator));
        return indicator;
    }

    internal void AssertViewerTools(string caption, bool original)
    {
        var source = original ? BackToPreview : OpenOriginal;
        var gallery = DiaryButton(OpenGallery);
        var scale = AssertScale("Fit");
        var inspection = ViewerCommand(source);
        var expand = ViewerCommand(FullScreen);
        Control[] group = [ViewerCommand(ZoomOut), scale, ViewerCommand(ZoomIn), ViewerCommand(FitToWindow)];
        AssertDiaryOrder(gallery, group[0], scale, group[2], group[3], inspection, expand);
        var row = WindowBounds(scale).Center.Y;
        Assert.All(group, item => Assert.InRange(row, WindowBounds(item).Top, WindowBounds(item).Bottom));
        var captionLabel = VisibleLabel(ProfileViewer, caption);
        Assert.True(WindowBounds(captionLabel).Bottom <= WindowBounds(gallery).Top);
        Assert.True(WindowBounds(expand).Bottom <= WindowBounds(PhotoCommand(SelectedPhotoId, "Edit photo")).Top);
        Assert.Equal(0, ProfileViewer.ScrollBarMaximum.X);
        ReachPhotoControl(Window, inspection, keyboard: true);
        foreach (var item in group.Append(gallery).Append(inspection).Append(expand))
        {
            AssertFullyVisible(item, ProfileViewer);
            AssertInWindow(item);
        }
        Assert.Contains(source, VisibleText(inspection));
        Assert.DoesNotContain(VisibleLabel(inspection, source).TextLayout.TextLines, line => line.HasCollapsed);
    }

    internal void TabAcrossViewerTools()
    {
        ReachPhotoControl(Window, DiaryButton(OpenGallery), keyboard: true);
        // Zoom out is disabled at Fit. Once magnified, Shift+Tab can reach it.
        Press(Window, PhysicalKey.Tab);
        Assert.True(ViewerCommand(ZoomIn).IsFocused);
        Press(Window, PhysicalKey.Space);
        AssertScale("125%");
        ViewerKey(PhysicalKey.Tab, RawInputModifiers.Shift);
        Assert.True(ViewerCommand(ZoomOut).IsFocused);
        foreach (var label in new[] { ZoomIn, FitToWindow, OpenOriginal, FullScreen, "Edit photo" })
        {
            Press(Window, PhysicalKey.Tab);
            var button = ViewerCommand(label);
            Assert.True(button.IsFocused, $"Expected Tab to reach {label}.");
            AssertFullyVisible(button, ProfileViewer);
        }
    }

    private void ViewerKey(PhysicalKey key, RawInputModifiers modifiers)
    {
        Window.KeyPressQwerty(key, modifiers);
        Window.KeyReleaseQwerty(key, modifiers);
        Window.UpdateLayout();
    }

    internal Vector DiaryListOffset() => Require(SelectedEntry.FindAncestorOfType<ScrollViewer>()).Offset;

    internal Task InspectOriginalAsync(bool keyboard) => ChangeSourceAsync(OpenOriginal, BackToPreview, keyboard);
    internal Task BackToPreviewAsync(bool keyboard) => ChangeSourceAsync(BackToPreview, OpenOriginal, keyboard);

    private async Task ChangeSourceAsync(string action, string next, bool keyboard)
    {
        var picture = await SelectedPreviewAsync();
        var initial = picture.Source;
        UsePhotoControl(Window, ViewerCommand(action), keyboard);
        await WaitUntilAsync(() => picture.Source is not null && picture.Source != initial &&
            DiaryButtons(next).Any(button => button.IsEffectivelyEnabled));
        Window.UpdateLayout();
        Assert.Empty(DiaryButtons(action));
        AssertScale("Fit");
        Assert.Empty(Window.OwnedWindows);
        if (keyboard)
            Assert.True(ViewerCommand(next).IsFocused);
    }

    internal void EscapeOriginal()
    {
        Press(Window, PhysicalKey.Escape);
        Assert.Empty(DiaryButtons(BackToPreview));
        Assert.True(ViewerCommand(OpenOriginal).IsEffectivelyEnabled);
    }

    internal async Task RejectOriginalAsync()
    {
        var notices = VisibleAnnouncements();
        var id = SelectedPhotoId;
        var preview = (await SelectedPreviewAsync()).Source;
        UsePhotoControl(Window, ViewerCommand(OpenOriginal), keyboard: true);
        await WaitUntilAsync(() => DiaryButtons(OpenOriginal).Any(button => button.IsEffectivelyEnabled) &&
            VisibleAnnouncements().Except(notices).Any(text => text.Contains("original", StringComparison.OrdinalIgnoreCase)));
        var notice = Assert.Single(VisibleAnnouncements().Except(notices), text =>
            text.Contains("original", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(DataDirectory, notice, StringComparison.Ordinal);
        Assert.DoesNotContain("SQLite", notice, StringComparison.OrdinalIgnoreCase);
        Assert.True(ViewerCommand(OpenOriginal).IsEffectivelyEnabled);
        Assert.Empty(DiaryButtons(BackToPreview));
        Assert.Same(preview, SelectedPicture.Source);
        Assert.Equal(id, SelectedPhotoId);
    }

    internal async Task<Vector> OpenViewerFromProfileAsync()
    {
        var view = await ViewPhotosActionAsync();
        ReachPhotoControl(Window, view, keyboard: true);
        var room = WindowBounds(view).Top - WindowBounds(ProfileViewer).Top;
        ProfileViewer.Offset += new Vector(0, Math.Min(60, Math.Max(0, room - 8)));
        Window.UpdateLayout();
        AssertFullyVisible(view, ProfileViewer);
        var offset = ProfileViewer.Offset;
        Assert.True(offset.Y > 0);
        await EnterProfileAlbumAsync(keyboard: true);
        return offset;
    }

    internal void AssertViewerReturn(Vector offset)
    {
        Assert.Equal(offset, ProfileViewer.Offset);
        Assert.Equal("Vanda", Find<TextBox>("SearchInput").Text);
        Assert.Equal(5L, SelectedOrchid?.Id);
        Assert.True(Assert.Single(ViewPhotoButtons).IsFocused);
    }
}
