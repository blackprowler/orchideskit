using System.ComponentModel;
using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace Orchideskit;

internal static class PhotoPicker
{
    internal static async Task<string[]> Choose(Window owner, Func<FilePickerOpenOptions, Task<string[]>>? picker,
        string title, bool replace = false)
    {
        var options = new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = !replace,
            FileTypeFilter =
            [
                new FilePickerFileType("Photos")
                {
                    Patterns = ["*.jpg", "*.jpeg", "*.png", "*.webp"],
                    MimeTypes = ["image/jpeg", "image/png", "image/webp"]
                },
                FilePickerFileTypes.All
            ]
        };
        string[] paths;
        try
        {
            paths = picker is null ? await OpenPhotoFiles(owner, options) : await picker(options);
        }
        catch (OperationCanceledException)
        {
            // Some native providers report cancellation instead of an empty selection.
            return [];
        }
        catch (Exception error) when (error is COMException or Win32Exception or Tmds.DBus.Protocol.DBusExceptionBase)
        {
            throw new IOException("Couldn’t open the photo picker.", error);
        }

        if (replace && paths.Length > 1)
            throw new IOException("Choose one replacement photo.");
        return paths;
    }

    private static async Task<string[]> OpenPhotoFiles(Window owner, FilePickerOpenOptions options)
    {
        var files = await owner.StorageProvider.OpenFilePickerAsync(options);
        try
        {
            return files.Select(file => file.TryGetLocalPath() ?? throw new IOException("Choose local photos.")).ToArray();
        }
        finally
        {
            foreach (var file in files)
                file.Dispose();
        }
    }
}
