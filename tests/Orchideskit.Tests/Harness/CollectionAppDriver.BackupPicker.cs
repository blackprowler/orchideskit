using System.ComponentModel;
using System.Runtime.InteropServices;
using Avalonia.Threading;
using Tmds.DBus.Protocol;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    private static Exception? NativePickerError(string provider, bool recover)
    {
        const int classNotRegistered = unchecked((int)0x80040154);
        var method = recover ? "OpenFile" : "SaveFile";
        return provider switch
        {
            "D-Bus" => new DBusErrorReplyException("org.freedesktop.DBus.Error.UnknownMethod",
                $"No such method {method} on interface org.freedesktop.portal.FileChooser"),
            "COM" => Assert.IsType<COMException>(Marshal.GetExceptionForHR(classNotRegistered, errorInfo: -1)),
            "Win32" => new Win32Exception(2, "File picker unavailable."),
            "cancel" => null,
            _ => throw new ArgumentOutOfRangeException(nameof(provider))
        };
    }

    internal async Task InterruptNativePickerAsync(bool recover, string provider)
    {
        var error = NativePickerError(provider, recover);
        var picker = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cancellation = new CancellationTokenSource();
        var escaped = false;
        var requests = 0;
        Task<string?> Pick()
        {
            requests++;
            return picker.Task;
        }

        // Like the photo picker specs, fail the test on a dispatcher escape. Only intercept
        // this provider's exact exception or a cancellation carrying its unique token.
        void Observe(object? sender, DispatcherUnhandledExceptionEventArgs args)
        {
            if (ReferenceEquals(args.Exception, error) ||
                args.Exception is OperationCanceledException cancelled && cancelled.CancellationToken == cancellation.Token)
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
            if (recover)
            {
                Window.PickRecoveryPath = Pick;
                ChooseMoreItem("Recover");
            }
            else
                await StartPortableAsync(_ => Pick(), includePhotos: true, keyboard: true);
            Assert.Equal(1, requests);
            Assert.False(IsMoreEnabled);
            if (error is null)
            {
                await cancellation.CancelAsync();
                picker.SetCanceled(cancellation.Token);
            }
            else
                picker.SetException(error);
            await WaitUntilAsync(() => IsMoreEnabled);
            await dispatcher.InvokeAsync(Window.UpdateLayout, DispatcherPriority.Background);
            Assert.False(escaped, $"The {provider} picker result escaped the {(recover ? "Recover" : "Back up")} command.");
            Assert.Equal(1, requests);
            Assert.Empty(Window.OwnedWindows);
        }
        finally
        {
            picker.TrySetResult(null);
            dispatcher.UnhandledException -= Observe;
        }
    }
}
