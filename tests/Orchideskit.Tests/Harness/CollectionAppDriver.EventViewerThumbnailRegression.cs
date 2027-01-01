using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    internal async Task WatchPendingBloomTileAsync(HistoryEntry source, bool firstReady, Action move)
    {
        // The usual diary and gallery helpers wait for every picture. Open from the
        // real History count while the selected Bloom still has an empty second tile.
        var row = EventRow(source);
        if (firstReady)
            await WaitUntilAsync(() => EventPictures(row).Length == 1);
        UsePhotoControl(Window, HistoryOpener(row, 2, preview: null), keyboard: true);
        Window.UpdateLayout();
        AssertDiaryEvent(source, numbered: true);
        UsePhotoControl(Window, ViewerCommand("Gallery"), keyboard: true);
        Window.UpdateLayout();
        var pictures = GalleryPictures;
        Assert.Equal(2, pictures.Length);
        Assert.Equal(firstReady, pictures[0].Source is not null);
        var pending = pictures[1];
        Assert.Null(pending.Source);
        FocusNextEventTile(tryNextRow: false);
        var label = AccessibleName(PhotoTile(pending));
        AssertEventNumber(label, source);
        Assert.Contains("Lip detail", label, StringComparison.Ordinal);

        // Catch even one frame under the stale event, before a later refresh can hide it.
        var shown = new List<PixelSize>();
        void Observe(object? sender, AvaloniaPropertyChangedEventArgs change)
        {
            if (pending.IsEffectivelyVisible && change.Property == Image.SourceProperty && change.NewValue is Bitmap pixels)
                shown.Add(pixels.PixelSize);
        }

        pending.PropertyChanged += Observe;
        try
        {
            move();
            await WaitUntilAsync(() => shown.Count != 0 || DiaryButtons("Reload History").Any());
            if (shown.Count != 0)
                Assert.Fail($"The old Bloom displayed {shown[0]} pixels for {label} after the photo moved.");
            Assert.Null(pending.Source);
            Assert.NotNull(pictures[0].Source);
            AssertDiaryEvent(source, numbered: true);
        }
        finally
        {
            pending.PropertyChanged -= Observe;
        }
    }
}
