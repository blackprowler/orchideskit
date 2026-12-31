using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Orchideskit;

public partial class MainWindow
{
    // At most one read can be in flight. Removing its slot also revokes permission
    // to deliver to it, even if the same orchid or control comes back into view.
    private readonly HashSet<SidebarThumbnail> _requestedThumbnails = [];
    private SidebarThumbnail[]? _sidebarViewport;
    private bool _sidebarPosted;

    internal Action<long>? SidebarThumbnailRead { get; set; }

    private void WireSidebar()
    {
        Sidebar.AddHandler(ScrollViewer.ScrollChangedEvent, (_, _) => SidebarMoved());
        // Activity and full screen hide the parent without changing either list's own visibility.
        PropertyChanged += SidebarVisibilityChanged;
        Workspace.PropertyChanged += SidebarVisibilityChanged;
        Sidebar.PropertyChanged += SidebarVisibilityChanged;
        OrchidList.PropertyChanged += SidebarVisibilityChanged;
        Choices.PropertyChanged += SidebarVisibilityChanged;
        Workspace.PropertyChanged += (_, change) =>
        {
            if (change.Property == IsEnabledProperty && Workspace.IsEnabled)
                SidebarMoved();
        };
    }

    private void SidebarVisibilityChanged(object? sender, AvaloniaPropertyChangedEventArgs change)
    {
        if (change.Property == IsVisibleProperty)
            ResetSidebar();
    }

    private void ResetSidebar(long? orchidId = null)
    {
        foreach (var slot in _requestedThumbnails.ToArray())
        {
            if (orchidId is null || slot.DataContext is Orchid plant && plant.Id == orchidId)
                ReleaseThumbnail(slot);
        }
        SidebarMoved();
    }

    private void ReleaseThumbnail(SidebarThumbnail slot)
    {
        _requestedThumbnails.Remove(slot);
        slot.Clear();
    }

    private void SidebarMoved()
    {
        _sidebarViewport = null;
        ScheduleSidebar();
    }

    private void ScheduleSidebar()
    {
        if (_sidebarPosted || !IsVisible || _closeAfterReads)
            return;

        // Let layout and input settle. A burst of scrolls or searches should only
        // ever leave work for the final viewport, including while a photo is busy.
        _sidebarPosted = true;
        Dispatcher.UIThread.Post(UpdateSidebar, DispatcherPriority.Background);
    }

    private void UpdateSidebar()
    {
        _sidebarPosted = false;
        if (!IsVisible)
            return;
        if (_sidebarViewport is null)
        {
            _sidebarViewport = VisibleThumbnails();
            foreach (var old in _requestedThumbnails.Except(_sidebarViewport).ToArray())
                ReleaseThumbnail(old);
        }

        // Wait for selection metadata as well as the pictures it queues. A profile
        // requested during a thumbnail read will await that one read in LoadPictures.
        if (_pendingReads != 0 || !CanReadSidebar || _store is not { } store)
            return;
        foreach (var slot in _sidebarViewport)
        {
            if (slot.DataContext is Orchid plant && _requestedThumbnails.Add(slot))
            {
                _pendingReads++;
                _pictureLoad = LoadThumbnail(store, slot, plant.Id);
                return;
            }
        }
    }

    private bool CanReadSidebar => IsVisible && Workspace.IsEnabled && !_closeAfterReads && !_importingPhotos;

    private SidebarThumbnail[] VisibleThumbnails()
    {
        var panel = Choices.IsEffectivelyVisible ? Choices.Rows : OrchidList.ItemsPanelRoot;
        if (panel is not { IsEffectivelyVisible: true } || panel.FindAncestorOfType<ScrollViewer>() is not { } scroll ||
            scroll.TranslatePoint(default, panel) is not { } origin || scroll.Bounds.Height <= 0)
            return [];

        // Both stacks keep their accessible rows, including wrapped names and notes.
        // Only descend into rows intersecting the viewer, regardless of scroll depth.
        var rows = panel.Children;
        var first = 0;
        var end = rows.Count;
        while (first < end)
        {
            var middle = first + (end - first) / 2;
            if (rows[middle].Bounds.Bottom <= origin.Y)
                first = middle + 1;
            else
                end = middle;
        }
        var visible = new List<SidebarThumbnail>();
        var bottom = origin.Y + scroll.Bounds.Height;
        for (var index = first; index < rows.Count && rows[index].Bounds.Top < bottom; index++)
        {
            if (rows[index].FindDescendantOfType<SidebarThumbnail>() is { } slot)
                visible.Add(slot);
        }
        return visible.ToArray();
    }

    private async Task LoadThumbnail(OrchidStore store, SidebarThumbnail slot, long orchidId)
    {
        var observer = SidebarThumbnailRead;
        try
        {
            var picture = await Task.Run(() =>
            {
                using var image = store.SidebarPicture(orchidId, observer);
                return image is null ? null : ProfileAlbum.CopyPixels(image);
            });
            if (CanReadSidebar && _requestedThumbnails.Contains(slot) && slot.DataContext is Orchid plant &&
                plant.Id == orchidId && (_sidebarViewport ?? VisibleThumbnails()).Contains(slot))
                slot.Show(picture);
            else
            {
                picture?.Dispose();
                ReleaseThumbnail(slot);
            }
        }
        catch (Exception error) when (IsPhotoFailure(error))
        {
            // Leave this square empty until refresh. Other visible rows can still load.
        }
        finally
        {
            CompleteRead();
        }
    }
}
