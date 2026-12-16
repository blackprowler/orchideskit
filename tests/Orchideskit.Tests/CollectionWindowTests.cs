using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Xunit;

namespace Orchideskit.Tests;

public sealed class CollectionWindowTests
{
    [Theory]
    [InlineData(false, "#F7FAFC", "#1A202C", "#6B46C1")]
    [InlineData(true, "#1A202C", "#F7FAFC", "#C084FC")]
    public Task CollectionAndAddActionUseContrastingThemePairs(bool dark, string canvas, string ink, string accent) =>
        InCollectionWindow(window =>
        {
            window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            var button = window.GetVisualDescendants().OfType<Button>().Single(b => b.Content is "Add orchid");
            var face = Assert.IsType<ContentPresenter>(button.Presenter);

            Assert.Equal(Color.Parse(accent), ColorOf(face.Background));
            Assert.Equal(Color.Parse(canvas), ColorOf(face.Foreground));
            Assert.Equal(Color.Parse(canvas), ColorOf(window.Background));
            Assert.Equal(Color.Parse(ink), ColorOf(window.Foreground));
        });

    [Fact]
    public Task OrchidNameStaysLabelledWhileTyping() => InCollectionWindow(window =>
    {
        var input = window.FindControl<TextBox>("NameInput")!;
        input.Text = "Vanda";
        window.UpdateLayout();

        var peer = ControlAutomationPeer.CreatePeerForElement(input)!;
        Assert.Equal("Orchid name", peer.GetName());
        Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(),
            label => label.IsEffectivelyVisible && label.Text == peer.GetName());
    });

    [Fact]
    public Task EntryFeedbackIsAccessibleFromTheNameField() => InCollectionWindow(window =>
    {
        var input = window.FindControl<TextBox>("NameInput")!;
        var message = window.FindControl<TextBlock>("Message")!;
        Assert.Equal("Add your first orchid to start your collection.", message.Text);
        Assert.Equal(message.Text, ControlAutomationPeer.CreatePeerForElement(input)!.GetHelpText());
        Assert.Equal(AutomationLiveSetting.Polite, ControlAutomationPeer.CreatePeerForElement(message)!.GetLiveSetting());
    });

    [Fact]
    public Task AddActionMovesBelowNameWhenLargeTextNeedsMoreRoom() => InCollectionWindow(window =>
    {
        var input = window.FindControl<TextBox>("NameInput")!;
        var add = window.GetVisualDescendants().OfType<Button>().Single(b => b.Content is "Add orchid");
        window.Width = window.MinWidth;
        window.Height = window.MinHeight;
        input.FontSize = add.FontSize = 28;
        window.UpdateLayout();

        Assert.True(add.Bounds.Top >= input.Bounds.Bottom);
        Assert.True(add.Bounds.Right <= input.Bounds.Right);
    });

    [Fact]
    public Task SameNameRowsAnnounceEachPlantsId() => InCollectionWindow(window =>
    {
        var list = window.FindControl<ListBox>("OrchidList")!;
        Assert.Equal(2, list.ItemCount);
        foreach (var item in list.Items)
        {
            var plant = Assert.IsType<Orchid>(item);
            var row = Assert.IsType<ListBoxItem>(list.ContainerFromItem(plant));
            var peer = ControlAutomationPeer.CreatePeerForElement(row)!;
            Assert.Equal($"Vanda, ID {plant.Id}", peer.GetName());
        }
    }, "Vanda", "Vanda");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task SelectedIdsStayReadable(bool dark) => InCollectionWindow(window =>
    {
        window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        var list = window.FindControl<ListBox>("OrchidList")!;
        list.SelectedIndex = 0;
        var row = Assert.IsType<ListBoxItem>(list.ContainerFromIndex(0));
        var face = Assert.IsType<ContentPresenter>(row.Presenter);
        var id = row.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text!.StartsWith('#'));

        var surface = Composite(face.Background, ColorOf(window.Background));
        var text = Composite(id.Foreground, surface, id.Opacity);
        AssertReadable(text, surface);
    }, "Vanda");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task HighlightedNameStaysReadable(bool dark) => InCollectionWindow(window =>
    {
        window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        var input = window.FindControl<TextBox>("NameInput")!;
        input.Text = "Vanda";
        input.SelectAll();

        var surface = Composite(input.SelectionBrush, ColorOf(input.Background));
        var text = Composite(input.SelectionForegroundBrush ?? input.Foreground, surface);
        AssertReadable(text, surface);
    });

    [Fact]
    public Task ArrowNavigationKeepsAFocusOutlineDistinctFromSelection() => InCollectionWindow(window =>
    {
        var list = window.FindControl<ListBox>("OrchidList")!;
        list.ContainerFromIndex(0)!.Focus(NavigationMethod.Tab);
        window.KeyPressQwerty(PhysicalKey.ArrowDown, RawInputModifiers.None);
        window.KeyReleaseQwerty(PhysicalKey.ArrowDown, RawInputModifiers.None);
        var row = Assert.IsType<ListBoxItem>(list.ContainerFromIndex(1));
        Assert.True(row.IsFocused && row.IsSelected);
        var face = Assert.IsType<ContentPresenter>(row.Presenter);
        Assert.NotNull(face.BorderBrush);
        Assert.True(face.BorderThickness.Left > 0);
        var outline = face.BorderBrush;

        window.FindControl<TextBox>("NameInput")!.Focus();
        Assert.True(row.IsSelected);
        Assert.NotEqual(outline, face.BorderBrush);
    }, "Vanda", "Vanda");

    [Theory]
    [InlineData(false, "restart")]
    [InlineData(true, "try again")]
    public Task UnavailableCollectionGivesARecoveryStep(bool saving, string nextStep) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var input = window.FindControl<TextBox>("NameInput")!;
            if (saving)
            {
                await WaitForFeedback(window, window.Show);
                input.Text = "Vanda";
            }

            // Make the disposable database inaccessible without relying on OS-specific permissions.
            File.Move(path, path + ".offline");
            Directory.CreateDirectory(path);
            if (saving)
            {
                await WaitForFeedback(window, () => window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None));
                Assert.Equal("Vanda", input.Text);
                Assert.True(input.IsFocused);
            }
            else
            {
                await WaitForFeedback(window, window.Show);
                Assert.False(input.IsEffectivelyEnabled);
            }

            var feedback = window.FindControl<TextBlock>("Message")!.Text;
            Assert.Contains(nextStep, feedback, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("SQLite", feedback, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(0, window.FindControl<ListBox>("OrchidList")!.ItemCount);
        });

    private static void AssertReadable(Color text, Color surface)
    {
        var ratio = (Luminance(text) + 0.05) / (Luminance(surface) + 0.05);
        var contrast = Math.Max(ratio, 1 / ratio);
        Assert.True(contrast >= 4.5, $"Contrast {contrast:F2}:1 for {text} on {surface}");
    }

    private static Color Composite(IBrush? brush, Color background, double opacity = 1)
    {
        var color = ColorOf(brush);
        var alpha = color.A / 255.0 * brush!.Opacity * opacity;
        byte Blend(byte front, byte back) => (byte)Math.Round(front * alpha + back * (1 - alpha));
        return Color.FromRgb(Blend(color.R, background.R), Blend(color.G, background.G), Blend(color.B, background.B));
    }

    private static double Luminance(Color color)
    {
        static double Linear(byte value)
        {
            var s = value / 255.0;
            return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);
    }

    private static Color ColorOf(IBrush? brush) => Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;

    private static Task InCollectionWindow(Action<MainWindow> check, params string[] names) =>
        WithIsolatedCollection(async (window, _) =>
        {
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            check(window);
        }, names);

    private static async Task WaitForFeedback(MainWindow window, Action action)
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

    private static async Task WithIsolatedCollection(Func<MainWindow, string, Task> check, params string[] names)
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

            await using var session = HeadlessUnitTestSession.StartNew(typeof(App));
            await session.Dispatch(async () =>
            {
                var window = new MainWindow();
                try
                {
                    await check(window, path);
                    return true;
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, previous);
            directory.Delete(recursive: true);
        }
    }
}
