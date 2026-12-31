using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Tmds.DBus.Protocol;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    internal async Task CancelNativePhotoPickerAsync()
    {
        var status = StatusMessage;
        var picker = new TaskCompletionSource<string[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        StartPhotoPicker(_ => picker.Task);
        var busy = !IsMoreEnabled;
        picker.SetCanceled();
        await AssertPhotoReturnAsync();
        Assert.True(busy);
        Assert.True(AddPhotos.IsFocused);
        Assert.Equal(status, StatusMessage);
    }

    internal Task FailNativePhotoPickerAsync()
    {
        // REGDB_E_CLASSNOTREG models an unavailable provider. Ignore any thread-local IErrorInfo.
        const int classNotRegistered = unchecked((int)0x80040154);
        var failure = Assert.IsType<COMException>(Marshal.GetExceptionForHR(classNotRegistered, errorInfo: -1));
        return FailPhotoProviderAsync(failure);
    }

    internal Task FailLinuxPortalPhotoPickerAsync() =>
        FailPhotoProviderAsync(new DBusErrorReplyException("org.freedesktop.portal.Error.Failed", "File chooser unavailable."));

    private async Task FailPhotoProviderAsync(Exception failure)
    {
        var picker = new TaskCompletionSource<string[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var escaped = false;
        // An async void handler posts an uncaught error back to the dispatcher. Turn only
        // this injected error into a test failure and leave other exceptions untouched.
        void Observe(object? sender, DispatcherUnhandledExceptionEventArgs args)
        {
            if (ReferenceEquals(args.Exception, failure))
            {
                escaped = true;
                args.Handled = true;
            }
        }

        var dispatcher = Dispatcher.UIThread;
        dispatcher.UnhandledException += Observe;
        try
        {
            Assert.IsAssignableFrom<AvaloniaSynchronizationContext>(SynchronizationContext.Current);
            StartPhotoPicker(_ => picker.Task);
            picker.SetException(failure);
            await AssertPhotoReturnAsync();
            await dispatcher.InvokeAsync(Window.UpdateLayout, DispatcherPriority.Background);
            Assert.False(escaped, "The native picker exception escaped the Add photos command.");
        }
        finally
        {
            dispatcher.UnhandledException -= Observe;
        }
        Assert.True(AddPhotos.IsFocused);
        Assert.Contains(VisibleAnnouncements(), notice =>
            notice.Contains("photo", StringComparison.OrdinalIgnoreCase) &&
            notice.Contains("try again", StringComparison.OrdinalIgnoreCase));
    }

    // A reserved writer permits album reads but holds publication of a missing optimized
    // copy. Release it even if an assertion fails so the real thumbnail tasks can finish.
    internal async Task HoldPreviewPublicationAsync(Func<Task> whilePending)
    {
        using var writer = Connection(DatabasePath);
        await writer.OpenAsync();
        using var transaction = await writer.BeginTransactionAsync();
        try
        {
            await whilePending();
        }
        finally
        {
            await transaction.RollbackAsync();
        }
    }

    internal async Task CloseDuringPreviewPublicationAsync(Func<Task> queueThumbnails)
    {
        await HoldPreviewPublicationAsync(async () =>
        {
            await queueThumbnails();
            AssertPhotoCloseProtected();
            await Dispatcher.UIThread.InvokeAsync(Window.UpdateLayout, DispatcherPriority.Background);
            Assert.True(Window.IsVisible);
            Assert.True(HoldsCollectionLease);
        });
        // The pending Close must finish without a third request once the active read drains.
        await WaitUntilAsync(() => !Window.IsVisible);
        Assert.False(HoldsCollectionLease);
    }

    private Image AlbumPicture(int index) =>
        Assert.Single(Album.GetRealizedContainers().ElementAt(index).GetVisualDescendants().OfType<Image>());

    private Image DraftPicture => Assert.Single(PhotoDraftScope(0).GetVisualDescendants().OfType<Image>());

    internal async Task SelectBeforeThumbnailAsync(long orchidId, long photoId, int index = 0)
    {
        await SelectOrchidAsync(orchidId);
        await EnterProfileAlbumAsync(keyboard: false);
        await WaitUntilAsync(() => NamedLists(Window, "Profile photos").Any(list => list.ItemCount > index));
        Window.UpdateLayout();
        Assert.Equal(orchidId, SelectedOrchid?.Id);
        var edit = EditPhotoAction(index);
        Assert.Contains($"#{photoId}", AccessibleName(edit), StringComparison.Ordinal);
        Assert.True(edit.IsEffectivelyEnabled);
        Assert.Null(AlbumPicture(index).Source);
        Assert.True(HoldsCollectionLease);
    }

    internal async Task EditBeforeThumbnailAsync(int index, string date, string caption)
    {
        await EditPhotoAsync(index);
        Assert.Null(DraftPicture.Source);
        SetPhotoDraft(0, date, caption);
        Assert.True(PhotoField(0, "Caption").Focus(NavigationMethod.Tab));
        Assert.True(PhotoSave(null).IsEffectivelyEnabled);
    }

    internal async Task AssertLateEditPreviewAsync(int index)
    {
        var picture = AlbumPicture(index);
        await WaitUntilAsync(() => picture.Source is not null);
        await Dispatcher.UIThread.InvokeAsync(PhotoDialog.UpdateLayout, DispatcherPriority.Background);
        var preview = DraftPicture;
        Assert.Same(picture.Source, preview.Source);
        Assert.True(preview.IsEffectivelyVisible && preview.Bounds.Width > 0 && preview.Bounds.Height > 0);
        Assert.True(PhotoField(0, "Caption").IsFocused);
        Assert.True(PhotoSave(null).IsEffectivelyEnabled);
    }

    internal async Task DismissOpenPhotoDialogAsync(bool editing = false)
    {
        if (Window.OwnedWindows.Count > 0)
            await DismissPhotoDialogAsync(escape: true, editing: editing);
    }
}
