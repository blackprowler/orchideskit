using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    private const string PreviousPhoto = "Previous photo";
    private const string NextPhoto = "Next photo";

    private IEnumerable<Button> DiaryButtons(string name) =>
        ProfileViewer.GetVisualDescendants().OfType<Button>().Where(button => button.IsEffectivelyVisible &&
            AccessibleName(button).StartsWith(name, StringComparison.OrdinalIgnoreCase));

    private Button DiaryButton(string name) => Assert.Single(DiaryButtons(name));

    internal async Task AssertDiaryPhotoAsync(long id, int position, int count, string date, string caption, bool main)
    {
        Assert.Contains($"{position} of {count}", VisibleAlbumText);
        Assert.Equal(count, DiaryDates.ItemCount);
        Assert.Equal(position - 1, DiaryDates.SelectedIndex);
        Assert.Equal(id, SelectedPhotoId);
        AssertDiaryText(date, caption);
        AssertDiaryActions(id, main);
        await SelectedPreviewAsync();
        Assert.Equal(id, SelectedPhotoId);
        if (count == 1)
        {
            Assert.Empty(DiaryButtons(PreviousPhoto));
            Assert.Empty(DiaryButtons(NextPhoto));
            Assert.Empty(DiaryButtons(OpenGallery));
        }
        else
        {
            Assert.Equal(position > 1, DiaryButton(PreviousPhoto).IsEffectivelyEnabled);
            Assert.Equal(position < count, DiaryButton(NextPhoto).IsEffectivelyEnabled);
            Assert.True(DiaryButton(OpenGallery).IsEffectivelyEnabled);
        }
    }

    internal void StepInViewer(bool next, bool keyboard)
    {
        if (keyboard)
        {
            var arrow = DiaryButton(NextPhoto);
            if (!arrow.IsEffectivelyEnabled)
                arrow = DiaryButton(PreviousPhoto);
            ReachPhotoControl(Window, arrow, keyboard: true);
            Press(Window, next ? PhysicalKey.ArrowRight : PhysicalKey.ArrowLeft);
            AssertViewerArrowFocused();
        }
        else
        {
            var arrow = DiaryButton(next ? NextPhoto : PreviousPhoto);
            arrow.BringIntoView();
            Window.UpdateLayout();
            AssertInWindow(arrow);
            Click(Window, arrow);
        }
    }

    private void AssertViewerArrowFocused()
    {
        var focused = Assert.Single(new[] { DiaryButton(PreviousPhoto), DiaryButton(NextPhoto) },
            arrow => arrow.IsFocused);
        Assert.True(focused.IsEffectivelyEnabled);
        AssertFullyVisible(focused, ProfileViewer);
        AssertInWindow(focused);
    }

    internal void AssertDateSelectorTabStop()
    {
        TabToDiaryDates();
        var selected = SelectedPhotoId;
        Press(Window, PhysicalKey.Tab);
        Assert.False(DiaryDates.IsKeyboardFocusWithin);
        Window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.Shift);
        Window.KeyReleaseQwerty(PhysicalKey.Tab, RawInputModifiers.Shift);
        Window.UpdateLayout();
        Assert.True(SelectedEntry.IsKeyboardFocusWithin);
        Assert.Equal(selected, SelectedPhotoId);
    }

    internal void AssertWaitingForDiaryPhoto(long id)
    {
        Assert.Equal(id, SelectedPhotoId);
        Assert.Null(SelectedPicture.Source);
        Assert.True(PhotoCommand(id, "Edit photo").IsEffectivelyEnabled);
        Assert.True(HoldsCollectionLease);
    }

    internal void SetDiaryDisplay(bool dark, bool larger)
    {
        Require(Application.Current).RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        if (larger)
            EnlargeProfileText(1.5);
    }

    internal void AssertDiaryLayout(bool narrow)
    {
        var dates = WindowBounds(DiaryDates);
        var photo = WindowBounds(SelectedPicture);
        var gallery = WindowBounds(DiaryButton(OpenGallery));
        var edit = WindowBounds(PhotoCommand(SelectedPhotoId, "Edit photo"));
        var remove = WindowBounds(PhotoCommand(SelectedPhotoId, RemovePicture));
        Assert.True(gallery.Top >= photo.Bottom && edit.Top >= gallery.Bottom);
        if (narrow)
            Assert.True(dates.Top >= remove.Bottom, $"Dates {dates} should be below the photo actions {remove}.");
        else
        {
            Assert.True(dates.Right <= photo.Left && dates.Top < photo.Bottom && dates.Bottom > photo.Top,
                $"Dates {dates} should sit to the left of the viewer {photo}.");
            Assert.True(Math.Max(photo.Width, photo.Height) > 192, $"Expected a large selected photo, got {photo}.");
        }
        Assert.True(OrchidList.IsEffectivelyVisible);
        Assert.Equal(0, ProfileViewer.ScrollBarMaximum.X);
        AssertFullyVisible(SelectedEntry, Require(SelectedEntry.FindAncestorOfType<ScrollViewer>()));
    }

    internal void ResizeDiary(bool narrow)
    {
        // A shown headless window ignores subsequent Width changes. Exercise its actual workspace.
        var workspace = Find<Grid>("Workspace");
        var focused = Assert.IsAssignableFrom<Control>(Window.FocusManager?.GetFocusedElement());
        var id = SelectedPhotoId;
        workspace.Width = narrow ? 720 : 1280;
        workspace.Height = narrow ? 600 : 800;
        Window.UpdateLayout();
        Assert.Equal(new Size(workspace.Width, workspace.Height), workspace.Bounds.Size);
        Assert.Equal(id, SelectedPhotoId);
        Assert.True(focused.IsFocused);
        AssertFullyVisible(focused, ProfileViewer);
        AssertDiaryLayout(narrow);
    }

    internal void TabThroughDiaryActions(long id, bool main)
    {
        var edit = PhotoCommand(id, "Edit photo");
        ReachPhotoControl(Window, edit, keyboard: true);
        if (!main)
            TabToAction(ChooseMain);
        TabToAction(ReplacePicture);
        TabToAction(RemovePicture);

        void TabToAction(string label)
        {
            Press(Window, PhysicalKey.Tab);
            var action = PhotoCommand(id, label);
            Assert.True(action.IsFocused, $"Expected Tab to reach {label}.");
            AssertFullyVisible(action, ProfileViewer);
            AssertInWindow(action);
        }
    }

    internal async Task EscapeDiaryAsync()
    {
        var plant = Require(SelectedOrchid);
        Press(Window, PhysicalKey.Escape);
        await WaitUntilAsync(() => ViewPhotoButtons.Any(button => button.IsFocused));
        AssertFullyVisible(await ViewPhotosActionAsync(), ProfileViewer);
        Assert.Equal(plant, SelectedOrchid);
    }
}
