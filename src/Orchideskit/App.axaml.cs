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

    internal static OrchidStore OpenCollection()
    {
        var directory = Environment.GetEnvironmentVariable("ORCHIDESKIT_DATA_DIR")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
                Environment.SpecialFolderOption.DoNotVerify), "Orchideskit");
        if (!Path.IsPathFullyQualified(directory))
            throw new IOException("The collection directory must be an absolute path.");

        Directory.CreateDirectory(directory);
        return new OrchidStore(Path.Combine(directory, "collection.db"));
    }
}
