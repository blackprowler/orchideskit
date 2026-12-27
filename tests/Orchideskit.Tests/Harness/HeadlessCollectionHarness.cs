using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Xunit;

namespace Orchideskit.Tests.Harness;

public static class HeadlessCollectionHarness
{
    public static void AssertReadable(Color text, Color surface) => AssertContrast(text, surface, 4.5);

    public static void AssertContrast(Color text, Color surface, double minimum)
    {
        var ratio = (Luminance(text) + 0.05) / (Luminance(surface) + 0.05);
        var contrast = Math.Max(ratio, 1 / ratio);
        Assert.True(contrast >= minimum, $"Contrast {contrast:F2}:1 for {text} on {surface}");
    }

    public static Color Composite(IBrush? brush, Color background, double opacity = 1)
    {
        var solid = Assert.IsAssignableFrom<ISolidColorBrush>(brush);
        var color = solid.Color;
        var alpha = color.A / 255.0 * solid.Opacity * opacity;
        byte Blend(byte front, byte back) => (byte)Math.Round(front * alpha + back * (1 - alpha));
        return Color.FromRgb(Blend(color.R, background.R), Blend(color.G, background.G), Blend(color.B, background.B));
    }

    public static double Luminance(Color color)
    {
        static double Linear(byte value)
        {
            var s = value / 255.0;
            return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);
    }

    public static Color ColorOf(IBrush? brush) => Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;

    public static Task InCollectionWindow(Action<MainWindow> check, params string[] names) =>
        WithIsolatedCollection(async (window, _) =>
        {
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            check(window);
        }, names);

    public static async Task WaitForAdd(TextBox input, Action submit)
    {
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        input.PropertyChanged += (_, change) =>
        {
            if (change.Property == Control.IsEffectivelyEnabledProperty && input.IsEffectivelyEnabled)
                ready.TrySetResult();
        };
        submit();
        await ready.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    public static async Task WaitForFeedback(MainWindow window, Action action)
    {
        var message = window.FindControl<TextBlock>("Message")!;
        var updated = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        message.PropertyChanged += (_, change) =>
        {
            if (change.Property == TextBlock.TextProperty)
                updated.TrySetResult();
        };
        action();
        await updated.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    public static async Task CloseCollection(MainWindow window)
    {
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        window.Closed += (_, _) => closed.TrySetResult();
        window.Close();
        // A single close request finishes asynchronously while history is loading.
        if (window.IsVisible)
            await closed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(window.IsVisible, "The collection window refused to close after the test.");
    }

    public static Task WithIsolatedCollection(Func<MainWindow, string, Task> check, params string[] names) =>
        WithIsolatedCollection(typeof(App), check, names);

    public static async Task WithIsolatedCollection(Type entryPoint, Func<MainWindow, string, Task> check, params string[] names)
    {
        const string variable = "ORCHIDESKIT_DATA_DIR";
        var previous = Environment.GetEnvironmentVariable(variable);
        var directory = Directory.CreateTempSubdirectory("orchideskit-ui-");
        try
        {
            Environment.SetEnvironmentVariable(variable, directory.FullName);
            var path = Path.Combine(directory.FullName, "collection.db");
            var store = new OrchidStore(path);
            foreach (var name in names)
                store.Add(name);

            await using var session = HeadlessUnitTestSession.StartNew(entryPoint);
            await session.Dispatch(async () =>
            {
                var window = new MainWindow();
                try
                {
                    await check(window, path);
                }
                finally
                {
                    await CloseCollection(window);
                }
                return true;
            }, CancellationToken.None);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, previous);
            directory.Delete(recursive: true);
        }
    }
}
