using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Microsoft.Data.Sqlite;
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

    [Fact]
    public Task CollectionCountFitsAfterLoadingMultipleDigits() => InCollectionWindow(window =>
    {
        var count = Assert.Single(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "13");
        Assert.True(count.Bounds.Width >= count.TextLayout.Width,
            $"Count needs {count.TextLayout.Width} but has {count.Bounds.Width}.");
    }, Enumerable.Repeat("Vanda", 13).ToArray());

    [Fact]
    public Task RenameOpensWithTheSelectedPlantsNameAndId() => InCollectionWindow(window =>
    {
        var list = window.FindControl<ListBox>("OrchidList")!;
        var rename = Assert.Single(window.GetVisualDescendants().OfType<Button>(), b => b.Content is "Rename");
        Assert.False(rename.IsEffectivelyEnabled);

        list.SelectedIndex = 1;
        var plant = Assert.IsType<Orchid>(list.SelectedItem);
        Assert.True(rename.IsEffectivelyEnabled && rename.IsEffectivelyVisible);
        rename.Focus(NavigationMethod.Tab);
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        window.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);

        var editor = Assert.Single(window.OwnedWindows);
        editor.UpdateLayout();
        var draft = Assert.Single(editor.GetVisualDescendants().OfType<TextBox>());
        Assert.True(draft.IsFocused);
        Assert.Equal(plant.Name, draft.Text);
        var label = ControlAutomationPeer.CreatePeerForElement(draft)!.GetName();
        Assert.Contains($"#{plant.Id}", label);
        Assert.Contains(editor.GetVisualDescendants().OfType<TextBlock>(),
            t => t.IsEffectivelyVisible && t.Text == label);
    }, "Vanda", "Vanda", "Cattleya");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task CancellingRenameReturnsToTheUnchangedPlant(bool useEscape) =>
        WithIsolatedCollection(async (window, path) =>
        {
            await WaitForFeedback(window, window.Show);
            var list = window.FindControl<ListBox>("OrchidList")!;
            var saved = new OrchidStore(path).List();
            var editor = OpenRename(window, saved[1]);
            var row = Assert.IsType<ListBoxItem>(list.ContainerFromIndex(1));
            var draft = Assert.Single(editor.GetVisualDescendants().OfType<TextBox>());
            draft.Text = "Vanda Blue";
            Assert.Equal(saved, list.Items.Cast<Orchid>());
            if (!useEscape)
            {
                var cancel = Assert.Single(editor.GetVisualDescendants().OfType<Button>(), b => b.Content is "Cancel");
                Assert.True(cancel.IsEffectivelyVisible);
                cancel.Focus(NavigationMethod.Tab);
            }
            var key = useEscape ? PhysicalKey.Escape : PhysicalKey.Enter;
            editor.KeyPressQwerty(key, RawInputModifiers.None);
            window.KeyReleaseQwerty(key, RawInputModifiers.None);
            await Task.Yield();

            Assert.Empty(window.OwnedWindows);
            Assert.True(row.IsFocused && row.IsSelected);
            Assert.Equal(saved, list.Items.Cast<Orchid>());
            Assert.Equal(saved, new OrchidStore(path).List());
        }, "Vanda", "Vanda");

    [Fact]
    public Task SavingRenameUpdatesOnlyTheSelectedPlantAndKeepsItFocused() =>
        WithIsolatedCollection(async (window, path) =>
        {
            await WaitForFeedback(window, window.Show);
            var saved = new OrchidStore(path).List();
            var editor = OpenRename(window, saved[1]);
            var draft = Assert.Single(editor.GetVisualDescendants().OfType<TextBox>());
            draft.Text = "  Vanda Blue  ";
            var save = Assert.Single(editor.GetVisualDescendants().OfType<Button>(), b => b.Content is "Save changes");
            Assert.True(save.IsEffectivelyEnabled && save.IsEffectivelyVisible);
            await SubmitRename(editor);

            var list = window.FindControl<ListBox>("OrchidList")!;
            var renamed = saved[1] with { Name = "Vanda Blue" };
            Assert.Equal([saved[0], renamed], list.Items.Cast<Orchid>());
            Assert.Equal(renamed, list.SelectedItem);
            Assert.True(list.ContainerFromItem(renamed)!.IsFocused);
            Assert.Equal([saved[0], renamed], new OrchidStore(path).List());
        }, "Vanda", "Vanda");

    [Theory]
    [InlineData(false, "  ", "Enter an orchid name")]
    [InlineData(true, "Vanda Blue", "try again")]
    public Task RejectedRenameKeepsDraftAndSavedRowUntilRetry(bool offline, string name, string nextStep) =>
        WithIsolatedCollection(async (window, path) =>
        {
            await WaitForFeedback(window, window.Show);
            var saved = new OrchidStore(path).List();
            var editor = OpenRename(window, saved[1]);
            var draft = Assert.Single(editor.GetVisualDescendants().OfType<TextBox>());
            draft.Text = name;
            if (offline)
            {
                File.Move(path, path + ".offline");
                Directory.CreateDirectory(path);
            }

            var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            draft.GotFocus += (_, _) => ready.TrySetResult();
            editor.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            await ready.Task.WaitAsync(TimeSpan.FromSeconds(5));
            editor.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            Assert.True(draft.IsFocused && draft.IsEffectivelyEnabled);
            Assert.Equal(name, draft.Text);
            var feedback = ControlAutomationPeer.CreatePeerForElement(draft)!.GetHelpText();
            Assert.Contains(nextStep, feedback, StringComparison.OrdinalIgnoreCase);
            Assert.Contains(editor.GetVisualDescendants().OfType<TextBlock>(),
                t => t.IsEffectivelyVisible && t.Text == feedback);
            var list = window.FindControl<ListBox>("OrchidList")!;
            Assert.Equal(saved, list.Items.Cast<Orchid>());
            if (offline)
            {
                Directory.Delete(path);
                File.Move(path + ".offline", path);
            }
            Assert.Equal(saved, new OrchidStore(path).List());

            if (!offline)
                draft.Text = "Vanda Blue";
            await SubmitRename(editor);
            var renamed = saved[1] with { Name = "Vanda Blue" };
            Assert.Equal([saved[0], renamed], list.Items.Cast<Orchid>());
            Assert.Equal([saved[0], renamed], new OrchidStore(path).List());
        }, "Vanda", "Vanda");

    [Fact]
    public Task PendingRenameCannotBeDismissedBeforeTheWriteCompletes() =>
        WithIsolatedCollection(async (window, path) =>
        {
            await WaitForFeedback(window, window.Show);
            var plant = Assert.Single(new OrchidStore(path).List());
            var editor = OpenRename(window, plant);
            var draft = Assert.Single(editor.GetVisualDescendants().OfType<TextBox>());
            draft.Text = "Vanda Blue";
            var list = window.FindControl<ListBox>("OrchidList")!;

            // Hold the writer lock so the window cannot finish saving during these checks.
            var settings = new SqliteConnectionStringBuilder { DataSource = path, Pooling = false };
            using var connection = new SqliteConnection(settings.ToString());
            connection.Open();
            using var transaction = connection.BeginTransaction();
            var saving = SubmitRename(editor);
            Assert.False(draft.IsEffectivelyEnabled);
            Assert.Equal(plant, list.SelectedItem);
            editor.Close();
            Assert.Same(editor, Assert.Single(window.OwnedWindows));
            transaction.Rollback();
            await saving;

            Assert.Equal(plant with { Name = "Vanda Blue" }, list.SelectedItem);
            Assert.Equal(list.SelectedItem, Assert.Single(new OrchidStore(path).List()));
        }, "Vanda");

    private static Window OpenRename(MainWindow window, Orchid plant)
    {
        window.UpdateLayout();
        var list = window.FindControl<ListBox>("OrchidList")!;
        list.SelectedItem = plant;
        list.ContainerFromItem(plant)!.Focus(NavigationMethod.Tab);
        window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.None);
        window.KeyReleaseQwerty(PhysicalKey.Tab, RawInputModifiers.None);
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        window.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        var editor = Assert.Single(window.OwnedWindows);
        editor.UpdateLayout();
        return editor;
    }

    private static async Task SubmitRename(Window editor)
    {
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        editor.Closed += (_, _) => closed.TrySetResult();
        editor.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        await closed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await Task.Yield();
    }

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
