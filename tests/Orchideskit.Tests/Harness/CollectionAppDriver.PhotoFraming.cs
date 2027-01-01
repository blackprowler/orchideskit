using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    private const string CropTab = "Crop and rotate";
    private const string DetailsTab = "Details";
    private const string TurnLeft = "Rotate left 90°";
    private const string TurnRight = "Rotate right 90°";

    private Control EditTab(string label)
    {
        var tabs = PhotoDialog.GetVisualDescendants().OfType<Control>().Where(control =>
            control.IsEffectivelyVisible && control.Focusable && control is not ItemsControl &&
            AccessibleName(control).StartsWith(label, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (tabs.Length == 0)
            Assert.Fail($"Edit photo has no accessible {label} tab.");
        return Assert.Single(tabs);
    }

    internal void AssertPhotoDetailsFocused(bool profile)
    {
        var crop = EditTab(CropTab);
        var details = EditTab(DetailsTab);
        AssertInsideDialog(PhotoDialog, crop);
        AssertInsideDialog(PhotoDialog, details);
        Assert.True(PhotoDialogBounds(details).Right <= PhotoDialogBounds(crop).Left);
        Assert.True(PhotoField(0, profile ? "Date" : "Caption").IsFocused);
        Assert.Empty(PhotoButtons(PhotoDialog, TurnRight));
        AssertEditActionsVisible();
    }

    private void AssertEditActionsVisible()
    {
        AssertInsideDialog(PhotoDialog, PhotoSave(null));
        AssertInsideDialog(PhotoDialog, VisibleButton(PhotoDialog, "Cancel"));
        Assert.True(HoldsCollectionLease);
    }

    private void SwitchEditTab(bool crop, bool keyboard)
    {
        var dialog = PhotoDialog;
        var target = EditTab(crop ? CropTab : DetailsTab);
        if (!keyboard)
            UsePhotoControl(dialog, target, keyboard: false);
        else
            SwitchEditTabByKeyboard(dialog, target, crop);
        dialog.UpdateLayout();
        AssertEditActionsVisible();
    }

    private void SwitchEditTabByKeyboard(Window dialog, Control target, bool crop)
    {
        // A tab strip can expose only the current tab as a Tab stop.
        var visited = new HashSet<IInputElement?>();
        while (!target.IsFocused && visited.Add(dialog.FocusManager?.GetFocusedElement()))
            Press(dialog, PhysicalKey.Tab);
        if (!target.IsFocused)
        {
            ReachPhotoControl(dialog, EditTab(crop ? DetailsTab : CropTab), keyboard: true);
            Press(dialog, crop ? PhysicalKey.ArrowRight : PhysicalKey.ArrowLeft);
        }
        if (target.IsFocused && target.IsEffectivelyEnabled)
            Press(dialog, PhysicalKey.Space);
    }

    internal void ShowPhotoDetails(bool keyboard = true)
    {
        SwitchEditTab(crop: false, keyboard);
        Assert.Empty(PhotoButtons(PhotoDialog, TurnRight));
        Assert.True(PhotoField(0, "Caption").IsEffectivelyVisible);
    }

    internal async Task ShowCropAsync(bool keyboard = true)
    {
        SwitchEditTab(crop: true, keyboard);
        await WaitUntilAsync(() => PhotoButtons(PhotoDialog, TurnRight).Any(button => button.IsEffectivelyEnabled));
        PhotoDialog.UpdateLayout();
        Assert.Empty(EventCaptionFields(PhotoDialog));
        Assert.Contains(VisibleText(PhotoDialog), text => text.Contains("pixel", StringComparison.OrdinalIgnoreCase));
        AssertEditActionsVisible();
    }

    internal void TurnPhoto(bool right, bool keyboard = true) =>
        UsePhotoControl(PhotoDialog, VisibleButton(PhotoDialog, right ? TurnRight : TurnLeft), keyboard);

    internal void ResetPhotoEdits(bool keyboard = true) =>
        UsePhotoControl(PhotoDialog, VisibleButton(PhotoDialog, "Reset edits"), keyboard);

    private TextBox TrimField(string edge)
    {
        // A numeric input can supply the accessible label on the outer spin control.
        return Assert.Single(PhotoDialog.GetVisualDescendants().OfType<TextBox>(), field =>
            field.IsEffectivelyVisible && field.IsEffectivelyEnabled &&
            (AccessibleName(field).Contains(edge, StringComparison.OrdinalIgnoreCase) ||
                field.FindAncestorOfType<NumericUpDown>() is { } number &&
                AccessibleName(number).Contains(edge, StringComparison.OrdinalIgnoreCase)));
    }

    private TextBox FocusTrim(string edge)
    {
        var field = TrimField(edge);
        var visited = new HashSet<IInputElement?>();
        while (!field.IsFocused && visited.Add(PhotoDialog.FocusManager?.GetFocusedElement()))
            Press(PhotoDialog, PhysicalKey.Tab);
        Assert.True(field.IsFocused, $"Tab did not reach {edge} trim.");
        AssertInsideDialog(PhotoDialog, field);
        foreach (var viewer in field.GetVisualAncestors().OfType<ScrollViewer>())
            AssertFullyVisible(field, viewer);
        AssertEditActionsVisible();
        return field;
    }

    internal void SetTrim(string edge, int pixels)
    {
        var field = FocusTrim(edge);
        field.SelectAll();
        PhotoDialog.KeyTextInput(pixels.ToString(CultureInfo.InvariantCulture));
        Press(PhotoDialog, PhysicalKey.Tab);
        Assert.Equal(pixels, TrimValue(edge));
    }

    internal void StepTrim(string edge, bool increase)
    {
        FocusTrim(edge);
        Press(PhotoDialog, increase ? PhysicalKey.ArrowUp : PhysicalKey.ArrowDown);
    }

    private int TrimValue(string edge) => int.Parse(Require(TrimField(edge).Text), CultureInfo.InvariantCulture);

    internal void AssertTrim(int left, int top, int right, int bottom) =>
        Assert.Equal((left, top, right, bottom),
            (TrimValue("Left"), TrimValue("Top"), TrimValue("Right"), TrimValue("Bottom")));

    // Map gestures using the whole displayed photo, excluding letterboxing. The
    // existing saved crop and the square album thumbnail are both smaller regions.
    private Rect EditingPicture()
    {
        var image = Assert.Single(PhotoDialog.GetVisualDescendants().OfType<Image>(),
            item => item.IsEffectivelyVisible && item.Source is not null);
        var size = image.Stretch.CalculateSize(image.Bounds.Size, Require(image.Source).Size, image.StretchDirection);
        var pixels = new Rect(image.Bounds.Size).CenterRect(new Rect(size));
        return pixels.TransformToAABB(RequireValue(image.TransformToVisual(PhotoDialog)));
    }

    internal void AssertTrimLayout(bool narrow)
    {
        var photo = EditingPicture();
        Assert.True(photo.Width > 0 && photo.Height > 0);
        var occupied = new List<Rect> { photo };
        string[] edges = ["Left", "Top", "Right", "Bottom"];
        foreach (var edge in edges)
        {
            var field = TrimField(edge);
            var bounds = PhotoDialogBounds(field);
            Assert.DoesNotContain(occupied, other => other.Intersects(bounds));
            if (narrow)
                Assert.True(bounds.Top >= photo.Bottom, $"Expected {edge} below the picture.");
            occupied.Add(bounds);
        }
        // Moving focus may scroll the editor, so compare all positions first.
        foreach (var edge in edges)
            FocusTrim(edge);
        foreach (var button in new[] { TurnLeft, TurnRight, "Reset edits" })
        {
            ReachPhotoControl(PhotoDialog, VisibleButton(PhotoDialog, button), keyboard: true);
            AssertEditActionsVisible();
        }
    }

    internal void DragCrop(double fromX, double fromY, double toX, double toY)
    {
        var dialog = PhotoDialog;
        var photo = EditingPicture();
        Point At(double x, double y) => new(photo.X + photo.Width * x, photo.Y + photo.Height * y);
        var start = At(fromX, fromY);
        var end = At(toX, toY);
        dialog.MouseMove(start);
        dialog.MouseDown(start, MouseButton.Left);
        dialog.MouseMove(end, RawInputModifiers.LeftMouseButton);
        dialog.MouseUp(end, MouseButton.Left);
        dialog.MouseMove(start);
        dialog.UpdateLayout();
    }

    internal async Task CancelProfileEditAsync(int index, bool keyboard)
    {
        await DismissPhotoDialogAsync(escape: keyboard, editing: true);
        AssertPhotoEditFocused(index);
    }

    internal async Task EditFullScreenFramingAsync(long id)
    {
        await OpenScreenDialogAsync(id, "Edit photo");
        AssertPhotoDetailsFocused(profile: true);
        await ShowCropAsync();
    }

    internal async Task SaveFullScreenFramingAsync(long id)
    {
        UsePhotoControl(PhotoDialog, PhotoSave(null), keyboard: true);
        await WaitForScreenActionAsync();
        Assert.True(ScreenAction(id, "Edit photo").IsFocused);
        AssertFittedPicture();
    }

    internal async Task AssertCropUnavailableAsync()
    {
        var dialog = PhotoDialog;
        var before = VisibleText(dialog);
        SwitchEditTab(crop: true, keyboard: true);
        await WaitUntilAsync(() => VisibleText(dialog).Except(before).Any(text =>
            text.Contains("original", StringComparison.OrdinalIgnoreCase) &&
            (text.Contains("restore", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("retry", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("try again", StringComparison.OrdinalIgnoreCase))));
        dialog.UpdateLayout();
        Assert.DoesNotContain(PhotoButtons(dialog, TurnRight), button => button.IsEffectivelyEnabled);
        Assert.True(VisibleButton(dialog, "Cancel").IsEffectivelyEnabled);
    }

    internal async Task RejectStaleFramingAsync()
    {
        var dialog = PhotoDialog;
        var before = VisibleText(dialog);
        UsePhotoControl(dialog, PhotoSave(null), keyboard: true);
        await WaitUntilAsync(() => !dialog.IsVisible || VisibleButton(dialog, "Cancel").IsEffectivelyEnabled);
        Assert.True(dialog.IsVisible, "A stale edit must not be accepted.");
        dialog.UpdateLayout();
        var guidance = Assert.Single(VisibleText(dialog).Except(before), text =>
            text.Contains("reopen", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("reload", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("refresh", StringComparison.OrdinalIgnoreCase));
        var label = VisibleLabel(dialog, guidance);
        AssertInsideDialog(dialog, label);
        Assert.NotEqual(AutomationLiveSetting.Off, ControlAutomationPeer.CreatePeerForElement(label).GetLiveSetting());
    }

    // The edit dialog closes after commit, before the owner can start its refresh.
    internal async Task SaveBeforePreviewRefreshAsync(Action afterCommit)
    {
        var dialog = PhotoDialog;
        void Intervene(object? sender, WindowClosingEventArgs args) => afterCommit();
        dialog.Closing += Intervene;
        try
        {
            UsePhotoControl(dialog, PhotoSave(null), keyboard: true);
            await FinishPictureChangeAsync();
        }
        finally
        {
            dialog.Closing -= Intervene;
        }
    }
}
