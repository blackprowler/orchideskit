using System.Collections.Concurrent;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    private ScrollViewer SidebarScroll => Assert.Single(OrchidList.GetVisualDescendants().OfType<ScrollViewer>());

    internal void AssertNoSidebarPicture(long id)
    {
        SidebarSquare(id);
        Assert.Null(SidebarPicture(SidebarRow(id)));
    }

    private void AssertReleasedOutsideViewport(long id)
    {
        var row = SidebarRow(id);
        Assert.False(WindowBounds(row).Intersects(WindowBounds(SidebarScroll)));
        Assert.DoesNotContain(row.GetVisualDescendants().OfType<Image>(), image => image.Source is Bitmap);
    }

    private void ScrollSidebarToEnd()
    {
        SidebarScroll.ScrollToEnd();
        Window.UpdateLayout();
        Assert.True(SidebarScroll.Offset.Y > 0);
    }

    private long[] OrchidsInViewport()
    {
        var viewport = WindowBounds(SidebarScroll);
        return VisibleOrchids.Select(plant => plant.Id)
            .Where(id => viewport.Intersects(WindowBounds(SidebarRow(id)))).ToArray();
    }

    // Hold actual pixels between the background read and UI delivery. Holding SQLite
    // instead would prevent the very replacement or recovery being exercised here.
    // Like EnablePortableBackup, this observer cannot substitute bytes or skip a read.
    private async Task<long[]> HoldSidebarPictureAsync(long id, Action reveal, Func<Task> pending, Func<Task> released)
    {
        SidebarSquare(VisibleOrchids[0].Id);
        var property = Require(typeof(MainWindow).GetProperty("SidebarThumbnailRead",
            BindingFlags.NonPublic | BindingFlags.Instance));
        var reads = new ConcurrentQueue<long>();
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        void Observe(long orchid)
        {
            reads.Enqueue(orchid);
            if (Dispatcher.UIThread.CheckAccess())
            {
                ready.TrySetException(new InvalidOperationException("Reading a sidebar picture blocked the UI thread."));
                return;
            }
            if (orchid == id && ready.TrySetResult() && !release.Wait(TimeSpan.FromSeconds(15)))
                throw new TimeoutException("Timed out waiting to release the sidebar picture.");
        }

        property.SetValue(Window, (Action<long>)Observe);
        try
        {
            reveal();
            await ready.Task.WaitAsync(TimeSpan.FromSeconds(5));
            AssertNoSidebarPicture(id);
            Assert.True(HoldsCollectionLease);
            var completed = reads.ToArray();
            await pending();
            Assert.Equal(completed, reads.ToArray());
            release.Set();
            await released();
            return reads.ToArray();
        }
        finally
        {
            release.Set();
            property.SetValue(Window, null);
        }
    }

    internal async Task CloseWhileSidebarPendingAsync()
    {
        var reads = await HoldSidebarPictureAsync(5, () => Search("Chipped"), async () =>
        {
            Assert.Null(SelectedOrchid);
            Search("Basket");
            AssertNoSidebarPicture(17);
            await Dispatcher.UIThread.InvokeAsync(Window.UpdateLayout, DispatcherPriority.Background);
            AssertPhotoCloseProtected();
            Assert.True(HoldsCollectionLease);
        }, () => WaitUntilAsync(() => !Window.IsVisible));
        Assert.False(HoldsCollectionLease);
        Assert.Equal([5L], reads);
    }

    internal async Task RecoverWhileSidebarPendingAsync(string path)
    {
        var saved = Rows(DatabasePath);
        try
        {
            await HoldSidebarPictureAsync(5, () => Search("Chipped"), async () =>
            {
                ChooseRecovery(path, keyboard: true);
                var dialog = Require(await NextRecoveryDialogAsync());
                AssertReview(dialog, path, RecoveryReview.WithPhotos);
                UseRecoveryAction(dialog, "Replace collection", keyboard: true);
                await WaitUntilAsync(() => !dialog.IsVisible);
                await Dispatcher.UIThread.InvokeAsync(Window.UpdateLayout, DispatcherPriority.Background);
                Assert.True(HoldsCollectionLease);
                Assert.False(IsMoreEnabled);
                Assert.Equal(saved, Rows(DatabasePath));
            }, async () =>
            {
                Assert.NotNull(await FinishRecoveryAsync(RecoveryReview.WithPhotos, keyboard: true));
                Assert.Null(SelectedOrchid);
                Assert.Equal("Collection recovered.", StatusMessage);
            });
        }
        finally
        {
            DismissRemainingRecoveryDialogs();
        }
    }

    internal async Task BrowseWhileSidebarPendingAsync()
    {
        await AssertSidebarPixelsAsync(170, "RGBY");
        AssertReleasedOutsideViewport(124);
        var firstPage = OrchidsInViewport();
        var offset = default(Vector);
        var bounds = default(Rect);
        var reads = await HoldSidebarPictureAsync(124, ScrollSidebarToEnd, async () =>
        {
            AssertReleasedOutsideViewport(170);
            Search("Cattleya");
            Assert.DoesNotContain(VisibleOrchids, plant => plant.Id == 124);
            Search("Vanda");
            TabFromSearchToFilteredResults();
            Press(Window, PhysicalKey.End);
            Press(Window, PhysicalKey.ArrowUp);
            Assert.Equal(124L, SelectedOrchid?.Id);
            offset = SidebarScroll.Offset;
            Assert.True(offset.Y > 0);
            bounds = WindowBounds(SidebarSquare(124));
            Press(Window, PhysicalKey.ArrowDown);
            Assert.Equal(123L, SelectedOrchid?.Id);
            Press(Window, PhysicalKey.ArrowUp);
            Assert.Equal(124L, SelectedOrchid?.Id);
            AssertNoSidebarPicture(124);
            EnterSelectedProfile();
            await WaitForTimelineLoadedAsync();
            await AssertWaitingForMainAsync();
            Assert.True(ProfileHeadingFocused);
        }, async () =>
        {
            await AssertMainPixelsAsync(64, 96, "BRYG");
            await AssertSidebarPixelsAsync(124, "BRYG");
            await AssertSidebarPixelsAsync(123, "YBGR");
            Assert.Equal(bounds, WindowBounds(SidebarSquare(124)));
            Assert.Equal(offset, SidebarScroll.Offset);
            Assert.Equal("Vanda", Find<TextBox>("SearchInput").Text);
            Assert.True(ProfileHeadingFocused);
            Assert.Equal(124L, SelectedOrchid?.Id);
            AssertReleasedOutsideViewport(150);
        });
        // The intermediate filter was superseded before the active read finished.
        // Nothing half way down the unfiltered list ever came into view.
        var exposed = firstPage.Union(OrchidsInViewport()).ToHashSet();
        Assert.All(reads, id => Assert.Contains(id, exposed));
    }

    internal async Task ReplaceWhileSidebarPendingAsync(string replacement)
    {
        // Keep the diary open while the selected plant scrolls out of view and back.
        // The returning row starts another read of the cropped portrait.
        ScrollSidebarToEnd();
        await AssertSidebarPixelsAsync(5, "BRYG");
        await OpenPhotoProfileByKeyboardAsync(5);
        await OpenProfileAlbumAsync(1, [2, 1], keyboard: true);
        SelectDiaryPhoto(1, keyboard: true);
        var row = SidebarRow(5);
        var image = Require(SidebarPicture(row));
        SidebarScroll.ScrollToHome();
        Window.UpdateLayout();
        await SidebarPictureAsync(50);
        AssertReleasedOutsideViewport(5);
        var shown = new List<PixelSize>();
        void Observe(object? sender, AvaloniaPropertyChangedEventArgs change)
        {
            if (change.Property == Image.SourceProperty && change.NewValue is Bitmap bitmap)
                shown.Add(bitmap.PixelSize);
        }

        image.PropertyChanged += Observe;
        try
        {
            await HoldSidebarPictureAsync(5, ScrollSidebarToEnd, async () =>
            {
                await ReviewReplacementAsync(1, replacement, keyboard: true);
                await SavePictureChangeAsync(replace: true, keyboard: true);
                AssertNoSidebarPicture(5);
            }, async () =>
            {
                await AssertSidebarPixelsAsync(5, "YBGR");
                Assert.Same(row, SidebarRow(5));
                Assert.NotEmpty(shown);
                Assert.DoesNotContain(shown, size => size.Height > size.Width);
                await ReturnToProfileAsync(keyboard: true);
                await AssertMainPixelsAsync(96, 64, "YBGR");
            });
        }
        finally
        {
            image.PropertyChanged -= Observe;
        }
    }
}
