using Avalonia;

namespace Orchideskit;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // Keep preference I/O outside the UI event loop, including the final write.
        var builder = BuildAvaloniaApp();
        builder.StartWithClassicDesktopLifetime(args);
        if (builder.Instance is App app)
            App.SavePlacement(app.Workspace?.PlacementOnClose);
    }

    public static AppBuilder BuildAvaloniaApp()
    {
        var initial = App.LoadPlacement();
        return AppBuilder.Configure(() => new App { InitialPlacement = initial }).UsePlatformDetect().LogToTrace();
    }
}
