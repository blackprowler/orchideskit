using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    // Hold the real lookup of the selected photo and file key. No delay or test-only
    // decoder is needed to change the selection or close before the read completes.
    private async Task WhileOriginalPendingAsync(Action pending)
    {
        var open = ViewerCommand(OpenOriginal);
        using var connection = Connection(DatabasePath);
        await connection.OpenAsync();
        using var command = connection.CreateCommand();
        command.CommandText = "BEGIN EXCLUSIVE";
        await command.ExecuteNonQueryAsync();
        UsePhotoControl(Window, open, keyboard: true);
        await Dispatcher.UIThread.InvokeAsync(Window.UpdateLayout, DispatcherPriority.Background);
        Assert.True(HoldsCollectionLease);
        pending();
    }

    internal async Task PassPendingOriginalAsync()
    {
        var picture = SelectedPicture;
        var shown = new List<PixelSize>();
        void Observe(object? sender, AvaloniaPropertyChangedEventArgs change)
        {
            if (change.Property == Image.SourceProperty && change.NewValue is Bitmap bitmap)
                shown.Add(bitmap.PixelSize);
        }

        picture.PropertyChanged += Observe;
        try
        {
            await WhileOriginalPendingAsync(() =>
            {
                StepInViewer(next: true, keyboard: true);
                AssertWaitingForDiaryPhoto(5);
            });
            await SelectedPreviewAsync();
            AssertViewerArrowFocused();
            Assert.DoesNotContain(new PixelSize(96, 64), shown);
            Assert.Contains(new PixelSize(2048, 1024), shown);
        }
        finally
        {
            picture.PropertyChanged -= Observe;
        }
    }

    internal async Task CloseDuringOriginalAsync(bool maximized)
    {
        AssertScale("Fit");
        Assert.True(ViewerCommand(OpenOriginal).IsEffectivelyEnabled);
        Assert.True(ViewerCommand(FullScreen).IsEffectivelyEnabled);
        Window.Position = new PixelPoint(34, 20);
        await Dispatcher.UIThread.InvokeAsync(Window.UpdateLayout, DispatcherPriority.Background);
        var position = Window.Position;
        var size = Window.ClientSize;
        if (maximized)
        {
            Window.WindowState = WindowState.Maximized;
            await Dispatcher.UIThread.InvokeAsync(Window.UpdateLayout, DispatcherPriority.Background);
        }
        EnterFullScreen(keyboard: true);
        Window.Position = default;
        await WhileOriginalPendingAsync(AssertPhotoCloseProtected);
        await WaitUntilAsync(() => !Window.IsVisible);
        Assert.False(HoldsCollectionLease);
        var saved = Assert.IsType<WindowPlacement>(Window.PlacementOnClose);
        Assert.Equal(maximized, saved.Maximized);
        Assert.Equal(position, new PixelPoint(saved.X, saved.Y));
        Assert.Equal(size, new Size(saved.Width, saved.Height));
    }
}
