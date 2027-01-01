using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    internal async Task EnterPendingEventDiaryAsync(HistoryEntry entry)
    {
        await EnterHistoryDiaryAsync(entry, 1, preview: 0, keyboard: true);
        await Dispatcher.UIThread.InvokeAsync(Window.UpdateLayout, DispatcherPriority.Background);
        AssertDiaryEvent(entry, numbered: false);
        Assert.Null(EventDiaryPicture.Source);
        Assert.True(HoldsCollectionLease);
    }

    // Observe real source changes, including a stale frame that is corrected
    // before the assertion about the final picture runs.
    internal async Task WatchForStaleEventAsync(HistoryEntry first, PixelSize obsolete,
        Func<Task> change, Func<Task> loaded)
    {
        Image? observed = null;
        var displayed = new List<PixelSize>();
        void Observe(object? sender, AvaloniaPropertyChangedEventArgs args)
        {
            if (sender is Image { IsEffectivelyVisible: true } && args.Property == Image.SourceProperty &&
                args.NewValue is Bitmap bitmap)
                displayed.Add(bitmap.PixelSize);
        }

        try
        {
            await HoldPreviewPublicationAsync(async () =>
            {
                await EnterPendingEventDiaryAsync(first);
                observed = EventDiaryPicture;
                observed.PropertyChanged += Observe;
                await change();
            });
            await loaded();
            Assert.DoesNotContain(obsolete, displayed);
        }
        finally
        {
            if (observed is not null)
                observed.PropertyChanged -= Observe;
        }
    }

    internal async Task RecoverWhileEventPendingAsync(HistoryEntry entry, string path)
    {
        var before = Rows(DatabasePath);
        try
        {
            await HoldPreviewPublicationAsync(async () =>
            {
                await EnterPendingEventDiaryAsync(entry);
                ChooseRecovery(path, keyboard: true);
                var dialog = Require(await NextRecoveryDialogAsync());
                AssertReview(dialog, path, RecoveryReview.WithPhotos);
                UseRecoveryAction(dialog, "Replace collection", keyboard: true);
                await WaitUntilAsync(() => !dialog.IsVisible);
                await Dispatcher.UIThread.InvokeAsync(Window.UpdateLayout, DispatcherPriority.Background);
                Assert.True(HoldsCollectionLease);
                Assert.False(IsMoreEnabled);
                Assert.Equal(before, Rows(DatabasePath));
                Assert.Empty(Window.OwnedWindows);
            });
            Assert.NotNull(await FinishRecoveryAsync(RecoveryReview.WithPhotos, keyboard: true));
            Assert.Null(SelectedOrchid);
            Assert.Equal("Collection recovered.", StatusMessage);
        }
        finally
        {
            DismissRemainingRecoveryDialogs();
        }
    }
}
