using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Xunit;
using static Orchideskit.Tests.Harness.HeadlessCollectionHarness;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    internal void AssertViewerColors(bool dark)
    {
        var surface = ColorOf(Find<Border>("ProfileSurface").Background);
        var ink = ColorOf(ViewerCommand("Edit photo").Foreground);
        Assert.True(dark == (Luminance(surface) < Luminance(ink)),
            $"Expected a {(dark ? "dark" : "light")} viewer, found {ink} text on {surface}.");
        AssertReadable(ink, surface);
    }

    internal void ReverseFullScreenEntryOnce()
    {
        // Model a window manager returning to Normal before the F handler has finished.
        var reversed = false;
        void Reverse(object? sender, AvaloniaPropertyChangedEventArgs change)
        {
            if (change.Property != MainWindow.WindowStateProperty || change.NewValue is not WindowState.FullScreen)
                return;
            Window.PropertyChanged -= Reverse;
            reversed = true;
            Window.WindowState = WindowState.Normal;
        }

        Window.PropertyChanged += Reverse;
        try
        {
            Press(Window, PhysicalKey.F);
            Assert.True(reversed, "F did not request full screen.");
        }
        finally
        {
            Window.PropertyChanged -= Reverse;
        }
    }

    internal void AssertWindowedDiaryNavigation()
    {
        Assert.Equal(WindowState.Normal, Window.WindowState);
        Assert.True(OrchidList.IsEffectivelyVisible, "The orchid list stayed hidden after leaving full screen.");
        var search = Find<TextBox>("SearchInput");
        Assert.True(search.IsEffectivelyVisible);
        Assert.Equal("Vanda", search.Text);
        Assert.Equal(5L, SelectedOrchid?.Id);
        Assert.True(VisibleButton(Window, BackToProfile).IsEffectivelyEnabled);
        var expand = ViewerCommand(FullScreen);
        Assert.True(expand.IsFocused);
        AssertFullyVisible(expand, ProfileViewer);
    }
}
