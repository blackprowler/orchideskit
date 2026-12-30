using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Platform;

namespace Orchideskit;

public partial class App : Application
{
    static App()
    {
        // Native popups render in their own visual tree, separate from the owner window.
        if (OperatingSystem.IsLinux())
            Visual.IsVisibleProperty.Changed.AddClassHandler<TopLevel>((root, _) =>
            {
                if (root.IsVisible)
                    TextOptions.SetTextRenderingMode(root, TextRenderingMode.Antialias);
            });
    }

    internal WindowPlacement? InitialPlacement { get; init; }
    internal double TextScale { get; init; } = 1;
    internal MainWindow? Workspace { get; private set; }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        // Avalonia already scales the window for display DPI. Text size is independent.
        Resources["CaptionSize"] = 14 * TextScale;
        Resources["ControlContentThemeFontSize"] = 15 * TextScale;
        Resources["ProfileIdSize"] = 16 * TextScale;
        Resources["SectionSize"] = 18 * TextScale;
        Resources["PlantTitleSize"] = 26 * TextScale;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (PlatformSettings is { } settings)
        {
            UpdateContrast(settings, settings.GetColorValues());
            settings.ColorValuesChanged += UpdateContrast;
            if (ApplicationLifetime is IControlledApplicationLifetime lifetime)
                lifetime.Exit += (_, _) => settings.ColorValuesChanged -= UpdateContrast;
        }

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = Workspace = new MainWindow(InitialPlacement);

        base.OnFrameworkInitializationCompleted();
    }

    private void UpdateContrast(object? sender, PlatformColorValues colors) =>
        Resources["HighContrast"] = colors.ContrastPreference == ColorContrastPreference.High;

    // The store reserves collection.db-* against backup destinations.
    private static string PlacementPath => Path.Combine(DataDirectory(), "collection.db-window.json");

    public static WindowPlacement? LoadPlacement()
    {
        try
        {
            using var file = File.OpenRead(PlacementPath);
            if (file.Length <= 4096)
                return JsonSerializer.Deserialize(file, PlacementJson.Default.WindowPlacement);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // Missing or damaged preferences must not block opening the collection.
        }
        return null;
    }

    public static void SavePlacement(WindowPlacement? placement)
    {
        if (placement is null)
            return;

        try
        {
            var path = PlacementPath;
            var temp = path + "." + Path.GetRandomFileName();
            using (var file = File.Open(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                JsonSerializer.Serialize(file, placement, PlacementJson.Default.WindowPlacement);
            File.Move(temp, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A read-only directory should not prevent exit.
        }
    }

    private static string DataDirectory()
    {
        var directory = Environment.GetEnvironmentVariable("ORCHIDESKIT_DATA_DIR")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
                Environment.SpecialFolderOption.DoNotVerify), "Orchideskit");
        if (!Path.IsPathFullyQualified(directory))
            throw new IOException("The collection directory must be an absolute path.");

        return directory;
    }

    internal static (string Path, FileStream Lease) LockCollection()
    {
        var directory = CollectionFiles.External(DataDirectory(), directory: true);
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "collection.db");
        // Recovery can reuse IDs. Hold the handle, not a file-exists flag, for the window's lifetime.
        return (path, File.Open(CollectionFiles.External(path + "-lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None));
    }
}
