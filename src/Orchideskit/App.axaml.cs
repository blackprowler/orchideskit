using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace Orchideskit;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow();

        base.OnFrameworkInitializationCompleted();
    }

    internal static (string Path, FileStream Lease) LockCollection()
    {
        var directory = Environment.GetEnvironmentVariable("ORCHIDESKIT_DATA_DIR")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
                Environment.SpecialFolderOption.DoNotVerify), "Orchideskit");
        if (!Path.IsPathFullyQualified(directory))
            throw new IOException("The collection directory must be an absolute path.");

        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "collection.db");
        // Recovery can reuse IDs. Hold the handle, not a file-exists flag, for the window's lifetime.
        return (path, File.Open(path + "-lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None));
    }
}
