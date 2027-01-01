using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    internal void AssertEventPictureLabel(int position, int count, string caption)
    {
        var labels = OutsideDates<TextBlock>().Select(block => block.Text).ToArray();
        Assert.Contains($"{position} of {count}", labels);
        Assert.Contains(caption, labels);
    }

    internal async Task<string> RejectEventOriginalAsync(Action<long>? afterRead = null)
    {
        var notices = VisibleAnnouncements();
        var preview = EventDiaryPicture.Source;
        Assert.NotNull(preview);

        IEnumerable<string> Warnings() => VisibleAnnouncements().Except(notices).Where(text =>
            text.Contains("original", StringComparison.OrdinalIgnoreCase));

        Task WaitForResultAsync() => WaitUntilAsync(() => EventDiaryPicture.Source != preview ||
            (DiaryButtons(OpenOriginal).Any(button => button.IsEffectivelyEnabled) && Warnings().Any()));

        if (afterRead is null)
        {
            var open = ViewerCommand(OpenOriginal);
            var verified = new TaskCompletionSource<long>(TaskCreationOptions.RunContinuationsAsynchronously);
            var observer = EventOriginalObserver();
            observer.SetValue(Window, (Action<long>)(id => verified.TrySetResult(id)));
            try
            {
                UsePhotoControl(Window, open, keyboard: true);
                await WaitForResultAsync();
                Assert.False(verified.Task.IsCompleted, "A stale or unsafe original passed verification.");
            }
            finally
            {
                observer.SetValue(Window, null);
            }
        }
        else
        {
            var displayed = await HoldEventOriginalAsync(id =>
            {
                afterRead(id);
                return Task.CompletedTask;
            }, WaitForResultAsync);
            Assert.Empty(displayed);
        }

        Assert.Same(preview, EventDiaryPicture.Source);
        Assert.Empty(DiaryButtons(BackToPreview));
        Assert.True(ViewerCommand(OpenOriginal).IsEffectivelyEnabled);
        var warning = Assert.Single(Warnings());
        Assert.DoesNotContain(DataDirectory, warning, StringComparison.Ordinal);
        Assert.DoesNotContain("SQLite", warning, StringComparison.OrdinalIgnoreCase);
        return warning;
    }

    private static PropertyInfo EventOriginalObserver() => Require(typeof(MainWindow).GetProperty("EventOriginalRead",
        BindingFlags.NonPublic | BindingFlags.Instance));

    // As with SidebarThumbnailRead, pause real I/O on the worker without substituting bytes.
    // Hold after verification and before the final identity check. An exclusive SQLite lock
    // would prevent the concurrent correction or recovery review we need to exercise.
    internal async Task<PixelSize[]> HoldEventOriginalAsync(Func<long, Task> pending, Func<Task> finished)
    {
        var open = ViewerCommand(OpenOriginal);
        var property = EventOriginalObserver();
        var ready = new TaskCompletionSource<long>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        void Hold(long photoId)
        {
            if (Dispatcher.UIThread.CheckAccess())
            {
                ready.TrySetException(new InvalidOperationException("Reading the original blocked the UI thread."));
                return;
            }
            if (ready.TrySetResult(photoId) && !release.Wait(TimeSpan.FromSeconds(15)))
                throw new TimeoutException("Timed out waiting to release the event original.");
        }

        // Include transient frames, even if a later load fixes the visible selection.
        var picture = EventDiaryPicture;
        var preview = picture.Source;
        var displayed = new List<PixelSize>();
        void Observe(object? sender, AvaloniaPropertyChangedEventArgs change)
        {
            if (picture.IsEffectivelyVisible && change.Property == Image.SourceProperty && change.NewValue is Bitmap bitmap)
                displayed.Add(bitmap.PixelSize);
        }

        property.SetValue(Window, (Action<long>)Hold);
        picture.PropertyChanged += Observe;
        try
        {
            UsePhotoControl(Window, open, keyboard: true);
            var id = await ready.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.True(HoldsCollectionLease);
            Assert.Same(preview, picture.Source);
            Assert.True(ViewerCommand(BackToPreview).IsEffectivelyEnabled);
            await pending(id);
            release.Set();
            await finished();
            return displayed.ToArray();
        }
        finally
        {
            release.Set();
            picture.PropertyChanged -= Observe;
            property.SetValue(Window, null);
        }
    }

    internal async Task RecoverDuringEventOriginalAsync(string path, long photoId)
    {
        var saved = Rows(DatabasePath);
        try
        {
            var displayed = await HoldEventOriginalAsync(async id =>
            {
                Assert.Equal(photoId, id);
                ChooseRecovery(path, keyboard: true);
                var dialog = Require(await NextRecoveryDialogAsync());
                AssertReview(dialog, path, RecoveryReview.WithPhotos);
                UseRecoveryAction(dialog, "Replace collection", keyboard: true);
                await WaitUntilAsync(() => !dialog.IsVisible);
                await Dispatcher.UIThread.InvokeAsync(Window.UpdateLayout, DispatcherPriority.Background);
                Assert.True(HoldsCollectionLease);
                Assert.False(IsMoreEnabled);
                Assert.Empty(Window.OwnedWindows);
                Assert.Equal(saved, Rows(DatabasePath));
            }, async () =>
            {
                Assert.NotNull(await FinishRecoveryAsync(RecoveryReview.WithPhotos, keyboard: true));
                Assert.Null(SelectedOrchid);
                Assert.Equal("Collection recovered.", StatusMessage);
            });
            Assert.Empty(displayed);
        }
        finally
        {
            DismissRemainingRecoveryDialogs();
        }
    }

    internal async Task CloseDuringEventOriginalAsync()
    {
        await WhileOriginalPendingAsync(AssertPhotoCloseProtected);
        await WaitUntilAsync(() => !Window.IsVisible);
        Assert.False(HoldsCollectionLease);
    }
}
