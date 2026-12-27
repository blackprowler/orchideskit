using Avalonia;

namespace Orchideskit;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Length == 1 && args[0] == "--smoke-check")
            return SmokeCheck.Run();

        // Keep preference I/O outside the UI event loop, including the final write.
        var builder = BuildAvaloniaApp();
        builder.StartWithClassicDesktopLifetime(args);
        if (builder.Instance is App app)
            App.SavePlacement(app.Workspace?.PlacementOnClose);
        return 0;
    }

    public static AppBuilder BuildAvaloniaApp()
    {
        var initial = App.LoadPlacement();
        var textScale = LoadTextScale();
        return AppBuilder.Configure(() => new App { InitialPlacement = initial, TextScale = textScale })
            .UsePlatformDetect().LogToTrace();
    }

    private static double LoadTextScale()
    {
        if (!OperatingSystem.IsWindows())
            return 1;

        try
        {
            var value = Microsoft.Win32.Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Microsoft\Accessibility", "TextScaleFactor", null);
            return value is int percent and >= 100 and <= 225 ? percent / 100d : 1;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            // Restricted access to desktop preferences must not block opening a collection.
            return 1;
        }
    }
}
