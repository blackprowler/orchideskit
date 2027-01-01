using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    private ListBox DiaryDates => Assert.IsAssignableFrom<ListBox>(Album);
    private Control SelectedEntry => Require(DiaryDates.ContainerFromIndex(DiaryDates.SelectedIndex));
    private bool SelectedEntryIsMain =>
        VisibleText(SelectedEntry).Any(text => text.Contains(MainLabel, StringComparison.Ordinal));
    private Image SelectedPicture => Assert.Single(ProfilePhotoScope.GetVisualDescendants().OfType<Image>(),
        image => image.IsEffectivelyVisible);

    // Read identity from the accessible selector entry, independently of the heading and actions.
    // A one-based position cannot identify the photo after a date correction.
    private long SelectedPhotoId
    {
        get
        {
            var id = Assert.Single(PhotoWords(AccessibleName(SelectedEntry)), word => word.StartsWith('#'));
            Assert.Contains(VisibleText(SelectedEntry), text => PhotoWords(text).Contains(id));
            return long.Parse(id.AsSpan(1), CultureInfo.InvariantCulture);
        }
    }

    private static string[] PhotoWords(string text) =>
        text.Split([' ', ',', '·', '(', ')', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries);

    private IEnumerable<TextBlock> ViewerLabels
    {
        get
        {
            var dates = DiaryDates;
            return ProfileViewer.GetVisualDescendants().OfType<TextBlock>()
                .Where(text => text.IsEffectivelyVisible && !text.GetVisualAncestors().Contains(dates));
        }
    }

    private async Task WaitForDiaryAsync(int count)
    {
        await WaitUntilAsync(() => NamedLists(Window, "Profile photos").Any(list => list.ItemCount == count));
        Window.UpdateLayout();
        Assert.Equal(count, DiaryDates.ItemCount);
        Assert.InRange(DiaryDates.SelectedIndex, 0, count - 1);
    }

    private async Task<Image> SelectedPreviewAsync()
    {
        await WaitUntilAsync(() => SavedProfilePictures.Any());
        Window.UpdateLayout();
        var image = SelectedPicture;
        Assert.NotNull(image.Source);
        Assert.True(image.Bounds.Width > 0 && image.Bounds.Height > 0);
        Assert.Equal(Stretch.Uniform, image.Stretch);
        return image;
    }

    private void TabToDiaryDates()
    {
        var dates = DiaryDates;
        var visited = new HashSet<IInputElement?>();
        while (!dates.IsKeyboardFocusWithin && visited.Add(Window.FocusManager?.GetFocusedElement()))
            Press(Window, PhysicalKey.Tab);
        Assert.True(dates.IsKeyboardFocusWithin, "Tab did not reach the dated photo selector.");
        Assert.True(SelectedEntry.IsKeyboardFocusWithin);
    }

    private void SelectDiaryIndex(int index, bool keyboard)
    {
        var dates = DiaryDates;
        Assert.InRange(index, 0, dates.ItemCount - 1);
        if (dates.SelectedIndex == index)
            return;

        if (keyboard)
        {
            TabToDiaryDates();
            var steps = index - dates.SelectedIndex;
            for (var i = 0; i < Math.Abs(steps); i++)
                Press(Window, steps > 0 ? PhysicalKey.ArrowDown : PhysicalKey.ArrowUp);
        }
        else
        {
            dates.ScrollIntoView(index);
            Dispatcher.UIThread.RunJobs();
            Window.UpdateLayout();
            var entry = Require(dates.ContainerFromIndex(index));
            ReachPhotoControl(Window, entry, keyboard: false);
            Click(Window, entry);
        }
        Assert.Equal(index, dates.SelectedIndex);
    }

    // Only the input helpers change selection. Assertions about cancellation, focus, pending
    // previews and the active command must observe the selection the app actually left behind.
    internal void SelectDiaryPhoto(long id, bool keyboard)
    {
        if (SelectedPhotoId == id)
            return;
        for (var index = 0; index < DiaryDates.ItemCount; index++)
        {
            SelectDiaryIndex(index, keyboard);
            if (SelectedPhotoId == id)
                return;
        }
        Assert.Fail($"Photo #{id} was not in the dated selector.");
    }

    private void AssertDiaryActions(long id, bool main)
    {
        var edit = PhotoCommand(id, "Edit photo");
        var replace = PhotoCommand(id, ReplacePicture);
        var remove = PhotoCommand(id, RemovePicture);
        Assert.True(edit.IsEffectivelyEnabled);
        Assert.True(replace.IsEffectivelyEnabled);
        Assert.True(remove.IsEffectivelyEnabled);
        Assert.Equal(main, SelectedEntryIsMain);
        Control choice;
        if (main)
        {
            var label = Assert.Single(ViewerLabels, text => text.Text == MainLabel);
            Assert.Equal(MainLabel, AccessibleName(label));
            Assert.False(label.Focusable);
            Assert.Empty(PhotoButtons(ProfileViewer, MainLabel));
            Assert.Empty(PhotoButtons(ProfileViewer, ChooseMain));
            choice = label;
        }
        else
        {
            Assert.DoesNotContain(ViewerLabels, text => text.Text == MainLabel);
            choice = PhotoCommand(id, ChooseMain);
            Assert.True(choice.IsEffectivelyEnabled);
        }
        AssertDiaryOrder(edit, choice, replace, remove);
    }

    private void AssertDiaryOrder(params Control[] controls)
    {
        for (var i = 1; i < controls.Length; i++)
        {
            var previous = WindowBounds(controls[i - 1]);
            var current = WindowBounds(controls[i]);
            Assert.True(current.Top >= previous.Bottom ||
                (current.Left >= previous.Right && current.Bottom > previous.Top),
                $"Expected {AccessibleName(controls[i])} at {current} to follow {previous} without overlap.");
        }
    }

    private void AssertDiaryText(string date, string caption)
    {
        Assert.Contains(date, VisibleText(SelectedEntry));
        Assert.Contains(date, AccessibleName(SelectedEntry), StringComparison.Ordinal);
        var labels = ViewerLabels.Select(text => text.Text).ToArray();
        Assert.Contains($"Photo #{SelectedPhotoId}", labels);
        Assert.Contains(date, labels);
        Assert.Contains($"{DiaryDates.SelectedIndex + 1} of {DiaryDates.ItemCount}", labels);
        if (caption.Length > 0)
            Assert.Contains(caption, labels);
    }
}
