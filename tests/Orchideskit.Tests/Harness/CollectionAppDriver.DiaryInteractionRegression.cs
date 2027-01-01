using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    private void AssertDiaryControlInView(Control control)
    {
        Assert.True(control.IsEffectivelyVisible);
        AssertInWindow(control);
        foreach (var viewport in control.GetVisualAncestors().OfType<ScrollViewer>())
            AssertFullyVisible(control, viewport);
    }

    internal void AssertOlderEventInViewOnEntry()
    {
        // Moving focus to the list would scroll the selection and hide the defect.
        Dispatcher.UIThread.RunJobs();
        Window.UpdateLayout();
        Assert.False(EventDates.IsKeyboardFocusWithin);
        Assert.Equal(2, EventDates.ItemCount);
        Assert.Equal(1, EventDates.SelectedIndex);
        AssertDiaryControlInView(EventDiaryPicture);
        AssertDiaryControlInView(SelectedEventDate);
    }

    internal void TabToDiaryReload()
    {
        var reload = DiaryButton("Reload History");
        ReachPhotoControl(Window, reload, keyboard: true);
        Assert.True(reload.IsFocused);
    }

    // StepInViewer first focuses a navigation arrow. Here the disappearing
    // Reload button must hand off focus without any help from the driver.
    internal void PressRightFromCurrentFocus() => Press(Window, PhysicalKey.ArrowRight);

    internal void AssertUsefulDiaryFocus()
    {
        var focused = Assert.IsAssignableFrom<Control>(Window.FocusManager?.GetFocusedElement());
        Assert.True(ProfilePhotoScope.IsKeyboardFocusWithin);
        Assert.True(focused.Focusable && focused.IsEffectivelyEnabled);
        Assert.False(string.IsNullOrWhiteSpace(AccessibleName(focused)));
        Assert.NotSame(DiaryButton(RemovePicture), focused);
        AssertDiaryControlInView(focused);
    }

    internal (Point Profile, Point Events) DiaryTabPositions()
    {
        Dispatcher.UIThread.RunJobs();
        Window.UpdateLayout();
        return (Position("Profile photos"), Position("Event photos"));

        Point Position(string name)
        {
            var choice = AlbumChoice(name);
            AssertDiaryControlInView(choice);
            return RequireValue(choice.TranslatePoint(default, ProfileViewer));
        }
    }
}
