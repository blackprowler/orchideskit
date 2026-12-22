using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Data.Sqlite;
using Xunit;
using IconPath = Avalonia.Controls.Shapes.Path;

namespace Orchideskit.Tests;

public sealed partial class CollectionWindowTests
{
    [Fact]
    public Task MilestoneOneCollectionRoundTrip() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var first = store.Add("Vanda");
            var hybrid = store.Add("Vanda") with { Classification = Classification.Hybrid };
            store.SaveClassification(hybrid.Id, hybrid.Classification);
            await WaitForFeedback(window, window.Show);
            var list = window.FindControl<ListBox>("OrchidList")!;
            window.FindControl<TextBox>("SearchInput")!.Text = "and";
            window.UpdateLayout();
            Assert.Equal([hybrid, first], list.Items.Cast<Orchid>());
            foreach (var plant in new[] { first, hybrid })
            {
                Click(window, list.ContainerFromItem(plant)!);
                Press(window, PhysicalKey.Enter);
                AssertProfile(window, plant);
                Assert.Contains(plant.Classification.ToString(), ProfileText(window));
                if (plant == first)
                    ReturnToResults(window);
            }
            var editor = OpenDialog("Rename");
            Assert.Single(editor.GetVisualDescendants().OfType<TextBox>()).Text = "Vanda Blue";
            await SubmitEditor(editor);
            hybrid = hybrid with { Name = "Vanda Blue" };
            window.UpdateLayout();
            AssertProfile(window, hybrid);
            await AddEvent("Division");
            ReturnToResults(window);
            var children = store.List().Take(2).ToArray();
            Click(window, list.ContainerFromItem(children[0])!);
            Press(window, PhysicalKey.Enter);
            await AddEvent("Bloom");
            ReturnToResults(window);
            Click(window, list.ContainerFromItem(first)!);
            Press(window, PhysicalKey.Enter);
            editor = OpenDialog("Archive orchid");
            editor.FindControl<ComboBox>("Reason")!.SelectedItem = "Other";
            VisibleButton(editor, "Archive orchid").Focus();
            await SubmitEditor(editor);
            window.UpdateLayout();
            Click(window, VisibleButton(window, "Archive"));
            var backup = path + ".backup.db";
            window.PickBackupPath = _ => Task.FromResult<string?>(backup);
            ChooseMore(window, "Back up");
            await WaitForBackup(VisibleButton(window, "More"));
            Assert.True(File.Exists(backup));
            store.Add("Not in the backup");
            window.PickRecoveryPath = () => Task.FromResult<string?>(backup);
            ChooseMore(window, "Recover");
            var confirm = Assert.Single(window.OwnedWindows);
            confirm.UpdateLayout();
            VisibleButton(confirm, "Replace collection").Focus();
            await SubmitEditor(confirm);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            while (!window.OwnedWindows.Any())
                await Task.Delay(10, timeout.Token);
            var receipt = Assert.Single(window.OwnedWindows);
            receipt.UpdateLayout();
            Click(receipt, VisibleButton(receipt, "Close"));
            window.UpdateLayout();
            Assert.Equal(first.Id, Assert.IsType<Orchid>(Assert.Single(list.Items)).Id);
            Click(window, list.ContainerFromIndex(0)!);
            Press(window, PhysicalKey.Enter);
            editor = OpenDialog("Restore orchid");
            VisibleButton(editor, "Restore orchid").Focus();
            await SubmitEditor(editor);
            window.Close();

            var reopened = new OrchidStore(path);
            Assert.Equal([children[0], children[1], hybrid, first], reopened.ListAll());
            var division = Assert.Single(reopened.History(hybrid.Id));
            Assert.Equal("Division", division.Kind);
            Assert.All(children, child => Assert.Equal(new DivisionOrigin(division.EventId!.Value, hybrid.Id, "2024"), child.Origin));
            Assert.Equal("Bloom", Assert.Single(reopened.History(children[0].Id)).Kind);
            Assert.Empty(reopened.History(children[1].Id));

            Window OpenDialog(string label)
            {
                ClickProfileAction(window, label);
                var dialog = Assert.Single(window.OwnedWindows);
                dialog.UpdateLayout();
                return dialog;
            }

            async Task AddEvent(string kind)
            {
                var history = OpenDialog("History");
                await LoadedHistory(history);
                var draft = OpenEvent(history, VisibleButton(history, "Add event"));
                draft.FindControl<ComboBox>("Kind")!.SelectedItem = kind;
                draft.FindControl<TextBox>("DateInput")!.Text = "2024";
                draft.UpdateLayout();
                if (kind == "Division")
                {
                    Click(draft, VisibleButton(draft, "Add child"));
                    Click(draft, VisibleButton(draft, "Add child"));
                }
                VisibleButton(draft, "Save changes").Focus();
                await SubmitEditor(draft);
                await LoadedHistory(history);
                Click(history, VisibleButton(history, "Close"));
                await Task.Yield();
                window.UpdateLayout();
            }
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task MoreOffersCollectionCommandsWithoutASelection(bool archive) =>
        WithIsolatedCollection(async (window, _) =>
        {
            window.Width = window.MinWidth;
            window.Height = window.MinHeight;
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            if (archive)
                Click(window, VisibleButton(window, "Archive"));
            var list = window.FindControl<ListBox>("OrchidList")!;
            Assert.Null(list.SelectedItem);
            var more = VisibleButton(window, "More");
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(),
                b => b.IsEffectivelyVisible && b.Content is "Back up" or "Recover");
            window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.Shift);
            window.KeyReleaseQwerty(PhysicalKey.Tab, RawInputModifiers.Shift);
            Assert.True(more.IsFocused);
            Press(window, PhysicalKey.Enter);
            var menu = Assert.IsType<MenuFlyout>(more.Flyout);
            Assert.True(menu.IsOpen);
            var items = menu.Items.Cast<MenuItem>().ToArray();
            Assert.Equal(["Back up", "Recover"], items.Select(i => i.Header));
            Assert.Equal(["Back up collection", "Recover collection from backup"],
                items.Select(i => ControlAutomationPeer.CreatePeerForElement(i)!.GetName()));
            var popup = TopLevel.GetTopLevel(items[0])!;
            popup.UpdateLayout();
            Assert.All(items, item => Assert.True(item.IsEffectivelyEnabled && item.IsEffectivelyVisible));
            Press(popup, PhysicalKey.Escape);
            Assert.False(menu.IsOpen);
            Assert.True(more.IsFocused);
            Assert.Null(list.SelectedItem);
        }, "Vanda");

    [Theory]
    [InlineData("More", false)]
    [InlineData("More", true)]
    [InlineData("Edit details", false)]
    [InlineData("Edit details", true)]
    public Task CollectionMenusInsetHoverAndOutlineKeyboardFocus(string command, bool dark) =>
        WithIsolatedCollection(async (window, _) =>
        {
            window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            Click(window, window.FindControl<ListBox>("OrchidList")!.ContainerFromIndex(0)!);
            var button = VisibleButton(window, command);
            var trigger = button.GetVisualDescendants().OfType<Border>().First();
            var restingFill = trigger.Background;
            Click(window, button);
            var items = Assert.IsType<MenuFlyout>(button.Flyout).Items.Cast<MenuItem>().ToArray();
            var popup = TopLevel.GetTopLevel(items[0])!;
            popup.UpdateLayout();
            var surface = popup.GetVisualDescendants().OfType<MenuFlyoutPresenter>().Single()
                .GetVisualDescendants().OfType<Border>().First();
            Assert.Equal(Color.Parse(dark ? "#202838" : "#FFFFFF"), ColorOf(surface.Background));
            Assert.Equal(Color.Parse(dark ? "#3D495B" : "#DCE1EA"), ColorOf(surface.BorderBrush));
            Assert.Equal(new Thickness(1), surface.BorderThickness);
            Assert.True(surface.CornerRadius.TopLeft > 0);
            Assert.True(surface.Bounds.Width >= 240);
            var first = items[0].TranslatePoint(default, surface)!.Value;
            var end = items[^1].TranslatePoint(new Point(items[^1].Bounds.Width, items[^1].Bounds.Height), surface)!.Value;
            Assert.Equal(new Point(6, 6), first);
            Assert.Equal(new Point(surface.Bounds.Width - 6, surface.Bounds.Height - 6), end);

            var second = items[1];
            popup.MouseMove(second.TranslatePoint(new Point(12, 12), popup)!.Value);
            var hovered = second.GetVisualDescendants().OfType<Border>().First();
            Assert.True(second.IsPointerOver);
            Assert.True(hovered.CornerRadius.TopLeft > 0);
            var tint = Color.Parse(dark ? "#392E56" : "#EDE7FB");
            Assert.Equal(tint, ColorOf(hovered.Background));
            Assert.Equal(tint, ColorOf(trigger.Background));
            AssertReadable(ColorOf(second.Foreground), tint);
            Assert.True(hovered.BorderBrush is null || ColorOf(hovered.BorderBrush).A == 0);

            Press(popup, PhysicalKey.ArrowUp);
            Assert.True(items[0].IsFocused);
            var focused = items[0].GetVisualDescendants().OfType<Border>().First();
            Assert.Equal(tint, ColorOf(focused.Background));
            Assert.Equal(new Thickness(2), focused.BorderThickness);
            AssertContrast(ColorOf(focused.BorderBrush), tint, 3);
            AssertContrast(ColorOf(focused.BorderBrush), ColorOf(surface.Background), 3);

            // A stationary pointer must not hide focus when we arrow back to its row.
            Press(popup, PhysicalKey.ArrowDown);
            Assert.True(second.IsFocused && second.IsPointerOver);
            Assert.Equal(focused.BorderThickness, hovered.BorderThickness);
            AssertContrast(ColorOf(hovered.BorderBrush), tint, 3);
            Press(popup, PhysicalKey.Escape);
            window.MouseMove(default);
            Assert.True(button.IsFocused);
            Assert.Equal(restingFill, trigger.Background);
        }, "Vanda");

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public Task DismissingMoreReturnsVisibleFocusToItsButton(bool dark, bool keyboard) =>
        WithIsolatedCollection(async (window, _) =>
        {
            window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            var more = VisibleButton(window, "More");
            var face = more.GetVisualDescendants().OfType<Border>().First();
            var restingBorder = face.BorderBrush;
            if (keyboard)
            {
                more.Focus(NavigationMethod.Tab);
                Press(window, PhysicalKey.Enter);
            }
            else
                Click(window, more);
            var menu = Assert.IsType<MenuFlyout>(more.Flyout);
            Assert.True(menu.IsOpen);
            if (keyboard)
                Press(TopLevel.GetTopLevel((MenuItem)menu.Items[0]!)!, PhysicalKey.Escape);
            else
                Click(window, more);
            window.MouseMove(default);
            Assert.False(menu.IsOpen);
            Assert.True(more.IsFocused);
            Assert.NotEqual(restingBorder, face.BorderBrush);
            Assert.True(face.BorderThickness.Left > 0);
            var surface = Color.Parse(dark ? "#202838" : "#FFFFFF");
            AssertContrast(Composite(face.BorderBrush, surface), surface, 3);
        }, "Vanda");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task MoreMenuClearlyMarksTheFocusedCommand(bool dark) =>
        WithIsolatedCollection(async (window, _) =>
        {
            window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            await WaitForFeedback(window, window.Show);
            var more = VisibleButton(window, "More");
            more.Focus(NavigationMethod.Tab);
            Press(window, PhysicalKey.Enter);
            var items = Assert.IsType<MenuFlyout>(more.Flyout).Items.Cast<MenuItem>().ToArray();
            var popup = TopLevel.GetTopLevel(items[0])!;
            foreach (var item in items)
                item.FontSize = 18;
            popup.UpdateLayout();
            foreach (var item in items)
            {
                Assert.True(item.IsFocused);
                var face = item.GetVisualDescendants().OfType<Border>().First();
                Assert.True(face.BorderThickness.Left > 0 && face.BorderBrush is not null,
                    $"Missing focus outline on {item.Header} ({face.Name}, {face.BorderThickness}, {face.BorderBrush}).");
                var background = Composite(face.Background, ColorOf(window.Background));
                AssertContrast(Composite(face.BorderBrush, background), background, 3);
                AssertReadable(ColorOf(item.Foreground), background);
                var outline = face.BorderBrush;
                Press(popup, PhysicalKey.ArrowDown);
                Assert.NotEqual(outline, face.BorderBrush);
            }
            Press(popup, PhysicalKey.Escape);
        });

    [Fact]
    public Task RecoveryErrorLeavesAWholeRowReachableAtMinimumSize() =>
        WithIsolatedCollection(async (window, path) =>
        {
            window.Width = window.MinWidth;
            window.Height = window.MinHeight;
            await WaitForFeedback(window, window.Show);
            foreach (var button in window.GetVisualDescendants().OfType<Button>())
                button.FontSize = 15;
            window.UpdateLayout();
            window.PickRecoveryPath = () => Task.FromResult<string?>(path + ".missing");
            var dialogOwner = VisibleButton(window, "More");
            ChooseMore(window, "Recover", keyboard: true);
            var confirmation = Assert.Single(window.OwnedWindows);
            confirmation.UpdateLayout();
            Click(confirmation, VisibleButton(confirmation, "Replace collection"));
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            while (!dialogOwner.IsEffectivelyEnabled)
                await Task.Delay(10, timeout.Token);
            window.UpdateLayout();
            Assert.StartsWith("Couldn’t recover", window.FindControl<TextBlock>("Message")!.Text);
            var list = window.FindControl<ListBox>("OrchidList")!;
            var row = list.ContainerFromIndex(0)!;
            Assert.True(row.Focus(NavigationMethod.Tab));
            window.UpdateLayout();
            var top = row.TranslatePoint(default, list)!.Value.Y;
            Assert.True(top >= 0 && top + row.Bounds.Height <= list.Bounds.Height,
                $"Row at {top} height {row.Bounds.Height}, list {list.Bounds}, feedback {window.FindControl<TextBlock>("Message")!.Bounds}, " +
                string.Join(", ", window.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible).Select(b => $"{b.Content}: {b.Bounds}")));
        }, "Léa");

    [Fact]
    public Task OnlyOneWindowCanEditOrRecoverTheSameCollection() =>
        WithIsolatedCollection(async (window, path) =>
        {
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            var list = window.FindControl<ListBox>("OrchidList")!;
            Click(window, list.ContainerFromIndex(0)!);
            ClickProfileAction(window, "Rename");
            var editor = Assert.Single(window.OwnedWindows);
            var second = new MainWindow();
            try
            {
                await WaitForFeedback(second, second.Show);
                second.UpdateLayout();
                Assert.False(VisibleButton(second, "More").IsEffectivelyEnabled);
                Assert.False(VisibleButton(second, "Add orchid").IsEffectivelyEnabled);
                Assert.Contains("already open", second.FindControl<TextBlock>("Message")!.Text);
            }
            finally
            {
                second.Close();
            }

            editor.UpdateLayout();
            Assert.Single(editor.GetVisualDescendants().OfType<TextBox>()).Text = "Vanda Blue";
            await SubmitEditor(editor);
            await CloseCollection(window);
            var reopened = new MainWindow();
            try
            {
                await WaitForFeedback(reopened, reopened.Show);
                reopened.UpdateLayout();
                Assert.True(VisibleButton(reopened, "More").IsEffectivelyEnabled);
                Assert.Equal("Vanda Blue", Assert.Single(new OrchidStore(path).List()).Name);
            }
            finally
            {
                reopened.Close();
            }
        }, "Vanda");

    [Fact]
    public Task PendingRecoveryPreventsClosingOrEditingTheCollection() =>
        WithIsolatedCollection(async (window, _) =>
        {
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            var picker = new TaskCompletionSource<string?>();
            window.PickRecoveryPath = () => picker.Task;
            var more = VisibleButton(window, "More");
            ChooseMore(window, "Recover");
            Assert.False(more.IsEffectivelyEnabled);
            Assert.False(VisibleButton(window, "Add orchid").IsEffectivelyEnabled);
            Assert.False(more.Flyout!.IsOpen);
            window.Close();
            var stayedOpen = window.IsVisible;
            picker.SetResult(null);
            await Task.Yield();
            Assert.True(stayedOpen);
            Assert.True(more.IsEffectivelyEnabled);
            Assert.True(VisibleButton(window, "Add orchid").IsEffectivelyEnabled);
        });

    [Fact]
    public Task RecoveryAfterCorruptStartupPreservesTheDamagedFile() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var backup = path + ".good";
            var store = new OrchidStore(path);
            var original = Assert.Single(store.List());
            store.Backup(backup);
            var bytes = File.ReadAllBytes(backup);
            File.WriteAllText(path, "Damaged SQLite header");
            var damaged = File.ReadAllBytes(path);
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            var more = VisibleButton(window, "More");
            Assert.True(more.IsFocused);
            var menu = Assert.IsType<MenuFlyout>(more.Flyout);
            var backupItem = Assert.Single(menu.Items.Cast<MenuItem>(), i => Equals(i.Header, "Back up"));
            Assert.False(backupItem.IsEnabled);
            Assert.False(VisibleButton(window, "Add orchid").IsEffectivelyEnabled);
            Assert.Contains("More → Recover", window.FindControl<TextBlock>("Message")!.Text);

            Window Confirm(string source)
            {
                window.PickRecoveryPath = () => Task.FromResult<string?>(source);
                ChooseMore(window, "Recover");
                var dialog = Assert.Single(window.OwnedWindows);
                dialog.UpdateLayout();
                Assert.True(VisibleButton(dialog, "Cancel").IsFocused);
                Assert.Contains("damaged", dialog.FindControl<TextBlock>("Prompt")!.Text);
                return dialog;
            }

            var dialog = Confirm(backup);
            Click(dialog, VisibleButton(dialog, "Cancel"));
            Assert.Equal(damaged, File.ReadAllBytes(path));
            var invalid = path + ".bad";
            File.WriteAllText(invalid, "Not a backup");
            dialog = Confirm(invalid);
            Click(dialog, VisibleButton(dialog, "Replace collection"));
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            while (!more.IsEffectivelyEnabled)
                await Task.Delay(10, timeout.Token);
            Assert.StartsWith("Couldn’t recover", window.FindControl<TextBlock>("Message")!.Text);
            Assert.Equal(damaged, File.ReadAllBytes(path));
            Assert.False(VisibleButton(window, "Add orchid").IsEffectivelyEnabled);

            dialog = Confirm(backup);
            Click(dialog, VisibleButton(dialog, "Replace collection"));
            while (!window.OwnedWindows.Any() && !more.IsEffectivelyEnabled)
                await Task.Delay(10, timeout.Token);
            var receipt = Assert.Single(window.OwnedWindows);
            receipt.UpdateLayout();
            Assert.Contains("damaged", receipt.FindControl<TextBlock>("Prompt")!.Text);
            var saved = Assert.Single(receipt.GetVisualDescendants().OfType<TextBox>()).Text!;
            Assert.Equal(damaged, File.ReadAllBytes(saved));
            Click(receipt, VisibleButton(receipt, "Close"));
            window.UpdateLayout();
            Assert.True(more.IsEffectivelyEnabled && backupItem.IsEnabled);
            Assert.True(VisibleButton(window, "Add orchid").IsEffectivelyEnabled);
            Assert.Equal(original, Assert.Single(window.FindControl<ListBox>("OrchidList")!.Items));
            Assert.Equal([original], new OrchidStore(path).List());
            Assert.Equal(bytes, File.ReadAllBytes(backup));
        }, "Vanda");

    [Theory]
    [InlineData("healthy")]
    [InlineData("journal")]
    [InlineData("blocked folder")]
    public Task DamagedRecoveryStopsWhenReplacementIsUnsafe(string condition) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var backup = path + ".good";
            new OrchidStore(path).Backup(backup);
            File.WriteAllText(path, "Damaged SQLite header");
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            var more = VisibleButton(window, "More");
            window.PickRecoveryPath = () => Task.FromResult<string?>(backup);
            ChooseMore(window, "Recover");
            var confirm = Assert.Single(window.OwnedWindows);
            confirm.UpdateLayout();
            if (condition == "healthy")
            {
                File.Copy(backup, path, overwrite: true);
                new OrchidStore(path).Add("New plant");
            }
            else if (condition == "journal")
                File.WriteAllText(path + "-wal", "Keep this journal");
            else
                File.WriteAllText(Path.Combine(Path.GetDirectoryName(path)!, "Recovery backups"), "Blocked");
            var original = File.ReadAllBytes(path);
            Click(confirm, VisibleButton(confirm, "Replace collection"));
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            while (!more.IsEffectivelyEnabled && !window.OwnedWindows.Any())
                await Task.Delay(10, timeout.Token);
            Assert.Empty(window.OwnedWindows);
            Assert.StartsWith("Couldn’t recover", window.FindControl<TextBlock>("Message")!.Text);
            Assert.Equal(original, File.ReadAllBytes(path));
            if (condition == "journal")
                Assert.Equal("Keep this journal", File.ReadAllText(path + "-wal"));
        }, "Vanda");

    [Fact]
    public Task NewerCollectionCannotBeReplacedAsDamaged() =>
        WithIsolatedCollection(async (window, path) =>
        {
            using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString()))
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = "PRAGMA user_version = 99;";
                command.ExecuteNonQuery();
            }
            var original = File.ReadAllBytes(path);
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            Assert.False(VisibleButton(window, "More").IsEffectivelyEnabled);
            Assert.Equal(original, File.ReadAllBytes(path));
        }, "Vanda");

    [Fact]
    public Task RecoverCollectionConfirmsReplacementAndShowsTheSafetyPath() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var backup = path + ".copy.db";
            var recovered = new OrchidStore(backup).Add("Vanda");
            window.Width = window.MinWidth;
            window.Height = window.MinHeight;
            await WaitForFeedback(window, window.Show);
            var name = OpenAdd(window);
            window.KeyTextInput("Old draft");
            var search = window.FindControl<TextBox>("SearchInput")!;
            search.Focus();
            window.KeyTextInput("Léa");
            window.UpdateLayout();
            var list = window.FindControl<ListBox>("OrchidList")!;
            list.SelectedIndex = 0;
            var original = Assert.IsType<Orchid>(list.SelectedItem);
            Assert.Equal(original.Id, recovered.Id);
            var button = VisibleButton(window, "More");
            window.PickRecoveryPath = () => Task.FromResult<string?>(backup);
            ChooseMore(window, "Recover", keyboard: true);
            var dialog = Assert.Single(window.OwnedWindows);
            dialog.UpdateLayout();
            Assert.True(VisibleButton(dialog, "Cancel").IsFocused);
            Assert.Contains(dialog.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == backup);
            Assert.Contains(dialog.GetVisualDescendants().OfType<TextBlock>(), t => t.Text?.Contains("safety backup", StringComparison.Ordinal) == true);
            dialog.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Assert.True(button.IsFocused);
            Assert.Same(original, list.SelectedItem);
            Assert.Equal("Old draft", name.Text);
            Assert.Equal("Léa", search.Text);
            Assert.Equal([original], new OrchidStore(path).List());

            ChooseMore(window, "Recover");
            dialog = Assert.Single(window.OwnedWindows);
            dialog.UpdateLayout();
            Click(dialog, VisibleButton(dialog, "Replace collection"));
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            while (!window.OwnedWindows.Any() && !button.IsEffectivelyEnabled)
                await Task.Delay(10, timeout.Token);
            var receipt = Assert.Single(window.OwnedWindows);
            receipt.UpdateLayout();
            Assert.Contains("More → Recover", receipt.FindControl<TextBlock>("Prompt")!.Text);
            var safety = Assert.Single(receipt.GetVisualDescendants().OfType<TextBox>());
            Assert.True(safety.IsReadOnly);
            Assert.True(File.Exists(safety.Text));
            Assert.Equal([original], new OrchidStore(safety.Text).List());
            Click(receipt, VisibleButton(receipt, "Close"));
            Assert.True(button.IsFocused);
            Assert.True(string.IsNullOrEmpty(name.Text));
            Assert.True(string.IsNullOrEmpty(search.Text));
            Assert.False(name.CanUndo || search.CanUndo);
            Assert.Null(list.SelectedItem);
            Assert.False(window.FindControl<ScrollViewer>("Profile")!.IsVisible);
            Assert.Equal(recovered, Assert.Single(list.Items));
            Assert.Equal([recovered], new OrchidStore(path).List());
        }, "Léa");

    [Fact]
    public Task RecoverCollectionHandlesPickerCancellationCorruptFilesAndAnEmptyDestination() =>
        WithIsolatedCollection(async (window, path) =>
        {
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            var button = VisibleButton(window, "More");
            var message = window.FindControl<TextBlock>("Message")!;
            string? source = null;
            window.PickRecoveryPath = () => Task.FromResult(source);
            ChooseMore(window, "Recover");
            Assert.Equal("Recovery cancelled.", message.Text);
            source = path + ".bad";
            File.WriteAllText(source, "Not a database");
            await WaitForRecovery();
            Assert.StartsWith("Couldn’t recover", message.Text);
            Assert.Equal(message.Text, ControlAutomationPeer.CreatePeerForElement(button)!.GetHelpText());
            Assert.Empty(new OrchidStore(path).List());
            source = path + ".valid";
            var plant = new OrchidStore(source).Add("Vanda");
            await WaitForRecovery();
            Assert.Equal("Collection recovered.", message.Text);
            Assert.Equal(plant, Assert.Single(window.FindControl<ListBox>("OrchidList")!.Items));

            async Task WaitForRecovery()
            {
                ChooseMore(window, "Recover");
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                while (!button.IsEffectivelyEnabled)
                    await Task.Delay(10, timeout.Token);
            }
        });

    [Fact]
    public Task BackUpCollectionUsesDatedPickerAndReportsCancelFailureAndSuccess() =>
        WithIsolatedCollection(async (window, path) =>
        {
            await WaitForFeedback(window, window.Show);
            window.Width = window.MinWidth;
            window.Height = window.MinHeight;
            window.UpdateLayout();
            var button = VisibleButton(window, "More");
            var message = window.FindControl<TextBlock>("Message")!;
            var list = window.FindControl<ListBox>("OrchidList")!;
            list.SelectedIndex = 0;
            var plant = list.SelectedItem;
            string? destination = null;
            window.PickBackupPath = options =>
            {
                Assert.Equal($"Orchideskit-{DateTime.Today:yyyy-MM-dd}.db", options.SuggestedFileName);
                return Task.FromResult(destination);
            };
            ChooseMore(window, "Back up", keyboard: true);
            Assert.Equal("Backup cancelled.", message.Text);
            destination = Path.Combine(path, "missing.db");
            ChooseMore(window, "Back up");
            await WaitForBackup(button);
            Assert.StartsWith("Couldn’t back up", message.Text);
            Assert.Equal(message.Text, ControlAutomationPeer.CreatePeerForElement(button)!.GetHelpText());
            destination = path + ".copy.db";
            ChooseMore(window, "Back up");
            await WaitForBackup(button);
            Assert.Equal("Backup saved.", message.Text);
            Assert.Same(plant, list.SelectedItem);
            Assert.Equal(new OrchidStore(path).List(), new OrchidStore(destination).List());
        }, "Vanda", "Vanda");

    [Fact]
    public Task BackUpConfirmsTheFinalFileWithCancelFocused() =>
        WithIsolatedCollection(async (window, path) =>
        {
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            var destination = path + ".previous.db";
            var previous = new OrchidStore(destination);
            var plant = previous.Add("Previous");
            window.PickBackupPath = _ => Task.FromResult<string?>(destination);
            var button = VisibleButton(window, "More");
            async Task<Window> Confirm()
            {
                ChooseMore(window, "Back up");
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                while (!button.IsEnabled && !window.OwnedWindows.Any())
                    await Task.Delay(10, timeout.Token);
                var dialog = Assert.Single(window.OwnedWindows);
                dialog.UpdateLayout();
                Assert.True(VisibleButton(dialog, "Cancel").IsFocused);
                Assert.Contains(dialog.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == destination);
                return dialog;
            }
            (await Confirm()).KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            await WaitForBackup(button);
            Assert.Equal(plant, Assert.Single(previous.List()));
            Assert.True(button.IsFocused);
            var dialog = await Confirm();
            Click(dialog, VisibleButton(dialog, "Replace"));
            await WaitForBackup(button);
            Assert.Equal("Backup saved.", window.FindControl<TextBlock>("Message")!.Text);
            Assert.Equal("Vanda", Assert.Single(previous.List()).Name);
        }, "Vanda");

    private static void ChooseMore(Window window, string label, bool keyboard = false)
    {
        var more = VisibleButton(window, "More");
        if (keyboard)
            more.Focus(NavigationMethod.Tab);
        ChooseMenuItem(window, more, label, keyboard);
    }

    private static void ClickProfileAction(Window window, string label)
    {
        if (label is "History" or "Archive orchid" or "Restore orchid")
            Click(window, VisibleButton(window, label));
        else
            ChooseMenuItem(window, VisibleButton(window, "Edit details"), label, keyboard: false);
    }

    private static void ChooseMenuItem(Window window, Button button, string label, bool keyboard)
    {
        if (keyboard)
        {
            Assert.True(button.IsFocused);
            Press(window, PhysicalKey.Space);
        }
        else
            Click(window, button);
        var menu = Assert.IsType<MenuFlyout>(button.Flyout);
        Assert.True(menu.IsOpen);
        var item = Assert.Single(menu.Items.Cast<MenuItem>(), i => Equals(i.Header, label));
        var popup = TopLevel.GetTopLevel(item)!;
        popup.UpdateLayout();
        Assert.True(item.IsEffectivelyEnabled);
        if (keyboard)
        {
            for (var index = 0; index < menu.Items.IndexOf(item); index++)
                Press(popup, PhysicalKey.ArrowDown);
            Assert.True(item.IsFocused);
            Press(popup, PhysicalKey.Enter);
        }
        else
            Click(popup, item);
        Assert.False(menu.IsOpen);
    }

    private static async Task WaitForBackup(Button button)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (!button.IsEnabled)
            await Task.Delay(10, timeout.Token);
    }

    [Theory]
    [InlineData(false, "#F7FAFC", "#1A202C", "#6B46C1")]
    [InlineData(true, "#1A202C", "#F7FAFC", "#C084FC")]
    public Task CollectionAndAddActionUseContrastingThemePairs(bool dark, string canvas, string ink, string accent) =>
        InCollectionWindow(window =>
        {
            window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            var button = VisibleButton(window, "Add orchid");
            var face = Assert.IsType<ContentPresenter>(button.Presenter);

            Assert.Equal(Color.Parse(accent), ColorOf(face.Background));
            Assert.Equal(Color.Parse(canvas), ColorOf(face.Foreground));
            Assert.Equal(Color.Parse(canvas), ColorOf(window.Background));
            Assert.Equal(Color.Parse(ink), ColorOf(window.Foreground));
        });

    [Fact]
    public Task EmptyCollectionStartsInOrchidName() => InCollectionWindow(window =>
    {
        var name = window.FindControl<TextBox>("NameInput")!;
        Assert.True(name.IsEffectivelyVisible && name.IsFocused);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ExistingCollectionStartsInSearchEvenWithOnlyArchivedPlants(bool archived) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plant = store.Add("Vanda");
            if (archived)
                store.Archive(plant.Id, "Sold", null, "");

            await WaitForFeedback(window, window.Show);
            var search = window.FindControl<TextBox>("SearchInput")!;
            var name = window.FindControl<TextBox>("NameInput")!;
            Assert.True(search.IsFocused);
            Assert.False(name.IsEffectivelyVisible);
            window.KeyTextInput("missing");
            window.UpdateLayout();
            Assert.True(window.FindControl<TextBlock>("SearchMessage")!.IsEffectivelyVisible);
            Assert.False(name.IsEffectivelyVisible);
            Click(window, VisibleButton(window, "Add orchid"));
            Assert.True(name.IsEffectivelyVisible && name.IsFocused);
            Assert.Equal("missing", search.Text);
        });

    [Theory]
    [InlineData(720)]
    [InlineData(1280)]
    [InlineData(1645)]
    public Task AddRowFillsTheWidthBetweenItsLabelAndTrailingActions(int width) =>
        WithIsolatedCollection(async (window, _) =>
        {
            window.Width = width;
            await WaitForFeedback(window, window.Show);
            var input = OpenAdd(window);
            Rect Bounds(Control c) => new(c.TranslatePoint(default, window)!.Value, c.Bounds.Size);
            var label = Bounds(window.FindControl<TextBlock>("NameLabel")!);
            var field = Bounds(input);
            var cancel = Bounds(VisibleButton(window, "Cancel"));
            var add = Bounds(VisibleButton(window, "Add orchid"));

            Assert.Equal(Bounds(window.FindControl<TextBlock>("SearchLabel")!).Left, label.Left);
            Assert.Equal(label.Left, window.Bounds.Width - add.Right);
            Assert.InRange(field.Left - label.Right, 8, 12);
            Assert.InRange(cancel.Left - field.Right, 8, 12);
            Assert.InRange(add.Left - cancel.Right, 8, 12);
            foreach (var item in new[] { label, cancel, add })
                Assert.InRange(item.Center.Y - field.Center.Y, -1, 1);
        }, "Vanda");

    [Theory]
    [InlineData(720)]
    [InlineData(1280)]
    public Task HeaderAddOpensOneRowAndCancelReturnsToTheSameSearch(int width) =>
        WithIsolatedCollection(async (window, path) =>
        {
            window.Width = width;
            window.Height = window.MinHeight;
            await WaitForFeedback(window, window.Show);
            window.KeyTextInput("van");
            window.UpdateLayout();
            var list = window.FindControl<ListBox>("OrchidList")!;
            var saved = new OrchidStore(path).List();
            list.SelectedIndex = 0;
            var selected = list.SelectedItem;
            var header = VisibleButton(window, "Add orchid");
            var more = VisibleButton(window, "More");
            Assert.True(header.TranslatePoint(new Point(header.Bounds.Width, 0), more)!.Value.X < 0);
            header.Focus(NavigationMethod.Tab);
            Press(window, PhysicalKey.Enter);

            var name = window.FindControl<TextBox>("NameInput")!;
            var search = window.FindControl<TextBox>("SearchInput")!;
            var add = VisibleButton(window, "Add orchid");
            Assert.NotSame(header, add);
            Assert.True(name.IsFocused);
            Assert.Equal("van", search.Text);
            Assert.True(more.TranslatePoint(new Point(0, more.Bounds.Height), name)!.Value.Y < 0);
            Assert.True(name.TranslatePoint(new Point(0, name.Bounds.Height), search)!.Value.Y < 0);
            Assert.True(name.Bounds.Width > list.Bounds.Width);
            Assert.True(name.TranslatePoint(new Point(name.Bounds.Width, 0), add)!.Value.X < 0);
            window.KeyTextInput("Not saved");
            Press(window, PhysicalKey.Tab);
            Assert.True(VisibleButton(window, "Cancel").IsFocused);
            Press(window, PhysicalKey.Tab);
            Assert.True(add.IsFocused);
            window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.Shift);
            window.KeyReleaseQwerty(PhysicalKey.Tab, RawInputModifiers.Shift);
            Assert.True(VisibleButton(window, "Cancel").IsFocused);
            Press(window, PhysicalKey.Space);

            Assert.False(name.IsEffectivelyVisible);
            Assert.Same(header, VisibleButton(window, "Add orchid"));
            Assert.True(header.IsFocused);
            Assert.Equal("van", search.Text);
            Assert.Same(selected, list.SelectedItem);
            Assert.Equal(saved, new OrchidStore(path).List());
            Assert.True(string.IsNullOrEmpty(OpenAdd(window).Text));
            Assert.False(name.CanUndo);
        }, "Vanda", "Miltonia");

    [Fact]
    public Task ResizingWithALongNameKeepsAddAlignedWithTheHeader() => InCollectionWindow(window =>
    {
        var name = OpenAdd(window);
        var workspace = window.FindControl<Grid>("Workspace")!;
        var more = VisibleButton(window, "More");
        var add = VisibleButton(window, "Add orchid");
        const string draft = "Cattleya José María ‘Étoile de la Méditerranée’";
        workspace.Width = window.MinWidth;
        window.UpdateLayout();
        window.KeyTextInput(draft);
        foreach (var width in new[] { window.MinWidth, window.Width, window.MinWidth })
        {
            workspace.Width = width;
            window.UpdateLayout();
            Assert.Equal(draft, name.Text);
            Assert.True(name.IsFocused);
            Assert.Equal(more.Bounds.Width, add.TranslatePoint(new Point(add.Bounds.Width, 0), more)!.Value.X);
        }
    }, "Vanda");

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
        Assert.DoesNotContain(window.GetVisualDescendants().OfType<TextBlock>(),
            text => text.IsEffectivelyVisible && text.Text == "Select an orchid to see its details.");
        Assert.Equal(message.Text, ControlAutomationPeer.CreatePeerForElement(input)!.GetHelpText());
        Assert.Equal(AutomationLiveSetting.Polite, ControlAutomationPeer.CreatePeerForElement(message)!.GetLiveSetting());
    });

    [Fact]
    public Task AddActionMovesBelowNameWhenLargeTextNeedsMoreRoom() => InCollectionWindow(window =>
    {
        var input = window.FindControl<TextBox>("NameInput")!;
        var add = VisibleButton(window, "Add orchid");
        var workspace = window.FindControl<Grid>("Workspace")!;
        workspace.Width = window.MinWidth;
        workspace.Height = window.MinHeight;
        input.FontSize = add.FontSize = 28;
        window.UpdateLayout();

        Assert.True(add.TranslatePoint(default, input)!.Value.Y >= input.Bounds.Height);
        Assert.True(add.TranslatePoint(new Point(add.Bounds.Width, 0), input)!.Value.X <= input.Bounds.Width);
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

        OpenAdd(window);
        Assert.True(row.IsSelected);
        Assert.NotEqual(outline, face.BorderBrush);
    }, "Vanda", "Vanda");

    [Fact]
    public Task TypingANameFragmentKeepsMatchingIdsInCollectionOrder() => InCollectionWindow(window =>
    {
        var list = window.FindControl<ListBox>("OrchidList")!;
        var plants = list.Items.Cast<Orchid>().ToArray();
        var search = window.FindControl<TextBox>("SearchInput");
        Assert.NotNull(search);
        Assert.Equal("Search by name", ControlAutomationPeer.CreatePeerForElement(search)!.GetName());
        search.Focus();
        window.KeyTextInput("lÉ");
        Assert.Equal([plants[0], plants[2], plants[3]], list.Items.Cast<Orchid>());
        window.KeyTextInput("a");
        Assert.Equal([plants[0], plants[3]], list.Items.Cast<Orchid>());
    }, "Vanda Léa", "Cattléya", "Miltonia", "Vanda Léa");

    [Fact]
    public Task SearchShowsMatchesBesideTheLabelWithoutChangingTheCollectionTotal() => InCollectionWindow(window =>
    {
        var header = window.FindControl<Border>("CurrentSection")!;
        var total = Assert.Single(header.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "128");
        var search = window.FindControl<TextBox>("SearchInput")!;
        var label = window.FindControl<TextBlock>("SearchLabel")!;
        search.Text = "Vanda Blue";
        window.UpdateLayout();
        Assert.Equal("128", total.Text);
        var matches = Assert.Single(window.GetVisualDescendants().OfType<TextBlock>(),
            t => t.IsEffectivelyVisible && t.Text == "2 matches");
        var position = matches.TranslatePoint(default, label)!.Value;
        Assert.True(position.X >= label.Bounds.Width && position.Y < label.Bounds.Height);
        Assert.Equal(AutomationLiveSetting.Polite, ControlAutomationPeer.CreatePeerForElement(matches)!.GetLiveSetting());

        search.Text = "Sunset";
        Assert.Equal("1 match", matches.Text);
        search.Text = "missing";
        Assert.Equal("0 matches", matches.Text);
        Assert.Equal("128", total.Text);
        Assert.True(window.FindControl<TextBlock>("SearchMessage")!.IsEffectivelyVisible);
        search.Clear();
        Assert.False(matches.IsEffectivelyVisible);
        Assert.Equal("128", total.Text);
    }, [.. Enumerable.Repeat("Cattleya", 125), "Vanda Blue", "Vanda Sunset", "Vanda Blue"]);

    [Fact]
    public Task InlineClearIsReachableByTabOnlyWithSearchText() => InCollectionWindow(window =>
    {
        var search = window.FindControl<TextBox>("SearchInput")!;
        var list = window.FindControl<ListBox>("OrchidList")!;
        var plants = list.Items.Cast<Orchid>().ToArray();
        search.Focus();
        Assert.Empty(VisibleClearButtons(window));
        var magnifier = window.FindControl<IconPath>("Magnifier");
        Assert.NotNull(magnifier);
        Assert.True(magnifier.IsEffectivelyVisible);
        Assert.False(magnifier.IsHitTestVisible);
        Assert.Equal(AccessibilityView.Raw, AutomationProperties.GetAccessibilityView(magnifier));
        var text = Assert.Single(search.GetVisualDescendants().OfType<TextPresenter>());
        Assert.True(magnifier.TranslatePoint(new Point(magnifier.Bounds.Width, 0), text)!.Value.X <= 0);

        window.KeyTextInput("blue");
        window.UpdateLayout();
        var clear = Assert.Single(VisibleClearButtons(window));
        Assert.True(text.TranslatePoint(new Point(text.Bounds.Width, 0), clear)!.Value.X <= 0);
        var cross = Assert.Single(clear.GetVisualDescendants().OfType<IconPath>());
        var center = cross.TranslatePoint(new Point(cross.Bounds.Width / 2, cross.Bounds.Height / 2), clear)!.Value;
        Assert.Equal(clear.Bounds.Width / 2, center.X, 1);
        Assert.Equal(clear.Bounds.Height / 2, center.Y, 1);
        Press(window, PhysicalKey.Tab);
        Assert.True(clear.IsFocused);
        Press(window, PhysicalKey.Space);
        Assert.True(search.IsFocused);
        Assert.False(clear.IsEffectivelyVisible);
        Assert.Equal(plants, list.Items.Cast<Orchid>());
        Press(window, PhysicalKey.Tab);
        Assert.True(list.IsKeyboardFocusWithin);
    }, "Vanda Blue", "Miltonia");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ClearingAMissRestoresTheListWithoutChangingStoredPlants(bool dark) =>
        WithIsolatedCollection(async (window, path) =>
        {
            window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            window.Width = window.MinWidth;
            window.Height = window.MinHeight;
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            var saved = new OrchidStore(path).List();
            var list = window.FindControl<ListBox>("OrchidList")!;
            var search = window.FindControl<TextBox>("SearchInput")!;
            var prompt = Assert.Single(window.GetVisualDescendants().OfType<TextBlock>(),
                text => text.IsEffectivelyVisible && text.Text == "Select an orchid to see its details.");
            list.SelectedIndex = 0;
            window.UpdateLayout();
            Assert.True(window.FindControl<Button>("ArchiveAction")!.IsEffectivelyVisible);
            search.Text = "Cattleya";
            window.UpdateLayout();
            Assert.Empty(list.Items);
            Assert.False(window.FindControl<ScrollViewer>("Profile")!.IsEffectivelyVisible);
            Assert.False(window.FindControl<Button>("ArchiveAction")!.IsEffectivelyVisible);
            Assert.False(prompt.IsEffectivelyVisible);
            const string hint = "No orchids match this search.";
            var message = Assert.Single(window.GetVisualDescendants().OfType<TextBlock>(),
                text => text.IsEffectivelyVisible && text.Text == hint);
            Assert.Equal(hint, ControlAutomationPeer.CreatePeerForElement(search)!.GetHelpText());
            Assert.Equal(AutomationLiveSetting.Polite, ControlAutomationPeer.CreatePeerForElement(message)!.GetLiveSetting());
            Assert.False(window.FindControl<TextBlock>("Message")!.IsEffectivelyVisible);

            var clear = Assert.Single(VisibleClearButtons(window));
            Assert.Equal("Clear search", ControlAutomationPeer.CreatePeerForElement(clear)!.GetName());
            Assert.Equal(FontWeight.Bold, message.FontWeight);
            AssertReadable(ColorOf(message.Foreground), ColorOf(window.Background));

            search.FontSize = clear.FontSize = message.FontSize = 24;
            Application.Current!.Resources["CaptionSize"] = 17d;
            window.UpdateLayout();
            var label = window.FindControl<TextBlock>("SearchLabel")!;
            var matches = window.FindControl<TextBlock>("MatchCount")!;
            foreach (var caption in new[] { label, matches })
            {
                Assert.True(caption.Bounds.Width >= caption.TextLayout.Width);
                Assert.True(caption.Bounds.Height >= caption.TextLayout.Height);
            }
            var position = clear.TranslatePoint(default, search)!.Value;
            Assert.InRange(position.X, search.Bounds.Width / 2, search.Bounds.Width - clear.Bounds.Width);
            Assert.InRange(position.Y, 0, search.Bounds.Height - clear.Bounds.Height);
            Assert.InRange(message.TranslatePoint(default, window)!.Value.Y, 0, window.Bounds.Height - message.Bounds.Height);
            Click(window, clear);
            Assert.True(search.IsFocused);
            Assert.True(string.IsNullOrEmpty(search.Text));
            Assert.False(message.IsEffectivelyVisible);
            Assert.True(prompt.IsEffectivelyVisible);
            Assert.Equal(saved, list.Items.Cast<Orchid>());
            Assert.Equal(saved, new OrchidStore(path).List());
        }, "Vanda", "Miltonia", "Vanda");

    [Fact]
    public Task EnterInSearchDoesNotSubmitTheAddDraft() => InCollectionWindow(window =>
    {
        var name = OpenAdd(window);
        name.Text = "Draft";
        Press(window, PhysicalKey.Tab);
        Assert.True(VisibleButton(window, "Cancel").IsFocused);
        Press(window, PhysicalKey.Tab);
        Assert.True(VisibleButton(window, "Add orchid").IsFocused);
        Press(window, PhysicalKey.Tab);
        var search = window.FindControl<TextBox>("SearchInput")!;
        Assert.True(search.IsFocused);
        window.KeyTextInput("Van");
        Press(window, PhysicalKey.Enter);
        Assert.True(name.IsEffectivelyEnabled);
        Assert.Equal("Draft", name.Text);
        Assert.True(search.IsFocused);
    }, "Vanda");

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public Task EscapeInAddRowDiscardsOnlyTheUnfinishedName(int tabs) => InCollectionWindow(window =>
    {
        var search = window.FindControl<TextBox>("SearchInput")!;
        var list = window.FindControl<ListBox>("OrchidList")!;
        window.KeyTextInput("van");
        list.SelectedIndex = 1;
        var selected = Assert.IsType<Orchid>(list.SelectedItem);
        var name = OpenAdd(window);
        window.KeyTextInput("Unfinished Léa");
        for (var i = 0; i < tabs; i++)
            Press(window, PhysicalKey.Tab);

        Press(window, PhysicalKey.Escape);

        Assert.False(name.IsEffectivelyVisible);
        Assert.True(VisibleButton(window, "Add orchid").IsFocused);
        Assert.Equal("van", search.Text);
        Assert.Same(selected, list.SelectedItem);
        Assert.True(string.IsNullOrEmpty(OpenAdd(window).Text));
        Assert.False(name.CanUndo);
    }, "Vanda", "Miltonia", "Vanda");

    [Fact]
    public Task EscapeInSearchClearsOnlyTheFilter() => InCollectionWindow(window =>
    {
        var name = OpenAdd(window);
        var search = window.FindControl<TextBox>("SearchInput")!;
        var list = window.FindControl<ListBox>("OrchidList")!;
        var plants = list.Items.Cast<Orchid>().ToArray();
        name.Text = "Draft";
        search.Focus();
        window.KeyTextInput("missing");
        Assert.Empty(list.Items);

        Press(window, PhysicalKey.Escape);
        Assert.True(string.IsNullOrEmpty(search.Text));
        Assert.Equal(plants, list.Items.Cast<Orchid>());
        Assert.True(search.IsFocused);
        list.SelectedIndex = 1;
        Press(window, PhysicalKey.Escape);
        Assert.Equal(plants[1], list.SelectedItem);
        Assert.Equal("Draft", name.Text);
        Assert.True(search.IsFocused);
    }, "Vanda", "Miltonia");

    [Fact]
    public Task CheckingAnArchivedDuplicateRestoresTheUnfinishedNameOnReturn() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var archived = store.Add("Vanda Blue");
            store.Archive(archived.Id, "Sold", null, "");
            window.Width = window.MinWidth;
            window.Height = window.MinHeight;
            await WaitForFeedback(window, window.Show);
            var name = OpenAdd(window);
            var cancel = VisibleButton(window, "Cancel");
            name.FontSize = cancel.FontSize = VisibleButton(window, "Add orchid").FontSize = 20;
            window.UpdateLayout();
            const string draft = "Vanda Blue ‘Léa’";
            window.KeyTextInput(draft);

            Click(window, VisibleButton(window, "Archive"));
            Assert.False(name.IsEffectivelyVisible);
            Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(),
                b => b.IsEffectivelyVisible && Equals(b.Content, "Add orchid"));
            window.KeyTextInput("blue");
            window.UpdateLayout();
            var list = window.FindControl<ListBox>("OrchidList")!;
            Click(window, list.ContainerFromIndex(0)!);
            Assert.Contains($"#{archived.Id}", ProfileText(window));

            Click(window, VisibleButton(window, "My orchids"));
            Assert.True(name.IsEffectivelyVisible);
            Assert.Equal(draft, name.Text);
            Assert.True(window.FindControl<TextBox>("SearchInput")!.IsFocused);
            Assert.True(cancel.TranslatePoint(new Point(cancel.Bounds.Width, 0), window)!.Value.X <= window.Width);
            Assert.Equal(store.List(), list.Items.Cast<Orchid>());
        }, "Vanda Blue");

    [Fact]
    public Task AccessibleListFollowsSearchResultsAndFocus() => InCollectionWindow(window =>
    {
        var list = window.FindControl<ListBox>("OrchidList")!;
        var collection = ControlAutomationPeer.CreatePeerForElement(list)!;
        // AT-SPI keeps its last snapshot until the list announces new children.
        var rows = ReadRows();
        collection.ChildrenChanged += (_, _) => rows = ReadRows();
        var plants = list.Items.Cast<Orchid>().ToArray();
        AssertRows(plants);
        var search = window.FindControl<TextBox>("SearchInput")!;
        search.Focus();
        window.KeyTextInput("blue");
        window.UpdateLayout();
        AssertRows([plants[0], plants[2]]);
        Click(window, list.ContainerFromIndex(1)!);
        var focused = Assert.Single(rows, peer => peer.HasKeyboardFocus());
        Assert.Equal($"Vanda Blue, ID {plants[2].Id}", focused.GetName());
        search.Focus();
        Press(window, PhysicalKey.Escape);
        AssertRows(plants);

        AutomationPeer[] ReadRows() => Descendants(collection)
            .Where(p => p.GetAutomationControlType() == AutomationControlType.ListItem).ToArray();
        void AssertRows(Orchid[] expected) => Assert.Equal(expected.Select(p => $"{p.Name}, ID {p.Id}"),
            rows.Select(p => p.GetName()));
    }, "Vanda Blue", "Miltonia", "Vanda Blue");

    [Fact]
    public Task BackFromProfileKeepsSearchAndTheSameDuplicateFocused() => InCollectionWindow(window =>
    {
        var list = window.FindControl<ListBox>("OrchidList")!;
        var plants = list.Items.Cast<Orchid>().ToArray();
        var search = window.FindControl<TextBox>("SearchInput")!;
        search.Text = "and";
        window.UpdateLayout();
        Click(window, list.ContainerFromIndex(1)!);
        Press(window, PhysicalKey.Enter);
        AssertProfile(window, plants[2]);
        Press(window, PhysicalKey.Enter);
        Assert.Equal("and", search.Text);
        Assert.Equal([plants[0], plants[2]], list.Items.Cast<Orchid>());
        Assert.Equal(plants[2], list.SelectedItem);
        Assert.True(list.ContainerFromItem(plants[2])!.IsFocused);
    }, "Vanda", "Miltonia", "Vanda");

    [Fact]
    public Task BlankAddLeavesTheFilteredCollectionIntact() => WithIsolatedCollection(async (window, path) =>
    {
        await WaitForFeedback(window, window.Show);
        var saved = new OrchidStore(path).List();
        var search = window.FindControl<TextBox>("SearchInput")!;
        search.Text = "mil";
        var input = OpenAdd(window);
        input.Text = "   ";
        await WaitForAdd(input, () => Press(window, PhysicalKey.Enter));

        Assert.Equal("Enter an orchid name.", ControlAutomationPeer.CreatePeerForElement(input)!.GetHelpText());
        Assert.True(input.IsFocused);
        Assert.Equal("mil", search.Text);
        Assert.Equal(saved[0], Assert.Single(window.FindControl<ListBox>("OrchidList")!.Items));
        Assert.Equal(saved, new OrchidStore(path).List());
    }, "Vanda", "Miltonia");

    [Fact]
    public Task RepeatedAddsConfirmEachSavedNameAndIdInTheSameRow() =>
        WithIsolatedCollection(async (window, path) =>
        {
            await WaitForFeedback(window, window.Show);
            var search = window.FindControl<TextBox>("SearchInput")!;
            var list = window.FindControl<ListBox>("OrchidList")!;
            var message = window.FindControl<TextBlock>("Message")!;
            search.Text = "van";
            var input = OpenAdd(window);
            const string name = "Vanda Léa";
            window.KeyTextInput($"  {name}  ");
            await WaitForAdd(input, () => Press(window, PhysicalKey.Enter));
            CheckSave(2);
            Assert.Equal("van", search.Text);
            Assert.Equal("1 match", window.FindControl<TextBlock>("MatchCount")!.Text);

            search.Text = "mil";
            window.KeyTextInput(name);
            await WaitForAdd(input, () => Click(window, VisibleButton(window, "Add orchid")));
            CheckSave(3);
            Assert.True(string.IsNullOrEmpty(search.Text));

            void CheckSave(int total)
            {
                window.UpdateLayout();
                var saved = new OrchidStore(path).List();
                Assert.Equal(total, saved.Count);
                Assert.Equal(name, saved[0].Name);
                Assert.Equal($"Added {name} #{saved[0].Id}.", message.Text);
                Assert.True(message.IsEffectivelyVisible);
                Assert.Equal(message.Text, ControlAutomationPeer.CreatePeerForElement(input)!.GetHelpText());
                Assert.Equal($"{total}", window.FindControl<TextBlock>("CollectionTotal")!.Text);
                Assert.Equal(saved.Where(p => p.MatchesName(search.Text ?? "")), list.Items.Cast<Orchid>());
                Assert.True(string.IsNullOrEmpty(input.Text));
                Assert.True(input.IsFocused);
            }
        }, "Miltonia");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ClosingAfterTwoAddsOffersDoneUnlessThereIsAnotherDraft(bool draft) =>
        WithIsolatedCollection(async (window, path) =>
        {
            window.Width = window.MinWidth;
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            var input = window.FindControl<TextBox>("NameInput")!;
            var add = VisibleButton(window, "Add orchid");
            var position = add.TranslatePoint(default, window);
            string[] names = ["Vanda", "Miltonia"];
            foreach (var name in names)
            {
                window.KeyTextInput(name);
                Assert.Equal("Cancel", ControlAutomationPeer.CreatePeerForElement(VisibleButton(window, "Cancel"))!.GetName());
                await WaitForAdd(input, () => Press(window, PhysicalKey.Enter));
                window.UpdateLayout();
                var done = VisibleButton(window, "Done");
                Assert.Equal("Done", ControlAutomationPeer.CreatePeerForElement(done)!.GetName());
                Assert.DoesNotContain(done.GetVisualDescendants().OfType<Control>(),
                    child => ControlAutomationPeer.CreatePeerForElement(child)?.GetName() == "Cancel");
                Assert.Equal(position, add.TranslatePoint(default, window));
            }

            window.KeyTextInput("Unsaved");
            if (draft)
                Click(window, VisibleButton(window, "Cancel"));
            else
            {
                input.SelectAll();
                Press(window, PhysicalKey.Backspace);
                Press(window, PhysicalKey.Tab);
                Assert.True(VisibleButton(window, "Done").IsFocused);
                Press(window, PhysicalKey.Space);
            }

            Assert.False(input.IsEffectivelyVisible);
            Assert.True(VisibleButton(window, "Add orchid").IsFocused);
            Assert.Equal(names.Reverse(), new OrchidStore(path).List().Select(p => p.Name));
            Assert.True(string.IsNullOrEmpty(OpenAdd(window).Text));
            Assert.True(VisibleButton(window, "Cancel").IsEffectivelyEnabled);
        });

    [Fact]
    public Task LargerAddFeedbackLeavesTheNewRowInView() =>
        WithIsolatedCollection(async (window, _) =>
        {
            window.Width = window.MinWidth;
            window.Height = window.MinHeight;
            await WaitForFeedback(window, window.Show);
            var input = OpenAdd(window);
            var list = window.FindControl<ListBox>("OrchidList")!;
            var message = window.FindControl<TextBlock>("Message")!;
            var add = VisibleButton(window, "Add orchid");
            var close = VisibleButton(window, "Cancel");
            input.FontSize = message.FontSize = add.FontSize = close.FontSize = 20;
            window.UpdateLayout();
            list.ScrollIntoView(list.ItemCount - 1);
            window.UpdateLayout();
            window.KeyTextInput("Cattleya José María ‘Étoile de la Méditerranée’");
            await WaitForAdd(input, () => Press(window, PhysicalKey.Enter));
            window.UpdateLayout();

            Assert.True(message.Bounds.Height > message.FontSize * 2);
            Assert.True(close.TranslatePoint(new Point(close.Bounds.Width, 0), window)!.Value.X <= window.Width);
            var first = list.ContainerFromIndex(0)!;
            Assert.InRange(first.TranslatePoint(default, list)!.Value.Y, 0, list.Bounds.Height - first.Bounds.Height);
        }, [.. Enumerable.Repeat("Vanda", 128)]);

    [Fact]
    public Task AddingAHiddenDuplicateRevealsItsNewIdAboveScrolledResults() =>
        WithIsolatedCollection(async (window, path) =>
        {
            window.Width = window.MinWidth;
            window.Height = window.MinHeight;
            await WaitForFeedback(window, window.Show);
            var before = new OrchidStore(path).List();
            var search = window.FindControl<TextBox>("SearchInput")!;
            var list = window.FindControl<ListBox>("OrchidList")!;
            search.Text = "mil";
            window.UpdateLayout();
            list.ScrollIntoView(list.ItemCount - 1);
            window.UpdateLayout();
            Assert.True(list.ContainerFromIndex(0)!.TranslatePoint(default, list)!.Value.Y < 0);

            var input = OpenAdd(window);
            input.Text = "Vanda Blue";
            await WaitForAdd(input, () => Click(window, VisibleButton(window, "Add orchid")));
            window.UpdateLayout();

            var saved = new OrchidStore(path).List();
            Assert.Equal(before, saved.Skip(1));
            Assert.Equal(before[^1].Name, saved[0].Name);
            Assert.NotEqual(before[^1].Id, saved[0].Id);
            Assert.Equal(saved, list.Items.Cast<Orchid>());
            var first = list.ContainerFromIndex(0)!;
            Assert.InRange(first.TranslatePoint(default, list)!.Value.Y, 0, list.Bounds.Height - first.Bounds.Height);
            Assert.True(string.IsNullOrEmpty(search.Text));
            Assert.True(input.IsFocused);
        }, ["Vanda Blue", .. Enumerable.Repeat("Miltonia", 20)]);

    [Theory]
    [InlineData("Vanda Blue", true)]
    [InlineData("Cattleya", false)]
    public Task AddRevealsTheNewPlantAndKeepsSearchWhenItMatches(string name, bool matches) =>
        WithIsolatedCollection(async (window, path) =>
        {
            await WaitForFeedback(window, window.Show);
            var search = window.FindControl<TextBox>("SearchInput")!;
            search.Text = "van";
            var input = OpenAdd(window);
            input.Text = name;
            await WaitForAdd(input, () => Press(window, PhysicalKey.Enter));

            var saved = new OrchidStore(path).List();
            var list = window.FindControl<ListBox>("OrchidList")!;
            Assert.Equal(name, saved[0].Name);
            Assert.Equal(matches ? new[] { saved[0], saved[2] } : saved, list.Items.Cast<Orchid>());
            Assert.Equal(matches ? "van" : "", search.Text);
            Assert.True(input.IsFocused);
        }, "Vanda", "Miltonia");

    [Theory]
    [InlineData(false, "Vanda Blue", true)]
    [InlineData(true, "Vanda Blue", true)]
    [InlineData(false, "Miltonia", false)]
    [InlineData(true, "Miltonia", false)]
    public Task RenameRechecksTheSearchWhenReturningToResults(bool fromProfile, string name, bool matches) =>
        WithIsolatedCollection(async (window, path) =>
        {
            await WaitForFeedback(window, window.Show);
            var saved = new OrchidStore(path).List();
            var renamed = saved[2] with { Name = name };
            var search = window.FindControl<TextBox>("SearchInput")!;
            var list = window.FindControl<ListBox>("OrchidList")!;
            search.Text = "and";
            window.UpdateLayout();
            Click(window, list.ContainerFromIndex(1)!);
            if (fromProfile)
                Press(window, PhysicalKey.Enter);
            ClickProfileAction(window, "Rename");
            var editor = Assert.Single(window.OwnedWindows);
            editor.UpdateLayout();
            Assert.Single(editor.GetVisualDescendants().OfType<TextBox>()).Text = name;
            await SubmitEditor(editor);
            window.UpdateLayout();
            if (fromProfile)
            {
                AssertProfile(window, renamed);
                ReturnToResults(window);
            }

            Assert.Equal("and", search.Text);
            Assert.Equal(matches ? [saved[0], renamed] : new[] { saved[0] }, list.Items.Cast<Orchid>());
            if (matches)
            {
                Assert.Equal(renamed, list.SelectedItem);
                Assert.True(list.ContainerFromItem(renamed)!.IsFocused);
            }
            else
            {
                Assert.Null(list.SelectedItem);
                Assert.True(search.IsFocused);
            }
            search.Clear();
            Assert.Equal([saved[0], saved[1], renamed], list.Items.Cast<Orchid>());
        }, "Vanda", "Cattleya", "Vanda");

    [Fact]
    public Task FirstLaunchKeepsTheWindowInsideTheWorkArea() =>
        WithIsolatedCollection(async (window, _) =>
        {
            var screen = Assert.Single(window.Screens.All);
            var area = screen.WorkingArea;
            var size = PixelSize.FromSize(new Size(window.Width, window.Height), screen.Scaling);
            // Simulate Windows cascading the next window past the taskbar.
            window.Position = new PixelPoint(area.Right - size.Width + 12, area.Bottom - size.Height + 143);
            Assert.False(area.Contains(new PixelRect(window.Position, size)));

            await WaitForFeedback(window, window.Show);
            var frame = PixelSize.FromSize(window.FrameSize ?? window.ClientSize, window.RenderScaling);
            Assert.Equal(new Size(1280, 800), window.ClientSize);
            Assert.True(area.Contains(new PixelRect(window.Position, frame)),
                $"Window at {window.Position} with size {frame} exceeds work area {area}.");
        });

    [Theory]
    [InlineData(0, 0, 1920, 1080, 1.5, 0, 0, 1264, 672)]
    [InlineData(-1600, 32, 1600, 1000, 1, -1600, 32, 1400, 900)]
    public void ReopeningFitsTheAvailableDisplayAfterScalingOrDisconnection(
        int x, int y, int width, int height, double scale, int left, int top, int expectedWidth, int expectedHeight)
    {
        var saved = new WindowPlacement(-3500, -100, 1400, 900, true, .4);
        var area = new PixelRect(x, y, width, height);
        var fitted = saved.Fit(area, scale, new Size(720, 600));
        Assert.Equal(saved with { X = left, Y = top, Width = expectedWidth, Height = expectedHeight }, fitted);
        var farCorner = (saved with { X = int.MaxValue, Y = int.MaxValue }).Fit(area, scale, new Size(720, 600));
        Assert.InRange(farCorner.X, x, area.Right - (int)(expectedWidth * scale));
        Assert.InRange(farCorner.Y, y, area.Bottom - (int)(expectedHeight * scale));
    }

    [Fact]
    public Task WindowPreferencesCannotReplaceACollectionBackup() =>
        WithIsolatedCollection(async (_, path) =>
        {
            var directory = Path.GetDirectoryName(path)!;
            var placement = new WindowPlacement(20, 20, 960, 650, false, .33);
            await Task.Run(() => App.SavePlacement(placement));
            var preferences = Assert.Single(Directory.GetFiles(directory, "*.json"));
            var store = new OrchidStore(path);
            Assert.Throws<IOException>(() => store.Backup(preferences, overwrite: true));
            Assert.Equal(placement, await Task.Run(App.LoadPlacement));
        }, "Vanda");

    [Fact]
    public Task MaximizedWindowReopensWithItsLastNormalBounds() =>
        WithIsolatedCollection(async (window, _) =>
        {
            window.Width = 975;
            window.Height = 665;
            await WaitForFeedback(window, window.Show);
            window.Position = new PixelPoint(34, 20);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            var normal = window.Position;
            window.WindowState = WindowState.Maximized;
            window.Position = new PixelPoint(0, 0);
            window.Close();
            var saved = Assert.IsType<WindowPlacement>(window.PlacementOnClose);
            Assert.True(saved.Maximized);
            Assert.Equal(normal, new PixelPoint(saved.X, saved.Y));
            Assert.Equal(new Size(975, 665), new Size(saved.Width, saved.Height));
            var reopened = new MainWindow(saved);
            try
            {
                await WaitForFeedback(reopened, reopened.Show);
                Assert.Equal(WindowState.Maximized, reopened.WindowState);
                reopened.WindowState = WindowState.Normal;
                Assert.Equal(new Size(975, 665), reopened.ClientSize);
            }
            finally
            {
                reopened.Close();
            }
        });

    [Fact]
    public Task ReopeningRestoresWindowAndListWithoutSavingTheDraft() =>
        WithIsolatedCollection(async (window, _) =>
        {
            window.Width = 960;
            window.Height = 650;
            await WaitForFeedback(window, window.Show);
            window.Position = new PixelPoint(42, 30);
            Assert.Equal(new PixelPoint(42, 30), window.Position);
            window.UpdateLayout();
            window.FindControl<TextBox>("NameInput")!.Text = "Draft";
            window.FindControl<Thumb>("Divider")!.Focus(NavigationMethod.Tab);
            Press(window, PhysicalKey.End);
            var width = window.FindControl<ListBox>("OrchidList")!.Bounds.Width;
            var position = window.Position;
            window.Close();
            await Task.Run(() => App.SavePlacement(window.PlacementOnClose));
            var saved = await Task.Run(App.LoadPlacement);
            var reopened = new MainWindow(saved);
            try
            {
                await WaitForFeedback(reopened, reopened.Show);
                reopened.UpdateLayout();
                Assert.Equal(new Size(960, 650), reopened.ClientSize);
                Assert.Equal(position, reopened.Position);
                Assert.Equal(width, reopened.FindControl<ListBox>("OrchidList")!.Bounds.Width);
                Assert.True(string.IsNullOrEmpty(reopened.FindControl<TextBox>("NameInput")!.Text));
            }
            finally
            {
                reopened.Close();
            }
        });

    [Fact]
    public Task DividerAdjustsByKeyboardAndDragAndRecoversItsPreferredSplit() => InCollectionWindow(window =>
    {
        var workspace = window.FindControl<Grid>("Workspace")!;
        var list = window.FindControl<ListBox>("OrchidList")!;
        var input = OpenAdd(window);
        input.Text = "Draft";
        Click(window, list.ContainerFromIndex(0)!);
        var initial = list.Bounds.Width;
        Press(window, PhysicalKey.Tab);
        var divider = Assert.IsAssignableFrom<Control>(window.FocusManager!.GetFocusedElement());
        Assert.Equal("Resize orchid list", ControlAutomationPeer.CreatePeerForElement(divider)!.GetName());
        Press(window, PhysicalKey.ArrowRight);
        Assert.Equal(initial + 16, list.Bounds.Width);
        Press(window, PhysicalKey.ArrowLeft);
        Assert.Equal(initial, list.Bounds.Width);
        Press(window, PhysicalKey.Home);
        Assert.True(list.Bounds.Width < initial);
        Press(window, PhysicalKey.End);
        Assert.True(list.Bounds.Width > initial);
        Assert.True(divider.IsFocused);
        var start = divider.TranslatePoint(new Point(divider.Bounds.Width / 2, 60), window)!.Value;
        var end = start.WithX(start.X - 80);
        var widest = list.Bounds.Width;
        window.MouseDown(start, MouseButton.Left);
        window.MouseMove(end, RawInputModifiers.LeftMouseButton);
        window.MouseUp(end, MouseButton.Left);
        window.UpdateLayout();
        Assert.Equal(widest - 80, list.Bounds.Width);
        workspace.Width = 720;
        window.UpdateLayout();
        Assert.InRange(list.Bounds.Width, 210, 300);
        Assert.True(window.FindControl<ScrollViewer>("Profile")!.Bounds.Width >= 350);
        workspace.Width = 1280;
        window.UpdateLayout();
        Assert.Equal(widest - 80, list.Bounds.Width);
        Assert.Equal("Draft", input.Text);
        Assert.Equal(0, list.SelectedIndex);
    }, "Vanda Blue");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task DividerLeavesBothPanesUsableAtMinimumSizeWithLargerText(bool dark) =>
        WithIsolatedCollection(async (window, _) =>
        {
            window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            window.Width = window.MinWidth;
            window.Height = window.MinHeight;
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            var list = window.FindControl<ListBox>("OrchidList")!;
            var row = list.ContainerFromIndex(0)!;
            Click(window, row);
            foreach (var control in window.GetVisualDescendants().OfType<TemplatedControl>())
                if (control is Button or TextBox or ListBoxItem)
                    control.FontSize = 18;
            var divider = window.FindControl<Thumb>("Divider")!;
            divider.Focus(NavigationMethod.Tab);
            string[] actions = ["Add orchid", "Archive", "More", "Edit details", "History", "Archive orchid"];
            foreach (var key in new[] { PhysicalKey.Home, PhysicalKey.End })
            {
                Press(window, key);
                Assert.True(divider.IsFocused);
                Assert.True(list.Bounds.Height >= row.Bounds.Height);
                Assert.True(window.FindControl<ScrollViewer>("Profile")!.Bounds.Height >= 120);
                foreach (var label in actions)
                {
                    var action = VisibleButton(window, label);
                    var end = action.TranslatePoint(new Point(action.Bounds.Width, action.Bounds.Height), window)!.Value;
                    Assert.True(end.X <= 720 && end.Y <= 600, $"{label} ends at {end}.");
                }
            }
        }, "Vanda Blue", "Vanda Blue");

    [Fact]
    public Task DividerReportsWidthAndLimitsToAssistiveTechnology() => InCollectionWindow(window =>
    {
        var divider = window.FindControl<Thumb>("Divider")!;
        var peer = ControlAutomationPeer.CreatePeerForElement(divider)!;
        divider.Focus(NavigationMethod.Tab);
        Assert.Contains("Left and Right", peer.GetHelpText());
        Press(window, PhysicalKey.Home);
        Assert.Contains("240", peer.GetHelpText());
        Assert.Contains("minimum", peer.GetHelpText());
        Press(window, PhysicalKey.ArrowRight);
        Assert.Contains("256", peer.GetHelpText());
        Press(window, PhysicalKey.End);
        Assert.Contains("520", peer.GetHelpText());
        Assert.Contains("maximum", peer.GetHelpText());
    });

    [Fact]
    public Task ScrollingKeepsTheFocusedRowAndDividerClearOfTheThumb() => InCollectionWindow(window =>
    {
        var list = window.FindControl<ListBox>("OrchidList")!;
        var divider = window.FindControl<Thumb>("Divider")!;
        var (bar, thumb) = ListScrollbar(list);
        var row = list.ContainerFromIndex(4)!;
        Click(window, row);
        var rowSize = row.Bounds.Size;
        var grip = divider.TranslatePoint(new Point(0, divider.Bounds.Height / 2), window)!.Value;
        var center = row.TranslatePoint(new Point(rowSize.Width / 2, rowSize.Height / 2), window)!.Value;
        window.MouseWheel(center, new Vector(0, -1));
        window.UpdateLayout();
        Assert.True(bar.Value > 0);
        Assert.True(row.IsFocused);
        var start = thumb.TranslatePoint(new Point(thumb.Bounds.Width / 2, thumb.Bounds.Height / 2), window)!.Value;
        window.MouseMove(start);
        window.UpdateLayout();
        Assert.True(thumb.IsPointerOver);
        var barLeft = bar.TranslatePoint(default, row)!.Value.X;
        Assert.True(row.Bounds.Width <= barLeft, $"Focused row ends at {row.Bounds.Width}, scrollbar starts at {barLeft}.");
        Assert.True(bar.TranslatePoint(new Point(bar.Bounds.Width, 0), window)!.Value.X <= grip.X);
        Assert.Equal(rowSize, row.Bounds.Size);

        Assert.True(start.Y < grip.Y);
        var end = start.WithY(grip.Y + 60);
        window.MouseDown(start, MouseButton.Left);
        window.MouseMove(end, RawInputModifiers.LeftMouseButton);
        window.MouseUp(end, MouseButton.Left);
        window.UpdateLayout();
        Assert.True(thumb.TranslatePoint(default, window)!.Value.Y > grip.Y);
        Assert.Equal(grip.X, divider.TranslatePoint(default, window)!.Value.X);
        Assert.Equal(rowSize, row.Bounds.Size);
        Assert.True(row.IsFocused);
    }, Enumerable.Repeat("Cattleya José María ‘Étoile de la Méditerranée’", 128).ToArray());

    [Fact]
    public Task EndRevealsTheWholeRowWhenSelectionWrapsItsName() => InCollectionWindow(window =>
    {
        var list = window.FindControl<ListBox>("OrchidList")!;
        // Headless fonts have identical regular and semibold metrics. Enlarge the selected
        // name to reproduce the extra line seen at 720×600 on a 1.5× display.
        list.Styles.Add(new Style(s => s.OfType<ListBoxItem>().Class(":selected"))
        {
            Setters = { new Setter(TemplatedControl.FontSizeProperty, 18d) }
        });
        list.ContainerFromIndex(0)!.Focus(NavigationMethod.Tab);
        window.UpdateLayout();
        var last = list.ContainerFromIndex(list.ItemCount - 1)!;
        var height = last.Bounds.Height;
        Press(window, PhysicalKey.End);
        Assert.True(last.IsFocused);
        Assert.True(last.Bounds.Height > height, $"Row height {height} → {last.Bounds.Height}.");
        var bottom = last.TranslatePoint(new Point(0, last.Bounds.Height), list)!.Value.Y;
        Assert.True(bottom <= list.Bounds.Height, $"Row ends at {bottom}, list ends at {list.Bounds.Height}.");
    }, ["Vanda tricolor", .. Enumerable.Repeat("Vanda Blue", 30)]);

    [Fact]
    public Task ResizingRespectsScrollingAwayFromTheFocusedRow() => InCollectionWindow(window =>
    {
        var workspace = window.FindControl<Grid>("Workspace")!;
        var list = window.FindControl<ListBox>("OrchidList")!;
        var scroll = Assert.Single(list.GetVisualDescendants().OfType<ScrollViewer>());
        var row = list.ContainerFromIndex(0)!;
        Click(window, row);
        var height = row.Bounds.Height;
        scroll.Offset = new Vector(0, 320);
        window.UpdateLayout();
        Assert.True(row.IsFocused);
        Assert.Equal(320, scroll.Offset.Y);
        Assert.True(row.TranslatePoint(new Point(0, height), list)!.Value.Y < 0);

        workspace.Height = 600;
        window.UpdateLayout();
        Assert.Equal(600, workspace.Bounds.Height);
        Assert.Equal(320, scroll.Offset.Y);
        workspace.Width = 720;
        window.UpdateLayout();
        Assert.Equal(720, workspace.Bounds.Width);
        Assert.True(row.Bounds.Height > height);
        Assert.True(row.TranslatePoint(new Point(0, row.Bounds.Height), list)!.Value.Y < 0);
        Assert.True(row.IsFocused);
        Assert.Equal(0, list.SelectedIndex);

        Press(window, PhysicalKey.ArrowDown);
        var next = list.ContainerFromIndex(1)!;
        Assert.True(next.IsFocused);
        Assert.InRange(next.TranslatePoint(default, list)!.Value.Y, 0, list.Bounds.Height - next.Bounds.Height);
    }, Enumerable.Repeat("Vanda tricolor", 40).ToArray());

    [Fact]
    public Task DividerRespectsScrollingAwayFromTheSelection() => InCollectionWindow(window =>
    {
        var list = window.FindControl<ListBox>("OrchidList")!;
        Click(window, list.ContainerFromIndex(0)!);
        Press(window, PhysicalKey.Tab);
        var scroll = Assert.Single(list.GetVisualDescendants().OfType<ScrollViewer>());
        scroll.Offset = new Vector(0, 320);
        window.UpdateLayout();
        Assert.Equal(320, scroll.Offset.Y);
        Press(window, PhysicalKey.ArrowRight);
        Assert.Equal(320, scroll.Offset.Y);
        Assert.Equal(0, list.SelectedIndex);
    }, Enumerable.Repeat("Vanda Blue", 30).ToArray());

    [Fact]
    public Task NarrowingFromTheDividerKeepsTheSelectedRowVisible() => InCollectionWindow(window =>
    {
        var list = window.FindControl<ListBox>("OrchidList")!;
        list.ContainerFromIndex(0)!.Focus(NavigationMethod.Tab);
        Press(window, PhysicalKey.End);
        var row = list.ContainerFromIndex(list.ItemCount - 1)!;
        Press(window, PhysicalKey.Tab);
        Press(window, PhysicalKey.Home);
        Assert.True(window.FindControl<Thumb>("Divider")!.IsFocused);
        Assert.InRange(row.TranslatePoint(default, list)!.Value.Y, 0, list.Bounds.Height - row.Bounds.Height);
    }, Enumerable.Repeat("Vanda Blue", 30).ToArray());

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ShrinkingBothDimensionsWithDividerFocusedKeepsTheVisibleSelection(bool atTop) => InCollectionWindow(window =>
    {
        var list = window.FindControl<ListBox>("OrchidList")!;
        list.ContainerFromIndex(0)!.Focus(NavigationMethod.Tab);
        Press(window, PhysicalKey.End);
        if (atTop)
            for (var i = 0; i < 16; i++)
                Press(window, PhysicalKey.ArrowUp);
        Press(window, PhysicalKey.Tab);
        Press(window, PhysicalKey.ArrowRight);
        var row = list.ContainerFromIndex(list.SelectedIndex)!;
        var top = row.TranslatePoint(default, list)!.Value.Y;
        Assert.InRange(top, 0, list.Bounds.Height - row.Bounds.Height);
        if (atTop)
            Assert.True(top < row.Bounds.Height, $"Row starts at {top}.");

        var workspace = window.FindControl<Grid>("Workspace")!;
        workspace.Width = 720;
        workspace.Height = 600;
        window.UpdateLayout();
        Assert.True(window.FindControl<Thumb>("Divider")!.IsFocused);
        Assert.Same(row, list.ContainerFromIndex(list.SelectedIndex));
        Assert.InRange(row.TranslatePoint(default, list)!.Value.Y, 0, list.Bounds.Height - row.Bounds.Height);
    }, Enumerable.Repeat("Vanda Blue", 60).ToArray());

    [Fact]
    public Task ResizingKeepsTheFocusedSearchResultInView() => InCollectionWindow(window =>
    {
        var name = OpenAdd(window);
        var search = window.FindControl<TextBox>("SearchInput")!;
        var list = window.FindControl<ListBox>("OrchidList")!;
        name.Text = "Draft";
        search.Text = "anda";
        window.UpdateLayout();
        list.ContainerFromIndex(0)!.Focus(NavigationMethod.Tab);
        Press(window, PhysicalKey.End);
        var row = list.ContainerFromIndex(list.ItemCount - 1)!;
        var selected = list.SelectedItem;
        // The headless platform does not resize an already mapped window.
        var workspace = window.FindControl<Grid>("Workspace")!;
        foreach (var size in new[] { new Size(720, 800), new Size(720, 600), new Size(1280, 600), new Size(1280, 800) })
        {
            workspace.Width = size.Width;
            workspace.Height = size.Height;
            window.UpdateLayout();
            Assert.Equal(size, workspace.Bounds.Size);
            Assert.Equal("Draft", name.Text);
            Assert.Equal("anda", search.Text);
            Assert.Same(selected, list.SelectedItem);
            Assert.True(row.IsFocused);
            var top = row.TranslatePoint(default, list)!.Value.Y;
            Assert.InRange(top, 0, list.Bounds.Height - row.Bounds.Height);
        }
    }, Enumerable.Repeat("Vanda Blue", 30).ToArray());

    [Theory]
    [InlineData(1280, 800)]
    [InlineData(720, 800)]
    [InlineData(1280, 600)]
    [InlineData(720, 600)]
    public Task WorkspaceOpensAtDesktopSizeAndCanShrinkInEachDirection(int width, int height) =>
        WithIsolatedCollection(async (window, _) =>
        {
            Assert.Equal(720, window.MinWidth);
            Assert.Equal(600, window.MinHeight);
            if (width == 720)
                window.Width = window.MinWidth;
            if (height == 600)
                window.Height = window.MinHeight;
            await WaitForFeedback(window, window.Show);
            Assert.Equal(new Size(width, height), window.ClientSize);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task SelectionShowsSavedDetailsBesideTheSearchableList(bool narrow) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var first = store.Add("Vanda Blue");
            store.SaveSeller(first.Id, "Garden East");
            var second = store.Add(first.Name);
            store.SaveSeller(second.Id, "Garden West");
            store.SaveNotes(second.Id, "Chipped blue pot");
            if (narrow)
            {
                window.Width = window.MinWidth;
                window.Height = window.MinHeight;
            }
            await WaitForFeedback(window, window.Show);
            var list = window.FindControl<ListBox>("OrchidList")!;
            var search = window.FindControl<TextBox>("SearchInput")!;
            var profile = window.FindControl<ScrollViewer>("Profile")!;
            search.Text = "blue";
            window.UpdateLayout();
            Click(window, list.ContainerFromItem(list.Items[0]!)!);
            Assert.True(profile.IsEffectivelyVisible);
            Assert.True(search.IsEffectivelyVisible && list.IsEffectivelyVisible);
            Assert.True(list.TranslatePoint(new Point(list.Bounds.Width, 0), profile)!.Value.X <= 0);
            Assert.Contains($"#{second.Id}", ProfileText(window));
            Assert.Contains("Garden West", ProfileText(window));
            Assert.Contains("Chipped blue pot", ProfileText(window));
            Press(window, PhysicalKey.ArrowDown);
            Assert.Contains($"#{first.Id}", ProfileText(window));
            Assert.Contains("Garden East", ProfileText(window));
            Assert.DoesNotContain("Chipped blue pot", ProfileText(window));
            Assert.Equal("blue", search.Text);
            Click(window, VisibleButton(window, "Archive"));
            Assert.Empty(list.Items);
            Assert.False(profile.IsEffectivelyVisible);
            Assert.True(search.IsEffectivelyVisible);
        });

    [Fact]
    public Task ProfileIdsAndEditorsStayAlignedBetweenDuplicates() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plants = store.List();
            const string seller = "The Mediterranean Orchid Nursery and Greenhouse, Côte d’Azur";
            store.SaveSeller(plants[0].Id, seller);
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            var list = window.FindControl<ListBox>("OrchidList")!;
            Click(window, list.ContainerFromIndex(0)!);
            Assert.Contains(seller, ProfileText(window));
            var first = Positions(plants[0]);
            Click(window, list.ContainerFromIndex(1)!);
            Assert.Contains("Not recorded", ProfileText(window));
            Assert.Equal(first, Positions(plants[1]));
            var name = window.FindControl<Control>("ProfileHeading")!.GetVisualDescendants().OfType<TextBlock>()
                .Single(t => t.Text == plants[1].Name);
            Assert.True(first.Id > name.TranslatePoint(new Point(name.Bounds.Width, 0), window)!.Value.X);

            (double Id, double Edit) Positions(Orchid plant)
            {
                var profile = window.FindControl<ScrollViewer>("Profile")!;
                var id = Assert.Single(profile.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == $"#{plant.Id}");
                return (id.TranslatePoint(new Point(id.Bounds.Width, 0), window)!.Value.X,
                    VisibleButton(window, "Edit details").TranslatePoint(default, window)!.Value.X);
            }
        }, "Vanda Blue", "Vanda Blue");

    [Fact]
    public Task CollectionCountFitsAfterLoadingMultipleDigits() => InCollectionWindow(window =>
    {
        var count = Assert.Single(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "13");
        Assert.True(count.Bounds.Width >= count.TextLayout.Width,
            $"Count needs {count.TextLayout.Width} but has {count.Bounds.Width}.");
    }, Enumerable.Repeat("Vanda", 13).ToArray());

    [Fact]
    public Task ProfileActionsLeaveRoomForTheCollectionTitleAtMinimumSize() => WithIsolatedCollection(async (window, _) =>
    {
        window.Width = window.MinWidth;
        window.Height = window.MinHeight;
        await WaitForFeedback(window, window.Show);
        window.UpdateLayout();
        Assert.Equal(window.MinWidth, window.Bounds.Width);
        Click(window, window.FindControl<ListBox>("OrchidList")!.ContainerFromIndex(0)!);
        var title = Assert.Single(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "My orchids");
        Assert.True(title.TextLayout.TextLines.Count == 1,
            $"Title {title.Bounds}, list {window.FindControl<ListBox>("OrchidList")!.Bounds}.");
        Assert.True(title.Bounds.Width >= title.TextLayout.Width,
            $"Title needs {title.TextLayout.Width} but has {title.Bounds.Width}.");
        var titleBottom = title.TranslatePoint(new Point(0, title.Bounds.Height), window)!.Value.Y;
        string[] actions = ["Edit details", "History", "Archive orchid"];
        foreach (var label in actions)
        {
            var action = VisibleButton(window, label);
            var top = action.TranslatePoint(default, window)!.Value.Y;
            Assert.True(top >= titleBottom, $"{label} squeezes the title.");
            var end = action.TranslatePoint(new Point(action.Bounds.Width, action.Bounds.Height), window)!.Value;
            Assert.True(end.X <= window.Width && end.Y <= window.Height, $"{label} ends at {end} in {window.Bounds}.");
        }
        var height = window.FindControl<ListBox>("OrchidList")!.Bounds.Height;
        Assert.True(height >= 40, $"Only {height} DIPs left for the list.");
    }, Enumerable.Repeat("Vanda", 100).ToArray());

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public Task EnterOnRowOpensThatPlantsProfileInsteadOfAdding(int index) => InCollectionWindow(window =>
    {
        var list = window.FindControl<ListBox>("OrchidList")!;
        var input = OpenAdd(window);
        input.Text = "Unsaved";
        list.SelectedIndex = index;
        var plant = Assert.IsType<Orchid>(list.SelectedItem);
        list.ContainerFromItem(plant)!.Focus(NavigationMethod.Tab);
        Press(window, PhysicalKey.Enter);

        AssertProfile(window, plant);
        Assert.True(input.IsEffectivelyVisible);
        Assert.True(input.IsEffectivelyEnabled);
        Assert.Equal("Unsaved", input.Text);
        Assert.Equal(2, list.ItemCount);
    }, "Vanda", "Vanda");

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public Task ClickingARowOpensThatPlantsProfileWithoutAnotherAction(int index) => InCollectionWindow(window =>
    {
        var list = window.FindControl<ListBox>("OrchidList")!;
        var profile = window.FindControl<ScrollViewer>("Profile")!;
        Assert.False(profile.IsEffectivelyVisible);
        Click(window, list.ContainerFromIndex(index)!);
        var plant = Assert.IsType<Orchid>(list.Items[index]);
        Assert.True(profile.IsEffectivelyVisible);

        AssertProfile(window, plant);
    }, "Vanda", "Vanda");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task BrowseScrolledDuplicatesAndReturnFromTheHeading(bool useMouse) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var first = store.Add("Vanda Blue");
            store.SaveSeller(first.Id, "Garden East");
            var second = store.Add(first.Name);
            store.SaveSeller(second.Id, "Garden West");
            store.SaveNotes(second.Id, "Chipped blue pot");
            for (var i = 0; i < 30; i++)
                store.Add("Vanda Alba");
            var saved = store.List();
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            var list = window.FindControl<ListBox>("OrchidList")!;
            var scroll = Assert.Single(list.GetVisualDescendants().OfType<ScrollViewer>());
            list.ContainerFromIndex(0)!.Focus(NavigationMethod.Tab);
            Press(window, PhysicalKey.End);
            AssertProfile(window, first);
            Assert.Contains("Garden East", ProfileText(window));
            Assert.DoesNotContain("Chipped blue pot", ProfileText(window));
            var offset = scroll.Offset;
            Assert.True(offset.Y > 0);
            var row = list.ContainerFromIndex(list.ItemCount - 2)!;
            if (useMouse)
                Click(window, row);
            else
                Press(window, PhysicalKey.ArrowUp);

            Assert.True(row.IsFocused);
            Assert.False(window.FindControl<Button>("Back")!.IsEffectivelyVisible);
            AssertProfile(window, second);
            Assert.Contains("Garden West", ProfileText(window));
            Assert.Contains("Chipped blue pot", ProfileText(window));
            Assert.Equal($"{second.Name}, ID {second.Id}", ControlAutomationPeer.CreatePeerForElement(row)!.GetName());
            VisibleButton(window, "Edit details");
            VisibleButton(window, "History");
            if (useMouse)
                Click(window, row);
            else
                Press(window, PhysicalKey.Enter);

            AssertFocusedHeading(window, second);
            Assert.Empty(window.OwnedWindows);
            Assert.False(window.FindControl<Button>("Back")!.IsEffectivelyVisible);
            Press(window, PhysicalKey.Enter);
            Assert.True(row.IsFocused);
            AssertProfile(window, second);
            Assert.Equal(offset, scroll.Offset);
            Assert.Equal(saved, store.List());
        });

    [Fact]
    public Task ScrollingExposesEachFocusedDuplicateInTheAccessibleList() => InCollectionWindow(window =>
    {
        var list = window.FindControl<ListBox>("OrchidList")!;
        var collection = ControlAutomationPeer.CreatePeerForElement(list)!;
        Click(window, list.ContainerFromIndex(0)!);
        foreach (var plant in list.Items.Cast<Orchid>())
        {
            var focused = Assert.Single(Descendants(collection), item => item.HasKeyboardFocus());
            Assert.Equal($"{plant.Name}, ID {plant.Id}", focused.GetName());
            Press(window, PhysicalKey.ArrowDown);
        }
    }, Enumerable.Repeat("Vanda Blue", 32).ToArray());

    private static IEnumerable<AutomationPeer> Descendants(AutomationPeer peer) =>
        peer.GetChildren().SelectMany(child => Descendants(child).Prepend(child));

    [Fact]
    public Task HeadingFocusOutlineClearsTheNameAndIdAtMinimumWidth() =>
        WithIsolatedCollection(async (window, _) =>
        {
            window.Width = window.MinWidth;
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            var list = window.FindControl<ListBox>("OrchidList")!;
            Click(window, list.ContainerFromIndex(0)!);
            Press(window, PhysicalKey.Enter);

            var heading = Assert.IsAssignableFrom<Control>(window.FocusManager!.GetFocusedElement());
            var labels = heading.GetVisualDescendants().OfType<TextBlock>().ToArray();
            var plant = Assert.IsType<Orchid>(list.SelectedItem);
            Assert.Equal([plant.Name, $"#{plant.Id}", plant.Classification.ToString()], labels.Select(t => t.Text));
            foreach (var label in labels)
            {
                var left = label.TranslatePoint(default, heading)!.Value.X;
                Assert.InRange(left, 4, heading.Bounds.Width - label.Bounds.Width - 4);
            }
        }, "Cattleya José María ‘Étoile de la Méditerranée’");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ReturningToTheRowAndOpeningAnotherProfileUsesTheNewSelection(bool useMouse) => InCollectionWindow(window =>
    {
        var list = window.FindControl<ListBox>("OrchidList")!;
        var older = Assert.IsType<Orchid>(list.Items[1]);
        Click(window, list.ContainerFromIndex(0)!);
        Press(window, PhysicalKey.ArrowDown);
        Press(window, PhysicalKey.Enter);
        AssertProfile(window, older);
        AssertFocusedHeading(window, older);
        Assert.False(window.FindControl<Button>("Back")!.IsEffectivelyVisible);
        if (useMouse)
            Click(window, list.ContainerFromItem(older)!);
        else
            Press(window, PhysicalKey.Enter);

        Assert.True(list.IsEffectivelyVisible);
        Assert.Equal(older, list.SelectedItem);
        Assert.True(list.ContainerFromItem(older)!.IsFocused);
        Press(window, PhysicalKey.ArrowUp);
        Press(window, PhysicalKey.Enter);
        AssertProfile(window, Assert.IsType<Orchid>(list.Items[0]));
    }, "Vanda", "Vanda");

    [Fact]
    public Task ProfileRenameUpdatesBothViewsAndReturnsToTheSameRow() =>
        WithIsolatedCollection(async (window, path) =>
        {
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            var list = window.FindControl<ListBox>("OrchidList")!;
            var saved = new OrchidStore(path).List();
            Click(window, list.ContainerFromIndex(1)!);
            Press(window, PhysicalKey.Enter);
            Press(window, PhysicalKey.Tab);
            ChooseMenuItem(window, VisibleButton(window, "Edit details"), "Rename", keyboard: true);
            var editor = Assert.Single(window.OwnedWindows);
            editor.UpdateLayout();
            var draft = Assert.Single(editor.GetVisualDescendants().OfType<TextBox>());
            draft.Text = "  Vanda Blue  ";
            AssertProfile(window, saved[1]);
            await SubmitEditor(editor);
            window.UpdateLayout();

            var renamed = saved[1] with { Name = "Vanda Blue" };
            AssertProfile(window, renamed);
            Assert.True(VisibleButton(window, "Edit details").IsFocused);
            ReturnToResults(window);
            Assert.True(list.IsEffectivelyVisible);
            Assert.Equal(renamed, list.SelectedItem);
            Assert.True(list.ContainerFromItem(renamed)!.IsFocused);
            Assert.Equal([saved[0], renamed], list.Items.Cast<Orchid>());
            Assert.Equal([saved[0], renamed], new OrchidStore(path).List());
        }, "Vanda", "Vanda");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task EditDetailsReturnsVisibleFocusToTheSelectedProfile(bool dark) =>
        WithIsolatedCollection(async (window, path) =>
        {
            window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            window.Width = window.MinWidth;
            window.Height = window.MinHeight;
            var plant = new OrchidStore(path).List()[1];
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            Click(window, window.FindControl<ListBox>("OrchidList")!.ContainerFromItem(plant)!);
            Press(window, PhysicalKey.Enter);
            var edit = VisibleButton(window, "Edit details");
            var face = edit.GetVisualDescendants().OfType<Border>().First();
            var restingBorder = face.BorderBrush;
            Press(window, PhysicalKey.Tab);
            Assert.True(edit.IsFocused);
            var menu = Assert.IsType<MenuFlyout>(edit.Flyout);
            string[] labels = ["Rename", "Classify", "Edit seller", "Edit acquisition date", "Edit price", "Edit notes"];
            Type[] editors = [typeof(RenameWindow), typeof(ClassificationWindow), typeof(SellerWindow),
                typeof(AcquisitionDateWindow), typeof(PriceWindow), typeof(NotesWindow)];
            var items = menu.Items.Cast<MenuItem>().ToArray();
            Assert.Equal(labels, items.Select(i => i.Header));
            Assert.Equal(labels, items.Select(i => ControlAutomationPeer.CreatePeerForElement(i)!.GetName()));
            for (var index = 0; index < items.Length; index++)
            {
                Press(window, PhysicalKey.Enter);
                var popup = TopLevel.GetTopLevel(items[0])!;
                popup.UpdateLayout();
                for (var step = 0; step < index; step++)
                    Press(popup, PhysicalKey.ArrowDown);
                Assert.True(items[index].IsFocused, labels[index]);
                Press(popup, PhysicalKey.Enter);
                Assert.False(menu.IsOpen);
                var editor = Assert.Single(window.OwnedWindows);
                Assert.IsType(editors[index], editor);
                Assert.Equal(plant, editor.DataContext);
                editor.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
                window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
                await Task.Yield();
                Assert.Empty(window.OwnedWindows);
                AssertProfile(window, plant);
                Assert.True(edit.IsFocused);
                Assert.NotEqual(restingBorder, face.BorderBrush);
                Assert.True(face.BorderThickness.Left > 0);
                AssertReadable(Composite(face.BorderBrush, ColorOf(window.Background)), ColorOf(window.Background));
            }
        }, "Vanda", "Vanda");

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public Task DismissingEditDetailsLeavesHistoryAndArchiveActionsInReach(bool archived, bool keyboard) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plant = store.List()[1];
            if (archived)
                store.Archive(plant.Id, "Sold", null, "");
            window.Width = window.MinWidth;
            window.Height = window.MinHeight;
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            if (archived)
                Click(window, VisibleButton(window, "Archive"));
            var list = window.FindControl<ListBox>("OrchidList")!;
            Click(window, list.ContainerFromIndex(archived ? 0 : 1)!);
            Press(window, PhysicalKey.Enter);
            var edit = VisibleButton(window, "Edit details");
            edit.FontSize = 20;
            var menu = Assert.IsType<MenuFlyout>(edit.Flyout);
            foreach (var item in menu.Items.Cast<MenuItem>())
                item.FontSize = 20;
            window.UpdateLayout();
            if (keyboard)
            {
                Press(window, PhysicalKey.Tab);
                Press(window, PhysicalKey.Enter);
            }
            else
                Click(window, edit);
            Assert.True(menu.IsOpen);
            var popup = TopLevel.GetTopLevel((MenuItem)menu.Items[0]!)!;
            popup.UpdateLayout();
            foreach (var item in menu.Items.Cast<MenuItem>())
            {
                var end = item.TranslatePoint(new Point(item.Bounds.Width, item.Bounds.Height), popup)!.Value;
                Assert.True(end.X <= popup.Bounds.Width && end.Y <= popup.Bounds.Height, item.Header?.ToString());
            }
            if (keyboard)
                Press(popup, PhysicalKey.Escape);
            else
                Click(window, edit);
            Assert.False(menu.IsOpen);
            Assert.True(edit.IsFocused);
            AssertProfile(window, plant);

            foreach (var label in new[] { "History", archived ? "Restore orchid" : "Archive orchid" })
            {
                var action = VisibleButton(window, label);
                if (keyboard)
                {
                    Press(window, PhysicalKey.Tab);
                    Assert.True(action.IsFocused);
                    Press(window, PhysicalKey.Enter);
                }
                else
                    Click(window, action);
                var dialog = Assert.Single(window.OwnedWindows);
                Assert.Equal(plant.Id, Assert.IsType<Orchid>(dialog.DataContext).Id);
                if (label == "History")
                    await LoadedHistory(dialog);
                dialog.UpdateLayout();
                if (keyboard)
                {
                    dialog.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
                    window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
                }
                else
                    Click(dialog, VisibleButton(dialog, label == "History" ? "Close" : "Cancel"));
                await Task.Yield();
                Assert.Empty(window.OwnedWindows);
                Assert.True(action.IsFocused);
                AssertProfile(window, plant);
            }
        }, "Vanda", "Vanda");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task CancellingSellerEditKeepsTheOriginalAndRestoresFocus(bool escape) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plant = Assert.Single(store.List());
            store.SaveSeller(plant.Id, "Maria Silva");
            var editor = await OpenSeller(window);
            var input = Assert.Single(editor.GetVisualDescendants().OfType<TextBox>());
            Assert.True(input.IsFocused);
            Assert.Equal("Maria Silva", input.Text);
            Assert.Contains(editor.GetVisualDescendants().OfType<TextBlock>(),
                t => t.IsEffectivelyVisible && t.Text == plant.Name);
            var label = ControlAutomationPeer.CreatePeerForElement(input)!.GetName();
            Assert.Contains("Bought from", label);
            Assert.Contains($"#{plant.Id}", label);
            input.Text = "Another nursery";
            if (escape)
            {
                editor.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
                window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            }
            else
                Click(editor, VisibleButton(editor, "Cancel"));
            await Task.Yield();

            Assert.Empty(window.OwnedWindows);
            Assert.True(VisibleButton(window, "Edit details").IsFocused);
            Assert.Contains("Maria Silva", ProfileText(window));
            Assert.Equal("Maria Silva", Assert.Single(new OrchidStore(path).List()).Seller);
        }, "Vanda");

    [Theory]
    [InlineData("", "  Léa's Nursery  ", "Léa's Nursery")]
    [InlineData("Maria", "Maria Silva", "Maria Silva")]
    [InlineData("Maria", "", "")]
    public Task SavingSellerUpdatesOnlyTheSelectedProfile(string initial, string draft, string expected) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plants = store.List();
            store.SaveNotes(plants[0].Id, "Blue pot");
            store.SaveSeller(plants[0].Id, initial);
            var editor = await OpenSeller(window);
            var input = Assert.Single(editor.GetVisualDescendants().OfType<TextBox>());
            input.Text = draft;
            Press(editor, PhysicalKey.Tab);
            Assert.True(VisibleButton(editor, "Save changes").IsFocused);
            await SubmitEditor(editor);
            window.UpdateLayout();

            Assert.Contains(expected.Length == 0 ? "Not recorded" : expected, ProfileText(window));
            Assert.Contains("Blue pot", ProfileText(window));
            Assert.True(VisibleButton(window, "Edit details").IsFocused);
            ReturnToResults(window);
            var updated = plants[0] with { Seller = expected, Notes = "Blue pot" };
            Assert.Equal(updated, window.FindControl<ListBox>("OrchidList")!.SelectedItem);
            Assert.Equal([updated, plants[1]], new OrchidStore(path).List());
        }, "Vanda", "Vanda");

    [Fact]
    public Task SellerSuggestionsReuseDistinctMatchesFromOutsideTheSearch() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plants = store.List();
            store.SaveSeller(plants[1].Id, "Orchids & More");
            store.SaveSeller(plants[2].Id, "Blue Orchid Garden");
            store.SaveSeller(plants[3].Id, "blue orchid garden");
            store.SaveSeller(plants[4].Id, "Maria Silva");
            await WaitForFeedback(window, window.Show);
            window.FindControl<TextBox>("SearchInput")!.Text = "Vanda";
            window.UpdateLayout();
            var list = window.FindControl<ListBox>("OrchidList")!;
            Click(window, list.ContainerFromIndex(0)!);
            Press(window, PhysicalKey.Enter);
            ClickProfileAction(window, "Edit seller");
            var editor = Assert.Single(window.OwnedWindows);
            editor.UpdateLayout();
            var field = Assert.Single(editor.GetVisualDescendants().OfType<AutoCompleteBox>());
            string[] matches = [];
            field.Populated += (_, e) => matches = e.Data.Cast<string>().ToArray();
            editor.KeyTextInput("oRch");
            await Task.Yield();
            Assert.Equal(["Blue Orchid Garden", "Orchids & More"], matches);
            Assert.True(field.IsDropDownOpen);
            Assert.Equal("oRch", field.Text);
            Press(editor, PhysicalKey.ArrowDown);
            Press(editor, PhysicalKey.Enter);
            Assert.Equal("Blue Orchid Garden", field.Text);
            Assert.False(field.IsDropDownOpen);
            Assert.Contains("Not recorded", ProfileText(window));
            Press(editor, PhysicalKey.Tab);
            await SubmitEditor(editor);
            window.UpdateLayout();
            Assert.True(VisibleButton(window, "Edit details").IsFocused);
            Assert.Contains("Blue Orchid Garden", ProfileText(window));
            Assert.Equal("Blue Orchid Garden", new OrchidStore(path).List()[0].Seller);
            ReturnToResults(window);
            Assert.Equal(plants[0].Id, Assert.IsType<Orchid>(Assert.Single(list.Items)).Id);
        }, "Cattleya", "Cattleya", "Cattleya", "Cattleya", "Vanda");

    [Fact]
    public Task PendingSellerSaveCannotBeDismissedOrResubmitted() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var editor = await OpenSeller(window);
            editor.KeyTextInput("Léa");
            Press(editor, PhysicalKey.Tab);
            var save = VisibleButton(editor, "Save changes");
            var settings = new SqliteConnectionStringBuilder { DataSource = path, Pooling = false };
            using var connection = new SqliteConnection(settings.ToString());
            connection.Open();
            using var transaction = connection.BeginTransaction();
            var saving = SubmitEditor(editor);
            Assert.False(save.IsEffectivelyEnabled);
            editor.Close();
            Assert.Same(editor, Assert.Single(window.OwnedWindows));
            Assert.Contains("Not recorded", ProfileText(window));
            transaction.Rollback();
            await saving;
            Assert.Contains("Léa", ProfileText(window));
        }, "Vanda");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task CancellingPriceEditPreservesSavedAmountAndFocus(bool escape) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plant = Assert.Single(store.List());
            store.SavePurchasePrice(plant.Id, 1250);
            var editor = await OpenPrice(window);
            var input = Assert.Single(editor.GetVisualDescendants().OfType<TextBox>());
            Assert.True(input.IsFocused);
            Assert.Equal("12.50", input.Text);
            Assert.Contains(editor.GetVisualDescendants().OfType<TextBlock>(),
                t => t.IsEffectivelyVisible && t.Text == plant.Name);
            var label = ControlAutomationPeer.CreatePeerForElement(input)!.GetName();
            Assert.Contains("Purchase price", label);
            Assert.Contains("EUR", label);
            Assert.Contains($"#{plant.Id}", label);
            input.Text = "45";
            if (escape)
            {
                editor.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
                window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            }
            else
                Click(editor, VisibleButton(editor, "Cancel"));
            await Task.Yield();

            Assert.Empty(window.OwnedWindows);
            Assert.True(VisibleButton(window, "Edit details").IsFocused);
            Assert.Contains("€12.50", ProfileText(window));
            Assert.Equal(1250L, Assert.Single(new OrchidStore(path).List()).PurchasePriceCents);
        }, "Vanda");

    [Theory]
    [InlineData(null, " 12,50 ", 1250L, "€12.50")]
    [InlineData(0L, "12.05", 1205L, "€12.05")]
    [InlineData(100L, "0", 0L, "€0.00")]
    [InlineData(100L, "", null, "No price recorded")]
    [InlineData(100L, "7,5", 750L, "€7.50")]
    public Task SavingPriceUpdatesOnlyTheSelectedPlant(long? initial, string draft, long? expected, string display) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plants = store.List();
            store.SaveSeller(plants[0].Id, "Maria");
            store.SaveSeller(plants[1].Id, "Léa");
            store.SaveNotes(plants[0].Id, "Blue pot");
            store.SavePurchasePrice(plants[0].Id, initial);
            store.SavePurchasePrice(plants[1].Id, 295);
            var editor = await OpenPrice(window);
            var input = Assert.Single(editor.GetVisualDescendants().OfType<TextBox>());
            if (initial is null)
                Assert.True(string.IsNullOrEmpty(input.Text));
            input.Text = draft;
            Assert.True(VisibleButton(editor, "Save changes").IsDefault);
            await SubmitEditor(editor);
            window.UpdateLayout();

            Assert.Contains(display, ProfileText(window));
            Assert.True(VisibleButton(window, "Edit details").IsFocused);
            ReturnToResults(window);
            var updated = plants[0] with { Seller = "Maria", Notes = "Blue pot", PurchasePriceCents = expected };
            Assert.Equal(updated, window.FindControl<ListBox>("OrchidList")!.SelectedItem);
            Assert.Equal([updated, plants[1] with { Seller = "Léa", PurchasePriceCents = 295 }],
                new OrchidStore(path).List());
        }, "Vanda", "Vanda");

    [Theory]
    [InlineData("-1")]
    [InlineData("12.500")]
    [InlineData("1,234")]
    [InlineData("1,2.3")]
    [InlineData("free")]
    [InlineData("92233720368547758.08")]
    public Task InvalidPriceKeepsDraftAndSavedPriceUntilCorrected(string draft) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            store.SavePurchasePrice(Assert.Single(store.List()).Id, 550);
            var editor = await OpenPrice(window);
            var input = Assert.Single(editor.GetVisualDescendants().OfType<TextBox>());
            input.Text = draft;
            Click(editor, VisibleButton(editor, "Save changes"));
            var feedback = ControlAutomationPeer.CreatePeerForElement(input)!.GetHelpText();
            Assert.Contains("Enter", feedback);
            Assert.Contains(editor.GetVisualDescendants().OfType<TextBlock>(),
                t => t.IsEffectivelyVisible && t.Text == feedback);
            Assert.True(input.IsFocused);
            Assert.Equal(draft, input.Text);
            Assert.Contains("€5.50", ProfileText(window));
            Assert.Equal(550L, Assert.Single(store.List()).PurchasePriceCents);
            input.Text = "12";
            await SubmitEditor(editor);
            Assert.Contains("€12.00", ProfileText(window));
            Assert.Equal(1200L, Assert.Single(store.List()).PurchasePriceCents);
        }, "Vanda");

    [Fact]
    public Task PendingPriceSaveCannotBeDismissedOrResubmitted() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var editor = await OpenPrice(window);
            editor.KeyTextInput("12,50");
            var save = VisibleButton(editor, "Save changes");
            var settings = new SqliteConnectionStringBuilder { DataSource = path, Pooling = false };
            using var connection = new SqliteConnection(settings.ToString());
            connection.Open();
            using var transaction = connection.BeginTransaction();
            var saving = SubmitEditor(editor);
            Assert.False(save.IsEffectivelyEnabled);
            editor.Close();
            Assert.Same(editor, Assert.Single(window.OwnedWindows));
            Assert.Contains("No price recorded", ProfileText(window));
            transaction.Rollback();
            await saving;
            Assert.Contains("€12.50", ProfileText(window));
        }, "Vanda");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task CancellingDateEditKeepsPrecisionAndRestoresFocus(bool escape) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plant = Assert.Single(store.List());
            store.SaveAcquisitionDate(plant.Id, "2022-03");
            var editor = await OpenDate(window);
            var input = Assert.Single(editor.GetVisualDescendants().OfType<TextBox>());
            Assert.True(input.IsFocused);
            Assert.Equal("2022-03", input.Text);
            Assert.Contains(editor.GetVisualDescendants().OfType<TextBlock>(),
                t => t.IsEffectivelyVisible && t.Text == plant.Name);
            var peer = ControlAutomationPeer.CreatePeerForElement(input)!;
            Assert.Contains("Acquisition date", peer.GetName());
            Assert.Contains($"#{plant.Id}", peer.GetName());
            Assert.Contains("2022-03-15", peer.GetHelpText());
            input.Text = "2021";
            if (escape)
            {
                editor.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
                window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            }
            else
                Click(editor, VisibleButton(editor, "Cancel"));
            await Task.Yield();

            Assert.Empty(window.OwnedWindows);
            Assert.True(VisibleButton(window, "Edit details").IsFocused);
            Assert.Contains("March 2022", ProfileText(window));
            Assert.Equal("2022-03", Assert.Single(new OrchidStore(path).List()).AcquisitionDate);
        }, "Vanda");

    [Theory]
    [InlineData("")]
    [InlineData("2023")]
    [InlineData("2023-02")]
    [InlineData("2023-02-14")]
    public Task DismissingAcquisitionCalendarKeepsManualDatePrecision(string text) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var editor = await OpenDate(window);
            var date = editor.FindControl<TextBox>("DateInput")!;
            date.Text = text;
            Press(editor, PhysicalKey.Tab);
            var button = VisibleButton(editor, "Calendar");
            Assert.True(button.IsFocused);
            Assert.Equal("Acquisition date calendar", ControlAutomationPeer.CreatePeerForElement(button)!.GetName());
            Press(editor, PhysicalKey.Enter);
            var (popup, calendar) = OpenCalendarPopup(button);
            Assert.True(calendar.IsFocused);
            Assert.Equal("Acquisition date", ControlAutomationPeer.CreatePeerForElement(calendar)!.GetName());
            Assert.Equal(text.Length == 10 ? new DateTime(2023, 2, 14) : (DateTime?)null, calendar.SelectedDate);
            Press(popup, PhysicalKey.ArrowLeft);
            Assert.NotNull(calendar.SelectedDate);
            DismissCalendar(editor, popup, PhysicalKey.Escape);
            Assert.False(button.Flyout!.IsOpen);
            Assert.True(button.IsFocused);
            Assert.Equal(text, date.Text);
            Press(editor, PhysicalKey.Tab);
            Assert.True(VisibleButton(editor, "Save changes").IsFocused);
            await SubmitEditor(editor);
            Assert.Equal(text == "" ? null : text, Assert.Single(new OrchidStore(path).List()).AcquisitionDate);
        }, "Vanda");

    // The usual headless overlay shares the window's visual tree and hides native popup focus bugs.
    private static class SeparatePopups
    {
        public static AppBuilder BuildAvaloniaApp() =>
            AppBuilder.Configure<App>().UseHeadless(new AvaloniaHeadlessPlatformOptions { OverlayPopups = false });
    }

    private static WindowBaseAutomationPeer AutomationRoot(WindowBase window) =>
        Assert.IsAssignableFrom<WindowBaseAutomationPeer>(ControlAutomationPeer.CreatePeerForElement(window));

    [Theory]
    [InlineData("More")]
    [InlineData("Edit details")]
    public Task WindowsMenuReportsFocusInTheMainWindow(string command) =>
        WithIsolatedCollection(typeof(SeparatePopups), async (window, _) =>
        {
            if (!OperatingSystem.IsWindows())
                window.Classes.Add("overlayMenus");
            window.Width = window.MinWidth;
            window.Height = window.MinHeight;
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            Assert.Equal(new Size(720, 600), window.ClientSize);
            Click(window, window.FindControl<ListBox>("OrchidList")!.ContainerFromIndex(0)!);
            var button = VisibleButton(window, command);
            window.MouseMove(default);
            button.Focus(NavigationMethod.Tab);
            var root = AutomationRoot(window);
            var opener = ControlAutomationPeer.CreatePeerForElement(button);
            Assert.Same(opener, root.GetFocus());
            Press(window, PhysicalKey.Space);
            var menu = Assert.IsType<MenuFlyout>(button.Flyout);
            Assert.True(menu.IsOpen);
            var items = menu.Items.Cast<MenuItem>().ToArray();
            Assert.Same(ControlAutomationPeer.CreatePeerForElement(items[0]), root.GetFocus());
            foreach (var item in items)
            {
                Assert.True(item.Bounds.Width > 0 && item.Bounds.Height > 0);
                var start = item.TranslatePoint(default, window)!.Value;
                Assert.InRange(start.X, 0, window.Bounds.Width - item.Bounds.Width);
                Assert.InRange(start.Y, 0, window.Bounds.Height - item.Bounds.Height);
            }
            Press(window, PhysicalKey.ArrowDown);
            Assert.Same(ControlAutomationPeer.CreatePeerForElement(items[1]), root.GetFocus());
            Press(window, PhysicalKey.Escape);
            Assert.False(menu.IsOpen);
            Assert.Same(opener, root.GetFocus());
        }, "Vanda");

    [Theory]
    [InlineData("More")]
    [InlineData("Edit details")]
    public Task NativeMenuReportsFocusAndReturnsItToTheWindow(string command) =>
        WithIsolatedCollection(typeof(SeparatePopups), async (window, _) =>
        {
            // Exercise the Linux native popup path on both hosts.
            window.Classes.Remove("overlayMenus");
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            Click(window, window.FindControl<ListBox>("OrchidList")!.ContainerFromIndex(0)!);
            var button = VisibleButton(window, command);
            var root = AutomationRoot(window);
            window.MouseMove(default);
            button.Focus(NavigationMethod.Tab);
            var opener = ControlAutomationPeer.CreatePeerForElement(button);
            Assert.Same(opener, root.GetFocus());
            var menu = Assert.IsType<MenuFlyout>(button.Flyout);
            var items = menu.Items.Cast<MenuItem>().ToArray();
            menu.ShowAt(button);
            var popup = Assert.IsType<PopupRoot>(TopLevel.GetTopLevel(items[0]));
            popup.UpdateLayout();
            var popupRoot = AutomationRoot(popup);
            Assert.True(items[0].IsFocused);
            Assert.Null(root.GetFocus());
            Assert.Same(ControlAutomationPeer.CreatePeerForElement(items[0]), popupRoot.GetFocus());
            // Headless activates separate popup windows after Show. Hover both
            // commands before moving away from the stationary pointer by keyboard.
            popup.MouseMove(items[1].TranslatePoint(new Point(12, 12), popup)!.Value);
            Assert.True(items[1].IsPointerOver && items[1].IsFocused);
            popup.MouseMove(items[0].TranslatePoint(new Point(12, 12), popup)!.Value);
            Assert.True(items[0].IsPointerOver && items[0].IsFocused);
            Press(popup, PhysicalKey.ArrowDown);
            Assert.True(items[1].IsFocused);
            Assert.Same(ControlAutomationPeer.CreatePeerForElement(items[1]), popupRoot.GetFocus());
            popup.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Assert.Same(opener, root.GetFocus());
        }, "Vanda");

    [Theory]
    [InlineData("Edit acquisition date", "Acquisition date")]
    [InlineData("Archive orchid", "Archive date")]
    [InlineData("Add event", "Event date")]
    public Task WindowsCalendarReportsFocusInTheActiveWindow(string command, string name) =>
        WithIsolatedCollection(typeof(SeparatePopups), async (window, _) =>
        {
            Window editor;
            if (command == "Add event")
            {
                await WaitForFeedback(window, window.Show);
                window.UpdateLayout();
                Click(window, window.FindControl<ListBox>("OrchidList")!.ContainerFromIndex(0)!);
                await LoadedTimeline(window);
                editor = OpenEvent(window, VisibleButton(window, command));
            }
            else
                editor = await OpenProfileEditor(window, command);

            var input = editor.FindControl<TextBox>("DateInput")!;
            input.Text = "2024-02";
            var button = WindowsCalendarButton(editor);
            button.Focus(NavigationMethod.Tab);
            var opener = ControlAutomationPeer.CreatePeerForElement(button);
            CheckDismissal("Escape");
            CheckDismissal("Cancel");
            CheckDismissal("Use date");

            void CheckDismissal(string dismiss)
            {
                Assert.Same(opener, AutomationRoot(editor).GetFocus());
                Press(editor, PhysicalKey.Enter);
                Dispatcher.UIThread.RunJobs();
                // A popup can have local focus while Windows still queries the editor.
                var picker = Assert.Single(editor.OwnedWindows);
                Assert.True(picker.IsActive);
                // Headless marks every shown window active, including the workspace behind a modal.
                Assert.Null(AutomationRoot(editor).GetFocus());
                Assert.Equal(WindowDecorations.None, picker.WindowDecorations);
                Assert.False(picker.ShowInTaskbar);
                var calendar = Assert.Single(picker.GetVisualDescendants().OfType<Calendar>());
                var peer = ControlAutomationPeer.CreatePeerForElement(calendar)!;
                Assert.Same(peer, AutomationRoot(picker).GetFocus());
                Assert.Equal(name, peer.GetName());
                Assert.Null(calendar.SelectedDate);
                Press(picker, PhysicalKey.ArrowRight);
                Assert.Equal(new DateTime(2024, 2, 2), calendar.SelectedDate);
                Assert.Same(peer, AutomationRoot(picker).GetFocus());
                Assert.Equal("2024-02", input.Text);

                if (dismiss != "Escape")
                {
                    Press(picker, PhysicalKey.Tab);
                    if (dismiss == "Cancel")
                        Press(picker, PhysicalKey.Tab);
                    Assert.True(VisibleButton(picker, dismiss).IsFocused);
                }
                var key = dismiss == "Escape" ? PhysicalKey.Escape : PhysicalKey.Enter;
                DismissCalendar(editor, picker, key);
                Assert.True(editor.IsActive);
                Assert.Same(opener, AutomationRoot(editor).GetFocus());
                Assert.Equal(dismiss == "Use date" ? "2024-02-02" : "2024-02", input.Text);
            }
        }, "Vanda");

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public Task WindowsCalendarFitsTheWorkAreaBeyondTheEditor(bool nearBottom, bool nearLeft) =>
        WithIsolatedCollection(async (window, _) =>
        {
            var editor = await OpenDate(window);
            var area = Assert.Single(editor.Screens.All).WorkingArea;
            var button = WindowsCalendarButton(editor);
            editor.Position = new PixelPoint(nearLeft ? area.X - 100 : area.X + 300,
                nearBottom ? area.Bottom - (int)editor.ClientSize.Height : area.Y + 20);
            var top = button.PointToScreen(default);
            var bottom = button.PointToScreen(new Point(button.Bounds.Width, button.Bounds.Height));
            Assert.True(area.Contains(top) && area.Contains(bottom));
            Click(editor, button);
            var (popup, calendar) = OpenCalendarPopup(button);
            var picker = Assert.IsType<Window>(popup);
            var size = PixelSize.FromSize(picker.ClientSize, picker.RenderScaling);
            var bounds = new PixelRect(picker.Position, size);
            Assert.True(calendar.Bounds.Height > editor.ClientSize.Height);
            Assert.True(picker.ClientSize.Height > calendar.Bounds.Height);
            Assert.True(area.Contains(bounds), $"{bounds} exceeds {area}.");
            Assert.Equal(nearBottom, bottom.Y + size.Height > area.Bottom);
            Assert.True(nearBottom ? bounds.Bottom < top.Y : bounds.Y > bottom.Y,
                $"Calendar {bounds} should clear the button from {top} to {bottom}.");
            Assert.Equal(nearLeft, bottom.X - size.Width < area.X);
            Assert.Equal(nearLeft ? area.X : bottom.X - size.Width, bounds.X);
            DismissCalendar(editor, picker, PhysicalKey.Escape);
        }, "Vanda");

    [Fact]
    public Task OutsidePressDismissesWindowsCalendarWithoutSavingTheEditor() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var editor = await OpenDate(window);
            var input = editor.FindControl<TextBox>("DateInput")!;
            input.Text = "2024-02";
            var save = VisibleButton(editor, "Save changes");
            var clicks = 0;
            save.Click += (_, _) => clicks++;
            var button = WindowsCalendarButton(editor);
            Click(editor, button);
            var (picker, days) = OpenCalendarPopup(button);
            Press(picker, PhysicalKey.ArrowRight);
            Assert.Equal(new DateTime(2024, 2, 2), days.SelectedDate);
            Assert.True(save.IsEffectivelyEnabled);
            Click(editor, save);
            Assert.Equal(0, clicks);
            Assert.Empty(editor.OwnedWindows);
            Assert.True(button.IsFocused);
            Assert.Equal("2024-02", input.Text);
            Assert.Null(Assert.Single(new OrchidStore(path).List()).AcquisitionDate);

            var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            editor.Closed += (_, _) => closed.TrySetResult();
            Click(editor, save);
            await closed.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(1, clicks);
            Assert.Equal("2024-02", Assert.Single(new OrchidStore(path).List()).AcquisitionDate);
        }, "Vanda");

    [Theory]
    [InlineData("Edit acquisition date")]
    [InlineData("Archive orchid")]
    public Task NativeCalendarReportsFocusAndReturnsItToTheDialog(string command) =>
        WithIsolatedCollection(typeof(SeparatePopups), async (window, _) =>
        {
            var editor = await OpenProfileEditor(window, command);
            var root = AutomationRoot(editor);
            var button = VisibleButton(editor, "Calendar");
            // Exercise the Linux native popup path on both hosts.
            button.Classes.Remove("windowCalendar");
            button.Focus(NavigationMethod.Tab);
            Press(editor, PhysicalKey.Enter);
            var (popup, calendar) = OpenCalendarPopup(button);
            var popupRoot = AutomationRoot(Assert.IsType<PopupRoot>(popup));
            Assert.True(calendar.IsFocused);
            Assert.Null(AutomationRoot(window).GetFocus());
            Assert.Null(root.GetFocus());
            Assert.Same(ControlAutomationPeer.CreatePeerForElement(calendar), popupRoot.GetFocus());
            popup.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            editor.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Assert.Same(ControlAutomationPeer.CreatePeerForElement(button), root.GetFocus());
        }, "Vanda");

    [Fact]
    public Task CalendarNavigationButtonsHaveDistinctAccessibleNames() =>
        WithIsolatedCollection(async (window, _) =>
        {
            var editor = await OpenDate(window);
            Press(editor, PhysicalKey.Tab);
            Press(editor, PhysicalKey.Enter);
            var button = VisibleButton(editor, "Calendar");
            var (popup, calendar) = OpenCalendarPopup(button);
            string Name(string part)
            {
                var arrow = Assert.Single(calendar.GetVisualDescendants().OfType<Button>(),
                    b => b.Name == part && b.IsEffectivelyVisible);
                var peer = ControlAutomationPeer.CreatePeerForElement(arrow)!;
                Assert.True(peer.IsControlElement());
                return peer.GetName();
            }
            Assert.Equal(["Previous period", "Next period"],
                new[] { Name("PART_PreviousButton"), Name("PART_NextButton") });
            DismissCalendar(editor, popup, PhysicalKey.Escape);
            Assert.True(button.IsFocused);
        }, "Vanda");

    [Fact]
    public Task AcquisitionCalendarAppliesOnlyAnExplicitDayToTheDraft() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plants = store.List();
            store.SaveAcquisitionDate(plants[0].Id, "2024-02-28");
            var editor = await OpenDate(window);
            var date = editor.FindControl<TextBox>("DateInput")!;
            var button = VisibleButton(editor, "Calendar");
            void Choose(string action)
            {
                Click(editor, button);
                var (popup, calendar) = OpenCalendarPopup(button);
                Assert.Equal(DateTime.Today, calendar.DisplayDateEnd);
                Press(popup, PhysicalKey.ArrowRight);
                Assert.Equal(new DateTime(2024, 2, 29), calendar.SelectedDate);
                Assert.Equal("2024-02-28", date.Text);
                Press(popup, PhysicalKey.Tab);
                if (action == "Cancel")
                    Press(popup, PhysicalKey.Tab);
                var content = Assert.IsAssignableFrom<Control>(Assert.IsType<Flyout>(button.Flyout).Content);
                var target = Assert.Single(content.GetVisualDescendants().OfType<Button>(), b => Equals(b.Content, action));
                Assert.True(target.IsFocused);
                DismissCalendar(editor, popup, PhysicalKey.Enter);
                Assert.False(button.Flyout!.IsOpen);
                Assert.Equal("2024-02-28", store.List()[0].AcquisitionDate);
            }
            Choose("Cancel");
            Assert.Equal("2024-02-28", date.Text);
            Choose("Use date");
            Assert.Equal("2024-02-29", date.Text);
            VisibleButton(editor, "Save changes").Focus();
            await SubmitEditor(editor);
            Assert.Equal([plants[0] with { AcquisitionDate = "2024-02-29" }, plants[1]], store.List());
        }, "Vanda", "Vanda");

    [Theory]
    [InlineData(null, " 2022 ", "2022", "2022")]
    [InlineData("2022", "2022-03", "2022-03", "March 2022")]
    [InlineData("2022-03", "2024-02-29", "2024-02-29", "29 February 2024")]
    [InlineData("2024-02-29", "  ", null, "No date recorded")]
    public Task SavingAcquisitionDateUpdatesOnlyTheSelectedPlant(string? initial, string draft, string? saved, string display) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plants = store.List();
            store.SaveAcquisitionDate(plants[0].Id, initial);
            store.SaveAcquisitionDate(plants[1].Id, "2019");
            var editor = await OpenDate(window);
            var input = Assert.Single(editor.GetVisualDescendants().OfType<TextBox>());
            Assert.Equal(initial ?? "", input.Text ?? "");
            input.Text = draft;
            Assert.True(VisibleButton(editor, "Save changes").IsDefault);
            await SubmitEditor(editor);
            window.UpdateLayout();

            Assert.Contains(display, ProfileText(window));
            Assert.True(VisibleButton(window, "Edit details").IsFocused);
            ReturnToResults(window);
            var updated = plants[0] with { AcquisitionDate = saved };
            Assert.Equal(updated, window.FindControl<ListBox>("OrchidList")!.SelectedItem);
            Assert.Equal([updated, plants[1] with { AcquisitionDate = "2019" }], new OrchidStore(path).List());
        }, "Vanda", "Vanda");

    [Theory]
    [InlineData("2023-02-29")]
    [InlineData("9999-12")]
    public Task InvalidAcquisitionDateRetainsDraftUntilCorrected(string draft) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            store.SaveAcquisitionDate(Assert.Single(store.List()).Id, "2020");
            var editor = await OpenDate(window);
            var input = Assert.Single(editor.GetVisualDescendants().OfType<TextBox>());
            input.Text = draft;
            Click(editor, VisibleButton(editor, "Save changes"));
            var feedback = ControlAutomationPeer.CreatePeerForElement(input)!.GetHelpText();
            Assert.Contains("today", feedback);
            Assert.Contains(editor.GetVisualDescendants().OfType<TextBlock>(),
                t => t.IsEffectivelyVisible && t.Text == feedback);
            Assert.True(input.IsFocused);
            Assert.Equal(draft, input.Text);
            Assert.Contains("2020", ProfileText(window));
            Assert.Equal("2020", Assert.Single(store.List()).AcquisitionDate);
            input.Text = "2024-02-29";
            await SubmitEditor(editor);
            Assert.Contains("29 February 2024", ProfileText(window));
            Assert.Equal("2024-02-29", Assert.Single(store.List()).AcquisitionDate);
        }, "Vanda");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task CancellingClassificationKeepsSavedChoiceAndFocus(bool escape) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plant = Assert.Single(store.List());
            store.SaveClassification(plant.Id, Classification.Species);
            var editor = await OpenProfileEditor(window, "Classify");
            var choices = Assert.Single(editor.GetVisualDescendants().OfType<ListBox>());
            Assert.True(choices.IsKeyboardFocusWithin);
            Assert.Equal(Classification.Species, choices.SelectedItem);
            Assert.Contains(editor.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == plant.Name);
            Assert.Equal($"Classification for #{plant.Id}", ControlAutomationPeer.CreatePeerForElement(choices)!.GetName());
            Press(editor, PhysicalKey.ArrowDown);
            Assert.Equal(Classification.Hybrid, choices.SelectedItem);
            if (escape)
            {
                editor.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
                window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            }
            else
                Click(editor, VisibleButton(editor, "Cancel"));
            await Task.Yield();

            Assert.Empty(window.OwnedWindows);
            Assert.True(VisibleButton(window, "Edit details").IsFocused);
            Assert.Contains("Species", ProfileText(window));
            Assert.Equal(Classification.Species, Assert.Single(store.List()).Classification);
        }, "Vanda");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ClassificationFocusFollowsArrowNavigation(bool dark) =>
        WithIsolatedCollection(async (window, _) =>
        {
            var editor = await OpenProfileEditor(window, "Classify");
            editor.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            var choices = Assert.Single(editor.GetVisualDescendants().OfType<ListBox>());
            Press(editor, PhysicalKey.ArrowDown);
            var row = Assert.IsType<ListBoxItem>(choices.ContainerFromItem(Classification.Species));
            Assert.True(row.IsFocused && row.IsSelected);
            var face = Assert.IsType<ContentPresenter>(row.Presenter);
            Assert.NotNull(face.BorderBrush);
            Assert.True(face.BorderThickness.Left > 0);
            var outline = face.BorderBrush;
            Press(editor, PhysicalKey.Tab);
            Assert.True(row.IsSelected);
            Assert.NotEqual(outline, face.BorderBrush);
            Click(editor, VisibleButton(editor, "Cancel"));
        }, "Vanda");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ClassificationSelectionRemainsDistinctOnTabToSave(bool dark) =>
        WithIsolatedCollection(async (window, _) =>
        {
            var editor = await OpenProfileEditor(window, "Classify");
            editor.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            var choices = Assert.Single(editor.GetVisualDescendants().OfType<ListBox>());
            Press(editor, PhysicalKey.ArrowDown);
            Press(editor, PhysicalKey.Tab);
            Assert.True(VisibleButton(editor, "Save changes").IsFocused);
            var row = Assert.IsType<ListBoxItem>(choices.ContainerFromItem(Classification.Species));
            Assert.Equal("Species", ControlAutomationPeer.CreatePeerForElement(row)!.GetName());
            var marker = Assert.Single(choices.GetVisualDescendants().OfType<Border>(),
                b => b.IsEffectivelyVisible && b.FindAncestorOfType<ListBoxItem>() is not null);
            Assert.Same(row, marker.FindAncestorOfType<ListBoxItem>());
            Assert.True(marker.Bounds.Width >= 3 && marker.Bounds.Height >= 10);
            var face = Assert.IsType<ContentPresenter>(row.Presenter);
            var surface = Composite(face.Background, ColorOf(choices.Background));
            AssertContrast(Composite(marker.Background, surface), surface, 3);
            Click(editor, VisibleButton(editor, "Cancel"));
        }, "Vanda");

    [Theory]
    [InlineData(Classification.Unspecified, Classification.Species)]
    [InlineData(Classification.Species, Classification.Hybrid)]
    [InlineData(Classification.Hybrid, Classification.Unspecified)]
    public Task SavingClassificationUpdatesOnlyTheSelectedPlantAfterCommit(Classification initial, Classification choice) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plants = store.List();
            store.SaveClassification(plants[0].Id, initial);
            store.SaveClassification(plants[1].Id, Classification.Hybrid);
            var editor = await OpenProfileEditor(window, "Classify");
            var choices = Assert.Single(editor.GetVisualDescendants().OfType<ListBox>());
            Assert.Equal(initial, choices.SelectedItem);
            Click(editor, choices.ContainerFromItem(choice)!);
            Press(editor, PhysicalKey.Tab);
            var save = VisibleButton(editor, "Save changes");
            Assert.True(save.IsFocused);

            var settings = new SqliteConnectionStringBuilder { DataSource = path, Pooling = false };
            using var connection = new SqliteConnection(settings.ToString());
            connection.Open();
            using var transaction = connection.BeginTransaction();
            var saving = SubmitEditor(editor);
            Assert.False(save.IsEffectivelyEnabled);
            Assert.False(choices.IsEffectivelyEnabled);
            Assert.Contains(initial.ToString(), ProfileText(window));
            editor.Close();
            Assert.Same(editor, Assert.Single(window.OwnedWindows));
            transaction.Rollback();
            await saving;
            window.UpdateLayout();

            Assert.Contains(choice.ToString(), ProfileText(window));
            Assert.True(VisibleButton(window, "Edit details").IsFocused);
            ReturnToResults(window);
            var updated = plants[0] with { Classification = choice };
            Assert.Equal(updated, window.FindControl<ListBox>("OrchidList")!.SelectedItem);
            Assert.Equal([updated, plants[1] with { Classification = Classification.Hybrid }], new OrchidStore(path).List());
        }, "Vanda", "Vanda");

    [Theory]
    [InlineData(true, "try again")]
    [InlineData(false, "reopen")]
    public Task FailedClassificationSaveKeepsDraftAndSavedProfileUntilRetry(bool offline, string nextStep) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var editor = await OpenProfileEditor(window, "Classify");
            var choices = Assert.Single(editor.GetVisualDescendants().OfType<ListBox>());
            Press(editor, PhysicalKey.ArrowDown);
            await FailProfileSave(editor, choices, path, offline, nextStep);
            Assert.True(choices.IsKeyboardFocusWithin);
            Assert.Equal(Classification.Species, choices.SelectedItem);
            Assert.Contains("Unspecified", ProfileText(window));
            Assert.Equal(Classification.Unspecified, Assert.Single(store.List()).Classification);

            Press(editor, PhysicalKey.Tab);
            await SubmitEditor(editor);
            Assert.Contains("Species", ProfileText(window));
            Assert.Equal(Classification.Species, Assert.Single(store.List()).Classification);
        }, "Vanda");

    [Fact]
    public Task AutomationExposesTheFocusedHeadingAndItsSeparateClassification() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plant = store.List()[1];
            store.SaveClassification(plant.Id, Classification.Hybrid);
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            Press(window, PhysicalKey.Tab);
            Press(window, PhysicalKey.ArrowDown);
            Press(window, PhysicalKey.Enter);
            var profile = window.FindControl<ScrollViewer>("Profile")!;
            var peers = Descendants(ControlAutomationPeer.CreatePeerForElement(profile)!).ToArray();
            var heading = Assert.Single(peers, p => p.HasKeyboardFocus());
            Assert.Equal(1, heading.GetHeadingLevel());
            Assert.Equal($"{plant.Name}, ID {plant.Id}", heading.GetName());
            var badge = Assert.Single(peers, p => p.GetName() == "Classification: Hybrid");
            Assert.Multiple(
                () => Assert.True(heading.IsControlElement()),
                () => Assert.True(heading.IsContentElement()),
                () => Assert.True(badge.IsControlElement()),
                () => Assert.True(badge.IsContentElement()),
                () => Assert.DoesNotContain(Descendants(heading), p => p.IsControlElement() &&
                    (p.GetName() == plant.Name || p.GetName() == $"#{plant.Id}")));
        }, "Vanda Blue", "Vanda Blue");

    [Fact]
    public Task EnterOnTheFirstTabFocusedRowMovesFocusToItsHeading() => InCollectionWindow(window =>
    {
        var list = window.FindControl<ListBox>("OrchidList")!;
        var plant = Assert.IsType<Orchid>(list.Items[0]);
        Press(window, PhysicalKey.Tab);
        Assert.True(list.ContainerFromIndex(0)!.IsFocused);
        Assert.Null(list.SelectedItem);
        Press(window, PhysicalKey.Enter);
        AssertProfile(window, plant);
        AssertFocusedHeading(window, plant);
    }, "Vanda Blue", "Vanda Blue");

    [Fact]
    public Task TabReachesTheArchivedDuplicateAfterPassingThroughTheActiveList() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var archived = store.Add("Vanda Blue");
            var active = store.Add("Vanda Blue");
            store.Archive(archived.Id, "Given away", "2023-02", "");
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            var search = window.FindControl<TextBox>("SearchInput")!;
            var list = window.FindControl<ListBox>("OrchidList")!;
            Assert.True(search.IsFocused);
            Press(window, PhysicalKey.Tab);
            Assert.True(list.ContainerFromItem(active)!.IsFocused);
            Assert.Null(list.SelectedItem);
            Press(window, PhysicalKey.Tab);
            Assert.True(window.FindControl<Thumb>("Divider")!.IsFocused);
            Press(window, PhysicalKey.Tab);
            Assert.True(VisibleButton(window, "Archive").IsFocused);
            Press(window, PhysicalKey.Enter);
            Assert.True(search.IsFocused);
            Assert.Equal(archived.Id, Assert.IsType<Orchid>(Assert.Single(list.Items)).Id);
            Press(window, PhysicalKey.Tab);
            Assert.Same(list.ContainerFromIndex(0), window.FocusManager!.GetFocusedElement());
            Assert.Null(list.SelectedItem);
            Press(window, PhysicalKey.Enter);
            AssertFocusedHeading(window, archived);
        });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task SearchArchiveAndInspectSoldPlantAfterRestart(bool allArchived) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plants = store.List();
            store.SavePurchasePrice(plants[2].Id, 1250);
            store.SaveNotes(plants[2].Id, "Blue pot");
            store.Archive(plants[2].Id, "Sold", "2024-02", "Léa's nursery");
            store.Archive(plants[1].Id, "Died", null, "");
            if (allArchived)
                store.Archive(plants[0].Id, "Other", null, "");
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            var list = window.FindControl<ListBox>("OrchidList")!;
            var search = window.FindControl<TextBox>("SearchInput")!;
            Assert.Equal(allArchived ? 0 : 1, list.ItemCount);
            Click(window, VisibleButton(window, "Archive"));
            Assert.True(search.IsFocused);
            Assert.False(window.FindControl<TextBox>("NameInput")!.IsEffectivelyVisible);
            Assert.Equal(allArchived ? 3 : 2, list.ItemCount);
            window.KeyTextInput("aNd");
            window.UpdateLayout();
            Assert.Equal(allArchived ? 2 : 1, list.ItemCount);
            Assert.Contains(window.FindControl<Border>("CurrentSection")!.GetVisualDescendants().OfType<TextBlock>(),
                t => t.Text == (allArchived ? "3" : "2"));
            Click(window, list.ContainerFromIndex(list.ItemCount - 1)!);
            Press(window, PhysicalKey.Enter);
            AssertProfile(window, plants[2]);
            string[] details = ["Sold", "2024-02", "Léa's nursery", "Blue pot", "€12.50"];
            foreach (var value in details)
                Assert.Contains(value, ProfileText(window));
            ReturnToResults(window);
            Assert.Equal("aNd", search.Text);
            Assert.Equal(plants[2].Id, Assert.IsType<Orchid>(list.SelectedItem).Id);
            Click(window, VisibleButton(window, "My orchids"));
            Assert.Equal(store.List(), list.Items.Cast<Orchid>());
        }, "Vanda", "Miltonia", "Vanda");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task CancelArchiveLeavesActiveProfileUnchanged(bool escape) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var plant = Assert.Single(new OrchidStore(path).List());
            var editor = await OpenProfileEditor(window, "Archive orchid");
            var reason = Assert.Single(editor.GetVisualDescendants().OfType<ComboBox>());
            Assert.True(reason.IsKeyboardFocusWithin);
            Assert.Null(reason.SelectedItem);
            Assert.Equal("Reason", ControlAutomationPeer.CreatePeerForElement(reason)!.GetName());
            Assert.Equal(["Died", "Sold", "Given away", "Other"], reason.Items.Cast<string>());
            Assert.Contains(editor.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == plant.Name);
            Assert.Contains(editor.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == $"#{plant.Id}");
            reason.SelectedItem = "Died";
            var note = Assert.Single(editor.GetVisualDescendants().OfType<TextBox>(), t => t.AcceptsReturn);
            note.Focus();
            window.UpdateLayout();
            editor.KeyTextInput("Root rot");
            Press(editor, PhysicalKey.Enter);
            Assert.Contains('\n', note.Text!);
            if (escape)
            {
                editor.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
                window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            }
            else
                Click(editor, VisibleButton(editor, "Cancel"));
            await Task.Yield();
            Assert.Empty(window.OwnedWindows);
            Assert.True(VisibleButton(window, "Archive orchid").IsFocused);
            AssertProfile(window, plant);
            Assert.Equal(plant, Assert.Single(new OrchidStore(path).List()));
        }, "Vanda");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task ArchiveReasonPromptIsReadableOnFocus(bool dark) =>
        WithIsolatedCollection(async (window, _) =>
        {
            var editor = await OpenProfileEditor(window, "Archive orchid");
            editor.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            editor.UpdateLayout();
            var reason = editor.FindControl<ComboBox>("Reason")!;
            Assert.True(reason.IsKeyboardFocusWithin);
            var prompt = Assert.Single(reason.GetVisualDescendants().OfType<TextBlock>(),
                t => t.IsEffectivelyVisible && t.Text == "Choose a reason");
            var surface = ColorOf(editor.Background);
            foreach (var border in prompt.GetVisualAncestors().OfType<Border>().Reverse())
                if (border.Background is ISolidColorBrush brush)
                    surface = Composite(brush, surface, border.Opacity);
            AssertReadable(Composite(prompt.Foreground, surface, prompt.Opacity), surface);
            Click(editor, VisibleButton(editor, "Cancel"));
        }, "Vanda");

    [Fact]
    public Task ArchiveMovesOnlySelectedDuplicateAfterCommit() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var plants = new OrchidStore(path).List();
            var editor = await OpenProfileEditor(window, "Archive orchid");
            var reason = editor.FindControl<ComboBox>("Reason")!;
            reason.SelectedItem = "Sold";
            var save = VisibleButton(editor, "Archive orchid");
            Assert.False(save.IsDefault);
            var settings = new SqliteConnectionStringBuilder { DataSource = path, Pooling = false };
            using var connection = new SqliteConnection(settings.ToString());
            connection.Open();
            using var transaction = connection.BeginTransaction();
            save.Focus();
            var saving = SubmitEditor(editor);
            Assert.False(save.IsEffectivelyEnabled);
            Assert.False(reason.IsEffectivelyEnabled);
            Press(editor, PhysicalKey.Enter);
            AssertProfile(window, plants[0]);
            editor.Close();
            Assert.Same(editor, Assert.Single(window.OwnedWindows));
            transaction.Rollback();
            await saving;
            window.UpdateLayout();
            var list = window.FindControl<ListBox>("OrchidList")!;
            Assert.True(list.IsEffectivelyVisible);
            Assert.Equal(plants[1], Assert.Single(list.Items));
            Assert.True(window.FindControl<TextBox>("SearchInput")!.IsFocused);
            Click(window, VisibleButton(window, "Archive"));
            var sold = plants[0] with { Archive = new("Sold", null, "") };
            Assert.Equal(sold, Assert.Single(list.Items));
            var reopened = new OrchidStore(path);
            Assert.Equal([sold, plants[1]], reopened.ListAll());
            Assert.Single(reopened.History(sold.Id));
        }, "Vanda", "Vanda");

    [Fact]
    public Task ArchiveKeepsTheChosenDuplicateAndPartialDateAfterCancellation() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plants = store.List();
            var list = window.FindControl<ListBox>("OrchidList")!;
            var editor = await OpenProfileEditor(window, "Archive orchid");
            editor.FindControl<ComboBox>("Reason")!.SelectedItem = "Died";
            Click(editor, VisibleButton(editor, "Cancel"));
            await Task.Yield();
            Assert.Equal(plants, store.ListAll());
            Assert.Equal(plants[0], list.SelectedItem);
            Assert.Empty(store.History(plants[0].Id));

            Press(window, PhysicalKey.Enter);
            editor = Assert.Single(window.OwnedWindows);
            editor.UpdateLayout();
            editor.FindControl<ComboBox>("Reason")!.SelectedItem = "Given away";
            editor.FindControl<TextBox>("DateInput")!.Text = "2023-02";
            editor.FindControl<TextBox>("NoteInput")!.Text = "To Léa\nBlue pot";
            VisibleButton(editor, "Archive orchid").Focus();
            await SubmitEditor(editor);
            window.UpdateLayout();
            Assert.Equal(plants[1], Assert.Single(list.Items));
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), t => t.IsEffectivelyVisible && t.Text == "1");
            Click(window, VisibleButton(window, "Archive"));
            var archived = plants[0] with { Archive = new("Given away", "2023-02", "To Léa\nBlue pot") };
            Assert.Equal(archived, Assert.Single(list.Items));
            Assert.Equal([archived, plants[1]], new OrchidStore(path).ListAll());
            Assert.Single(store.History(archived.Id));
            Assert.Empty(store.History(plants[1].Id));
        }, "Vanda Blue", "Vanda Blue");

    [Theory]
    [InlineData("")]
    [InlineData("2023")]
    [InlineData("2023-02")]
    [InlineData("2023-02-14")]
    public Task DismissingArchiveCalendarKeepsManualDatePrecision(string text) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var editor = await OpenProfileEditor(window, "Archive orchid");
            editor.FindControl<ComboBox>("Reason")!.SelectedItem = "Other";
            var date = editor.FindControl<TextBox>("DateInput")!;
            date.Text = text;
            date.Focus();
            Press(editor, PhysicalKey.Tab);
            var button = VisibleButton(editor, "Calendar");
            Assert.True(button.IsFocused);
            Press(editor, PhysicalKey.Enter);
            var (popup, calendar) = OpenCalendarPopup(button);
            Assert.True(calendar.IsKeyboardFocusWithin);
            Assert.Equal(text.Length == 10 ? new DateTime(2023, 2, 14) : (DateTime?)null, calendar.SelectedDate);
            Press(popup, PhysicalKey.ArrowLeft);
            DismissCalendar(editor, popup, PhysicalKey.Escape);
            Assert.False(button.Flyout!.IsOpen);
            Assert.True(button.IsFocused);
            Assert.Equal(text, date.Text);
            Press(editor, PhysicalKey.Tab);
            editor.KeyTextInput("Moved away");
            Press(editor, PhysicalKey.Tab);
            Assert.True(VisibleButton(editor, "Archive orchid").IsFocused);
            await SubmitEditor(editor);
            Assert.Equal(new ArchiveEntry("Other", text == "" ? null : text, "Moved away"),
                Assert.Single(new OrchidStore(path).ListAll()).Archive);
        }, "Vanda");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task ArchiveCalendarAppliesOnlyAnExplicitDayToTheDraft(bool dark) =>
        WithIsolatedCollection(async (window, path) =>
        {
            window.Width = window.MinWidth;
            window.Height = window.MinHeight;
            var editor = await OpenProfileEditor(window, "Archive orchid");
            editor.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            editor.FontSize = 18;
            editor.FindControl<ComboBox>("Reason")!.SelectedItem = "Sold";
            var date = editor.FindControl<TextBox>("DateInput")!;
            date.Text = "2024-02-28";
            var button = VisibleButton(editor, "Calendar");
            editor.UpdateLayout();
            Click(editor, button);
            var (popup, calendar) = OpenCalendarPopup(button);
            Assert.Equal(DateTime.Today, calendar.DisplayDateEnd);
            Press(popup, PhysicalKey.ArrowRight);
            Assert.Equal(new DateTime(2024, 2, 29), calendar.SelectedDate);
            Assert.Equal("2024-02-28", date.Text);
            Press(popup, PhysicalKey.Tab);
            var apply = Assert.Single(popup.GetVisualDescendants().OfType<Button>(), b => Equals(b.Content, "Use date"));
            Assert.True(apply.IsFocused);
            DismissCalendar(editor, popup, PhysicalKey.Enter);
            Assert.False(button.Flyout!.IsOpen);
            Assert.True(button.IsFocused);
            Assert.Equal("2024-02-29", date.Text);
            Assert.Single(new OrchidStore(path).List());
            VisibleButton(editor, "Archive orchid").Focus();
            await SubmitEditor(editor);
            Assert.Equal(new ArchiveEntry("Sold", "2024-02-29", ""), Assert.Single(new OrchidStore(path).ListAll()).Archive);
        }, "Vanda");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ArchiveCalendarFocusIdentifiesTheDateInsteadOfAnUnrelatedDay(bool dark) =>
        WithIsolatedCollection(async (window, _) =>
        {
            var editor = await OpenProfileEditor(window, "Archive orchid");
            editor.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            var date = editor.FindControl<TextBox>("DateInput")!;
            date.Text = "2023-02";
            var button = VisibleButton(editor, "Calendar");
            button.Focus(NavigationMethod.Tab);
            Press(editor, PhysicalKey.Enter);
            var (popup, calendar) = OpenCalendarPopup(button);
            var peer = ControlAutomationPeer.CreatePeerForElement(calendar)!;
            Assert.Equal("Archive date", peer.GetName());
            Assert.True(calendar.IsFocused);
            Assert.Contains("Choose a day", peer.GetHelpText());
            Press(popup, PhysicalKey.ArrowRight);
            Assert.Equal(new DateTime(2023, 2, 2), calendar.SelectedDate);
            Assert.Contains("2023-02-02", peer.GetHelpText());
            Assert.True(calendar.IsFocused);
            DismissCalendar(editor, popup, PhysicalKey.Escape);
            Assert.Equal("2023-02", date.Text);
            Click(editor, VisibleButton(editor, "Cancel"));
        }, "Vanda");

    private static Button WindowsCalendarButton(Window editor)
    {
        var button = VisibleButton(editor, "Calendar");
        if (!OperatingSystem.IsWindows())
            button.Classes.Add("windowCalendar");
        return button;
    }

    private static void DismissCalendar(Window editor, TopLevel popup, PhysicalKey key)
    {
        popup.KeyPressQwerty(key, RawInputModifiers.None);
        editor.KeyReleaseQwerty(key, RawInputModifiers.None);
        Assert.Empty(editor.OwnedWindows);
    }

    private static (TopLevel Popup, Calendar Calendar) OpenCalendarPopup(Button button)
    {
        var flyout = Assert.IsType<Flyout>(button.Flyout);
        Dispatcher.UIThread.RunJobs();
        var popup = TopLevel.GetTopLevel(Assert.IsAssignableFrom<Control>(flyout.Content))!;
        if (button.Classes.Contains("windowCalendar"))
        {
            var editor = Assert.IsAssignableFrom<Window>(TopLevel.GetTopLevel(button));
            Assert.Same(popup, Assert.Single(editor.OwnedWindows));
        }
        else
            Assert.True(flyout.IsOpen);
        popup.UpdateLayout();
        return (popup, Assert.Single(popup.GetVisualDescendants().OfType<Calendar>()));
    }

    [Fact]
    public Task InvalidArchiveRetainsDraftUntilCorrected() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var editor = await OpenProfileEditor(window, "Archive orchid");
            var save = VisibleButton(editor, "Archive orchid");
            var reason = editor.FindControl<ComboBox>("Reason")!;
            var date = editor.FindControl<TextBox>("DateInput")!;
            var note = editor.FindControl<TextBox>("NoteInput")!;
            note.Text = "Root rot\nLéa";
            Click(editor, save);
            Assert.True(reason.IsKeyboardFocusWithin);
            Assert.Contains("reason", ControlAutomationPeer.CreatePeerForElement(reason)!.GetHelpText());
            reason.SelectedItem = "Died";
            date.Text = "2023-02-29";
            Click(editor, save);
            Assert.True(date.IsFocused);
            Assert.Contains("date", ControlAutomationPeer.CreatePeerForElement(date)!.GetHelpText());
            Assert.Equal("2023-02-29", date.Text);
            Assert.Single(new OrchidStore(path).List());
            date.Text = "2024-02-29";
            save.Focus();
            await SubmitEditor(editor);
            Assert.Equal(new ArchiveEntry("Died", "2024-02-29", "Root rot\nLéa"),
                Assert.Single(new OrchidStore(path).ListAll()).Archive);
        }, "Vanda");

    [Theory]
    [InlineData(true, "try again")]
    [InlineData(false, "reopen")]
    public Task FailedArchiveKeepsProfileAndDraftUntilRetry(bool offline, string nextStep) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var editor = await OpenProfileEditor(window, "Archive orchid");
            var reason = editor.FindControl<ComboBox>("Reason")!;
            reason.SelectedItem = "Given away";
            await FailProfileSave(editor, reason, path, offline, nextStep, "Archive orchid");
            AssertProfile(window, Assert.Single(new OrchidStore(path).List()));
            Assert.Equal("Given away", reason.SelectedItem);
            VisibleButton(editor, "Archive orchid").Focus();
            await SubmitEditor(editor);
            Assert.Empty(new OrchidStore(path).List());
        }, "Vanda");

    [Fact]
    public Task KeyboardCanScrollArchivedProfileAtMinimumSize() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plant = Assert.Single(store.List());
            store.Archive(plant.Id, "Other", null, string.Join('\n', Enumerable.Repeat("Long note", 20)));
            window.Width = window.MinWidth;
            window.Height = window.MinHeight;
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            Click(window, VisibleButton(window, "Archive"));
            Click(window, window.FindControl<ListBox>("OrchidList")!.ContainerFromIndex(0)!);
            Press(window, PhysicalKey.Enter);
            var profile = window.FindControl<ScrollViewer>("Profile")!;
            Assert.True(profile.Extent.Height > profile.Viewport.Height);
            VisibleButton(window, "Restore orchid").Focus(NavigationMethod.Tab);
            Press(window, PhysicalKey.Tab);
            Assert.True(profile.IsKeyboardFocusWithin);
            Press(window, PhysicalKey.PageDown);
            Assert.True(profile.Offset.Y > 0);
            Press(window, PhysicalKey.Tab);
            var add = VisibleButton(window, "Add event");
            Assert.True(add.IsFocused);
            var top = add.TranslatePoint(default, profile)!.Value.Y;
            Assert.InRange(top, 0, profile.Viewport.Height - add.Bounds.Height);
            Press(window, PhysicalKey.Enter);
            var draft = Assert.Single(window.OwnedWindows);
            draft.UpdateLayout();
            Assert.Equal(plant.Id, Assert.IsType<Orchid>(draft.DataContext).Id);
            draft.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            await Task.Yield();
            Assert.True(add.IsFocused);
            Assert.Equal("Archived: Other", Assert.Single(store.History(plant.Id)).Kind);
            Press(window, PhysicalKey.Tab);
            Assert.True(VisibleButton(window, "My orchids").IsFocused);
            Press(window, PhysicalKey.Tab);
            Assert.True(VisibleButton(window, "More").IsFocused);
            Press(window, PhysicalKey.Tab);
            Assert.True(window.FindControl<TextBox>("SearchInput")!.IsFocused);
            Press(window, PhysicalKey.Tab);
            Assert.True(window.FindControl<ListBox>("OrchidList")!.IsKeyboardFocusWithin);
            Press(window, PhysicalKey.Enter);
            AssertFocusedHeading(window, plant);
        }, "Vanda");

    [Fact]
    public Task RestoreReturnsArchivedPlantOnceAfterCancelAndRetry() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plant = Assert.Single(store.List());
            store.Archive(plant.Id, "Other", "2022", "Misplaced");
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            var list = window.FindControl<ListBox>("OrchidList")!;
            Assert.Empty(list.Items);
            Click(window, VisibleButton(window, "Archive"));
            Click(window, list.ContainerFromIndex(0)!);
            Press(window, PhysicalKey.Enter);
            Click(window, VisibleButton(window, "Restore orchid"));
            var editor = Assert.Single(window.OwnedWindows);
            editor.UpdateLayout();
            Click(editor, VisibleButton(editor, "Cancel"));
            await Task.Yield();
            Assert.Empty(store.List());
            Assert.True(VisibleButton(window, "Restore orchid").IsFocused);
            Press(window, PhysicalKey.Enter);
            editor = Assert.Single(window.OwnedWindows);
            editor.UpdateLayout();
            var restore = VisibleButton(editor, "Restore orchid");
            await FailProfileSave(editor, restore, path, true, "try again", "Restore orchid");
            Assert.Contains("Misplaced", ProfileText(window));
            Assert.True(restore.IsFocused);
            var settings = new SqliteConnectionStringBuilder { DataSource = path, Pooling = false };
            using var connection = new SqliteConnection(settings.ToString());
            connection.Open();
            using var transaction = connection.BeginTransaction();
            var restoring = SubmitEditor(editor);
            Assert.False(restore.IsEffectivelyEnabled);
            Press(editor, PhysicalKey.Enter);
            editor.Close();
            Assert.Same(editor, Assert.Single(window.OwnedWindows));
            transaction.Rollback();
            await restoring;
            window.UpdateLayout();
            Assert.Empty(list.Items);
            Click(window, VisibleButton(window, "My orchids"));
            Assert.Equal(plant, Assert.Single(list.Items));
            Click(window, list.ContainerFromIndex(0)!);
            Press(window, PhysicalKey.Enter);
            AssertProfile(window, plant);
            // Restoration clears the current archive fields but preserves the historical note.
            var timeline = await LoadedTimeline(window);
            Assert.DoesNotContain("Misplaced", ProfileText(window));
            Assert.DoesNotContain("Archive note", ProfileText(window));
            var restoredOn = DateTime.Today.ToString("d MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture);
            Assert.Equal(["Restored", restoredOn, "Archived: Other", "2022", "Misplaced"], EventLabels(timeline));
            Assert.DoesNotContain(timeline.GetVisualDescendants().OfType<Control>(), c => c.Focusable);
            var reopened = new OrchidStore(path);
            Assert.Equal(plant, Assert.Single(reopened.ListAll()));
            Assert.Equal(["Restored", "Archived: Other"], reopened.History(plant.Id).Select(h => h.Kind));
        }, "Vanda");

    [Fact]
    public Task ArchivedCorrectionsSurviveCancelledRestoreAndRestart() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plant = Assert.Single(store.List());
            store.SaveNotes(plant.Id, "Blue pot");
            store.Archive(plant.Id, "Sold", "2023-02", "To Léa\nAt the show");
            var archived = Assert.Single(store.ListAll());
            await OpenArchivedPlant(window);
            Assert.Contains("Blue pot", ProfileText(window));
            ClickProfileAction(window, "Edit notes");
            var editor = Assert.Single(window.OwnedWindows);
            editor.UpdateLayout();
            var corrected = archived with { Notes = "Chipped pot" };
            editor.FindControl<TextBox>("NotesInput")!.Text = corrected.Notes;
            VisibleButton(editor, "Save changes").Focus();
            await SubmitEditor(editor);
            window.UpdateLayout();
            Assert.Equal(corrected, window.FindControl<ListBox>("OrchidList")!.SelectedItem);

            Click(window, VisibleButton(window, "History"));
            var history = Assert.Single(window.OwnedWindows);
            await LoadedHistory(history);
            var draft = OpenEvent(history, VisibleButton(history, "Add event"));
            draft.FindControl<ComboBox>("Kind")!.SelectedItem = "Bloom";
            draft.FindControl<TextBox>("DateInput")!.Text = "2022";
            VisibleButton(draft, "Save changes").Focus();
            await SubmitEditor(draft);
            await LoadedHistory(history);
            Click(history, VisibleButton(history, "Close"));
            await Task.Yield();
            Click(window, VisibleButton(window, "Restore orchid"));
            Assert.Single(window.OwnedWindows).KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            await Task.Yield();
            Assert.Empty(window.OwnedWindows);
            await CloseCollection(window);
            Assert.Equal(corrected, Assert.Single(new OrchidStore(path).ListAll()));

            var reopened = new MainWindow();
            try
            {
                await OpenArchivedPlant(reopened);
                Assert.Contains("Chipped pot", ProfileText(reopened));
                Click(reopened, VisibleButton(reopened, "Restore orchid"));
                await SubmitEditor(Assert.Single(reopened.OwnedWindows));
                reopened.UpdateLayout();
                Click(reopened, VisibleButton(reopened, "My orchids"));
                var restored = corrected with { Archive = null };
                Assert.Equal(restored, Assert.Single(reopened.FindControl<ListBox>("OrchidList")!.Items));
                Assert.Equal(restored, Assert.Single(store.ListAll()));
                Assert.Equal(["Restored", "Archived: Sold", "Bloom"], store.History(plant.Id).Select(h => h.Kind));
            }
            finally { await CloseCollection(reopened); }

            async Task OpenArchivedPlant(MainWindow owner)
            {
                await WaitForFeedback(owner, owner.Show);
                owner.UpdateLayout();
                var list = owner.FindControl<ListBox>("OrchidList")!;
                Assert.Empty(list.Items);
                Click(owner, VisibleButton(owner, "Archive"));
                Click(owner, list.ContainerFromIndex(0)!);
                AssertProfile(owner, plant);
                Assert.Contains("Sold", ProfileText(owner));
                Assert.Contains("2023-02", ProfileText(owner));
                Assert.Contains("To Léa\nAt the show", ProfileText(owner));
            }
        }, "Vanda Blue");

    [Fact]
    public Task HistoryShowsOnlySelectedPlantsEventsAndReturnsToProfile() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plants = store.List();
            store.SaveEvent(plants[0].Id, new(null, "Fertilizing", "2024-02", "Half strength", "Léa's mix"));
            store.Archive(plants[0].Id, "Other", null, "Missing");
            store.Restore(plants[0].Id);
            var history = await OpenProfileEditor(window, "History");
            var list = await LoadedHistory(history);
            Assert.Equal(store.History(plants[0].Id), list.Items.Cast<HistoryEntry>());
            var labels = history.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible)
                .Select(t => t.Text).ToArray();
            Assert.Contains(plants[0].Name, labels);
            Assert.Contains($"#{plants[0].Id}", labels);
            Assert.Contains("Restored", labels);
            Assert.Contains("Fertilizing", labels);
            Assert.Contains("February 2024", labels);
            Assert.Contains("Léa's mix", labels);
            Assert.Contains("Half strength", labels);
            Assert.Contains("Archived: Other", labels);
            Assert.Contains("Date unknown", labels);
            Assert.Contains("Missing", labels);
            Assert.True(list.IsKeyboardFocusWithin);
            Assert.False(VisibleButton(history, "Edit event").IsEffectivelyEnabled);
            Press(history, PhysicalKey.ArrowDown);
            Assert.True(VisibleButton(history, "Edit event").IsEffectivelyEnabled);
            Assert.Contains("Léa's mix", ControlAutomationPeer.CreatePeerForElement(list.ContainerFromIndex(1)!)!.GetName());
            Press(history, PhysicalKey.ArrowDown);
            Assert.False(VisibleButton(history, "Edit event").IsEffectivelyEnabled);
            Click(history, VisibleButton(history, "Close"));
            await Task.Yield();
            Assert.True(VisibleButton(window, "History").IsFocused);
            AssertProfile(window, plants[0]);
            ReturnToResults(window);
            Click(window, window.FindControl<ListBox>("OrchidList")!.ContainerFromIndex(1)!);
            Press(window, PhysicalKey.Enter);
            Click(window, VisibleButton(window, "History"));
            history = Assert.Single(window.OwnedWindows);
            Assert.Empty((await LoadedHistory(history)).Items);
            Assert.Contains(history.GetVisualDescendants().OfType<TextBlock>(),
                t => t.IsEffectivelyVisible && t.Text == "No events yet.");
            Assert.True(VisibleButton(history, "Add event").IsFocused);
        }, "Vanda", "Vanda");

    [Fact]
    public Task FailedHistoryLoadOffersRecoveryInsteadOfEmptyHistory() =>
        WithIsolatedCollection(async (window, path) =>
        {
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            Click(window, window.FindControl<ListBox>("OrchidList")!.ContainerFromIndex(0)!);
            Press(window, PhysicalKey.Enter);
            File.Move(path, path + ".original");
            Directory.CreateDirectory(path);
            Click(window, VisibleButton(window, "History"));
            var history = Assert.Single(window.OwnedWindows);
            var message = history.FindControl<TextBlock>("Message")!;
            if (message.Text == "Opening history…")
            {
                var updated = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                message.PropertyChanged += (_, change) =>
                {
                    if (change.Property == TextBlock.TextProperty)
                        updated.TrySetResult();
                };
                await updated.Task.WaitAsync(TimeSpan.FromSeconds(5));
            }
            Assert.Contains("reopen", message.Text);
            Assert.False(VisibleButton(history, "Add event").IsEffectivelyEnabled);
            Assert.True(VisibleButton(history, "Close").IsFocused);
        }, "Vanda");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task RestoringFocusToAddEventWithoutAKeyboardAdornerShowsAnOutline(bool dark) =>
        WithIsolatedCollection(async (window, path) =>
        {
            Application.Current!.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            var store = new OrchidStore(path);
            store.SaveEvent(Assert.Single(store.List()).Id, new(null, "Bloom", "2024", ""));
            var history = await OpenProfileEditor(window, "History");
            var list = await LoadedHistory(history);
            var add = VisibleButton(history, "Add event");
            var face = Assert.IsType<ContentPresenter>(add.Presenter);
            var bounds = add.Bounds;
            var selected = list.SelectedItem;
            Assert.True(list.IsKeyboardFocusWithin);
            var resting = face.BoxShadow;

            // Windows can restore owner focus before the editor's Tab focus request.
            Assert.True(add.Focus());
            history.UpdateLayout();
            Assert.True(add.IsFocused);
            Assert.DoesNotContain(AdornerLayer.GetAdornerLayer(add)!.Children, c => AdornerLayer.GetAdornedElement(c) == add);
            Assert.Equal(bounds, add.Bounds);
            Assert.Equal(selected, list.SelectedItem);
            Assert.NotEqual(resting, face.BoxShadow);
            Assert.False(add.ClipToBounds);
            Assert.False(face.ClipToBounds);
            var outline = face.BoxShadow[0];
            Assert.True(outline.Spread > 0);
            AssertContrast(outline.Color, ColorOf(history.Background), 3);
            Press(history, PhysicalKey.Tab);
            Assert.True(VisibleButton(history, "Edit event").IsFocused);
            Assert.Equal(resting, face.BoxShadow);
        }, "Vanda");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task HoverKeepsRestoredEditEventFocusVisible(bool dark) =>
        WithIsolatedCollection(async (window, path) =>
        {
            Application.Current!.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            var store = new OrchidStore(path);
            store.SaveEvent(Assert.Single(store.List()).Id, new(null, "Bloom", "2024", ""));
            var history = await OpenProfileEditor(window, "History");
            var list = await LoadedHistory(history);
            var edit = VisibleButton(history, "Edit event");
            var face = Assert.IsType<ContentPresenter>(edit.Presenter);
            history.MouseMove(edit.TranslatePoint(new Point(8, 8), history)!.Value);
            Assert.True(edit.IsPointerOver && list.IsKeyboardFocusWithin);
            var hover = ColorOf(face.BorderBrush);
            var before = face.BoxShadow;
            var bounds = edit.Bounds;
            Assert.True(edit.Focus());
            history.UpdateLayout();
            Assert.True(edit.IsFocused && edit.IsPointerOver);
            var outline = ColorOf(face.BorderBrush);
            Assert.NotEqual(hover, outline);
            Assert.True(face.BorderThickness.Left > 0);
            var surface = ColorOf(history.Background);
            AssertContrast(outline, surface, 3);
            AssertContrast(outline, Composite(face.Background, surface), 3);
            // Hover and restored focus must differ by more than the border color.
            Assert.NotEqual(before, face.BoxShadow);
            Assert.False(edit.ClipToBounds);
            Assert.True(face.BoxShadow[0].Spread > face.BoxShadow[1].Spread);
            AssertContrast(face.BoxShadow[0].Color, surface, 3);
            Assert.Equal(bounds, edit.Bounds);
            history.MouseMove(default);
            Assert.False(edit.IsPointerOver);
            Assert.Equal(outline, ColorOf(face.BorderBrush));
        }, "Vanda");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task CancelEventPreservesHistoryAndFocus(bool editing) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plant = Assert.Single(store.List());
            store.SaveEvent(plant.Id, new(null, "Fertilizing", "2022", "Weekly", "Feed"));
            var saved = store.History(plant.Id);
            var history = await OpenProfileEditor(window, "History");
            await LoadedHistory(history);
            var action = VisibleButton(history, editing ? "Edit event" : "Add event");
            var editor = OpenEvent(history, action);
            var kind = Assert.Single(editor.GetVisualDescendants().OfType<ComboBox>());
            Assert.True(kind.IsKeyboardFocusWithin);
            Assert.Equal("Event type", ControlAutomationPeer.CreatePeerForElement(kind)!.GetName());
            Assert.Equal(["Bloom", "Repotting", "Division", "General note", "Fertilizing"], kind.Items.Cast<string>());
            Assert.Contains(editor.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == plant.Name);
            Assert.Contains(editor.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == $"#{plant.Id}");
            var product = editor.FindControl<TextBox>("FertilizerInput")!;
            var note = editor.FindControl<TextBox>("NoteInput")!;
            Assert.Equal(editing, product.IsEffectivelyVisible);
            if (editing)
            {
                Assert.Equal("Fertilizing", kind.SelectedItem);
                Assert.Equal("Feed", product.Text);
                Assert.Equal("2022", editor.FindControl<TextBox>("DateInput")!.Text);
                Assert.Equal("Weekly", note.Text);
                kind.SelectedItem = "Repotting";
                Assert.False(product.IsEffectivelyVisible);
            }
            kind.SelectedItem = "Fertilizing";
            Assert.True(product.IsEffectivelyVisible);
            Assert.Contains("Fertilizer used", ControlAutomationPeer.CreatePeerForElement(product)!.GetName());
            note.Focus();
            editor.KeyTextInput("Half strength");
            Press(editor, PhysicalKey.Enter);
            Assert.Contains('\n', note.Text!);
            if (editing)
                Click(editor, VisibleButton(editor, "Cancel"));
            else
            {
                editor.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
                history.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            }
            await Task.Yield();
            Assert.Empty(history.OwnedWindows);
            Assert.True(action.IsFocused);
            Assert.Equal(saved, store.History(plant.Id));
        }, "Vanda");

    [Fact]
    public Task SelectingAnotherResultDropsTheRenamedNonmatchWithoutBack() =>
        WithIsolatedCollection(async (window, _) =>
        {
            await WaitForFeedback(window, window.Show);
            var list = window.FindControl<ListBox>("OrchidList")!;
            var search = window.FindControl<TextBox>("SearchInput")!;
            search.Text = "and";
            window.UpdateLayout();
            var remaining = Assert.IsType<Orchid>(list.Items[1]);
            Click(window, list.ContainerFromIndex(0)!);
            Press(window, PhysicalKey.Enter);
            ClickProfileAction(window, "Rename");
            var editor = Assert.Single(window.OwnedWindows);
            editor.UpdateLayout();
            Assert.Single(editor.GetVisualDescendants().OfType<TextBox>()).Text = "Blue";
            await SubmitEditor(editor);
            window.UpdateLayout();
            Assert.Contains("Blue", ProfileText(window));
            Assert.Equal(2, list.ItemCount);
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(),
                t => t.IsEffectivelyVisible && t.Text == "1 match");

            Click(window, list.ContainerFromItem(remaining)!);
            await Task.Yield();
            window.UpdateLayout();
            Assert.Equal("and", search.Text);
            Assert.Equal(remaining, Assert.Single(list.Items));
            AssertProfile(window, remaining);
            Assert.True(list.ContainerFromItem(remaining)!.IsFocused);
        }, "Vanda", "Vanda");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task BackReopensThePreviousOrchidById(bool fromChild) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var mother = store.Add("Vanda");
            store.SaveEvent(mother.Id, new(null, "Division", "2022", ""), "Vanda");
            var child = store.List()[0];
            var (start, destination) = fromChild ? (child, mother) : (mother, child);
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            var list = window.FindControl<ListBox>("OrchidList")!;
            Click(window, list.ContainerFromItem(start)!);
            Click(window, Assert.Single(window.FindControl<StackPanel>("DivisionLinks")!.Children.OfType<Button>()));
            AssertFocusedHeading(window, destination);
            var back = window.FindControl<Button>("Back")!;
            Assert.True(back.IsEffectivelyVisible);
            Click(window, back);
            AssertProfile(window, start);
            AssertFocusedHeading(window, start);
            Assert.False(back.IsEffectivelyVisible);
        });

    [Theory]
    [InlineData("Archive")]
    [InlineData("Search")]
    [InlineData("Recover")]
    [InlineData("Select row")]
    [InlineData("Click focused row")]
    public Task LeavingALinkedProfileDropsTheReturnPath(string action) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var mother = store.Add("Vanda");
            store.SaveEvent(mother.Id, new(null, "Division", "2022", ""), "Amber");
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            var list = window.FindControl<ListBox>("OrchidList")!;
            Click(window, list.ContainerFromItem(mother)!);
            Click(window, Assert.Single(window.FindControl<StackPanel>("DivisionLinks")!.Children.OfType<Button>()));
            var back = window.FindControl<Button>("Back")!;
            Assert.True(back.IsEffectivelyVisible);
            switch (action)
            {
                case "Archive":
                    Click(window, VisibleButton(window, "Archive"));
                    break;
                case "Search":
                    window.FindControl<TextBox>("SearchInput")!.Focus();
                    window.KeyTextInput("missing");
                    window.UpdateLayout();
                    Assert.Empty(list.Items);
                    break;
                case "Recover":
                    var copy = path + ".copy.db";
                    var replacement = new OrchidStore(copy).Add("Different plant");
                    Assert.Equal(mother.Id, replacement.Id);
                    window.PickRecoveryPath = () => Task.FromResult<string?>(copy);
                    ChooseMore(window, "Recover");
                    var dialog = Assert.Single(window.OwnedWindows);
                    dialog.UpdateLayout();
                    Click(dialog, VisibleButton(dialog, "Replace collection"));
                    using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
                        while (!window.OwnedWindows.Any())
                            await Task.Delay(10, timeout.Token);
                    var receipt = Assert.Single(window.OwnedWindows);
                    receipt.UpdateLayout();
                    Click(receipt, VisibleButton(receipt, "Close"));
                    Assert.Equal(replacement, Assert.Single(list.Items));
                    break;
                case "Select row":
                    Click(window, list.ContainerFromItem(mother)!);
                    AssertProfile(window, mother);
                    break;
                case "Click focused row":
                    var row = list.ContainerFromIndex(list.SelectedIndex)!;
                    Assert.True(row.Focus(NavigationMethod.Tab));
                    Assert.True(back.IsEffectivelyVisible);
                    Click(window, row);
                    break;
            }
            Assert.False(back.IsEffectivelyVisible);
        });

    [Fact]
    public Task KeyboardCanReachBackWithoutLosingTheReturnPath() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var mother = store.Add("Vanda");
            store.SaveEvent(mother.Id, new(null, "Division", "2022", ""), "Amber");
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            var list = window.FindControl<ListBox>("OrchidList")!;
            Click(window, list.ContainerFromItem(mother)!);
            var link = Assert.Single(window.FindControl<StackPanel>("DivisionLinks")!.Children.OfType<Button>());
            link.Focus(NavigationMethod.Tab);
            Press(window, PhysicalKey.Enter);
            var back = window.FindControl<Button>("Back")!;
            for (var i = 0; i < 10 && !back.IsFocused; i++)
            {
                window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.Shift);
                window.KeyReleaseQwerty(PhysicalKey.Tab, RawInputModifiers.Shift);
                window.UpdateLayout();
                Assert.True(back.IsEffectivelyVisible, $"Back lost on tab {i + 1} at {window.FocusManager!.GetFocusedElement()}");
            }
            Assert.True(back.IsFocused);
            Press(window, PhysicalKey.Enter);
            AssertFocusedHeading(window, mother);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task BackRetracesLinksAcrossGenerations(bool archiveChild) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var mother = store.Add("Vanda");
            store.SaveEvent(mother.Id, new(null, "Division", "2022", ""), "Vanda");
            var child = store.List()[0];
            store.SaveEvent(child.Id, new(null, "Division", "2023", ""), "Léa");
            var grandchild = store.List()[0];
            if (archiveChild)
                store.Archive(child.Id, "Sold", "2024", "");
            var saved = store.ListAll();
            await WaitForFeedback(window, window.Show);
            var search = window.FindControl<TextBox>("SearchInput")!;
            search.Text = "and";
            window.UpdateLayout();
            var list = window.FindControl<ListBox>("OrchidList")!;
            var section = window.FindControl<TextBlock>("CollectionTitle")!;
            var back = window.FindControl<Button>("Back")!;
            Click(window, list.ContainerFromItem(mother)!);
            foreach (var next in new[] { child, grandchild })
            {
                var link = Assert.Single(window.FindControl<StackPanel>("DivisionLinks")!.Children.OfType<Button>(),
                    b => AutomationProperties.GetName(b)!.StartsWith("Child:", StringComparison.Ordinal));
                Click(window, link);
                AssertProfile(window, next);
            }

            foreach (var previous in new[] { child, mother })
            {
                Assert.True(back.IsEffectivelyVisible);
                Assert.True(back.Focus(NavigationMethod.Tab));
                Press(window, PhysicalKey.Enter);
                Assert.Equal(previous == child && archiveChild ? "Archive" : "My orchids", section.Text);
                AssertProfile(window, previous);
                AssertFocusedHeading(window, previous);
            }
            Assert.False(back.IsEffectivelyVisible);
            Assert.Equal("and", search.Text);
            Assert.Equal(saved, store.ListAll());
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task BackRestoresTheScrolledListPosition(bool archiveChild) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var mother = store.Add("Vanda");
            for (var i = 0; i < 30; i++)
                store.Add("Vanda");
            store.SaveEvent(mother.Id, new(null, "Division", "2022", ""), "Vanda");
            if (archiveChild)
                store.Archive(store.List()[0].Id, "Sold", "2024", "");
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            var list = window.FindControl<ListBox>("OrchidList")!;
            var scroll = Assert.Single(list.GetVisualDescendants().OfType<ScrollViewer>());
            Click(window, list.ContainerFromIndex(0)!);
            Press(window, PhysicalKey.End);
            Click(window, list.ContainerFromItem(mother)!);
            AssertProfile(window, mother);
            var position = scroll.Offset;
            Assert.True(position.Y > 0);
            Click(window, Assert.Single(window.FindControl<StackPanel>("DivisionLinks")!.Children.OfType<Button>()));
            Assert.True(scroll.Offset.Y < position.Y);
            Click(window, window.FindControl<Button>("Back")!);
            AssertProfile(window, mother);
            Assert.Equal(position, scroll.Offset);
        }, "Alba", "Blue", "Snow", "Léa", "Amber");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task BackFromLinkedChildRechecksSearchAfterRenamingMother(bool useBack) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var mother = Assert.Single(store.List());
            store.SaveEvent(mother.Id, new(null, "Division", "2022", ""), "Vanda");
            var child = store.List()[0];
            await WaitForFeedback(window, window.Show);
            var list = window.FindControl<ListBox>("OrchidList")!;
            var search = window.FindControl<TextBox>("SearchInput")!;
            search.Text = "and";
            window.UpdateLayout();
            Click(window, list.ContainerFromItem(mother)!);
            Press(window, PhysicalKey.Enter);
            ClickProfileAction(window, "Rename");
            var editor = Assert.Single(window.OwnedWindows);
            editor.UpdateLayout();
            Assert.Single(editor.GetVisualDescendants().OfType<TextBox>()).Text = "Blue";
            await SubmitEditor(editor);
            window.UpdateLayout();
            AssertProfile(window, mother with { Name = "Blue" });
            Click(window, Assert.Single(window.FindControl<StackPanel>("DivisionLinks")!.Children.OfType<Button>()));
            AssertProfile(window, child);
            if (useBack)
            {
                Click(window, window.FindControl<Button>("Back")!);
                var renamed = mother with { Name = "Blue" };
                AssertProfile(window, renamed);
                Assert.Equal("and", search.Text);
                Assert.Equal([child, renamed], list.Items.Cast<Orchid>());
                Assert.Equal("1 match", window.FindControl<TextBlock>("MatchCount")!.Text);
                Click(window, list.ContainerFromItem(child)!);
                await Task.Yield();
                window.UpdateLayout();
            }
            else
                Press(window, PhysicalKey.Enter); // Return to the results, not to the previous orchid.
            Assert.Equal("and", search.Text);
            Assert.Equal(child, Assert.Single(list.Items));
            Assert.Equal(child, list.SelectedItem);
            Assert.True(list.ContainerFromItem(child)!.IsFocused);
        }, "Vanda");

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public Task DivisionLinksMarkFocusBesideTheHeadingWithoutBoxingIt(bool dark, bool keyboard) =>
        WithIsolatedCollection(async (window, path) =>
        {
            window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            var store = new OrchidStore(path);
            var mother = store.Add("Dendrobium Nobile");
            store.SaveEvent(mother.Id, new(null, "Division", "2022", ""), "Cymbidium Amber");
            var child = store.List()[0];
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            window.FindControl<ListBox>("OrchidList")!.SelectedItem = mother;
            window.UpdateLayout();
            var heading = window.FindControl<Panel>("ProfileHeading")!;
            var layer = AdornerLayer.GetAdornerLayer(heading)!;
            var surface = ColorOf(window.FindControl<Border>("ProfileSurface")!.Background);
            foreach (var destination in new[] { child, mother })
            {
                var link = Assert.Single(window.FindControl<StackPanel>("DivisionLinks")!.Children.OfType<Button>());
                if (keyboard)
                {
                    link.Focus(NavigationMethod.Tab);
                    Press(window, PhysicalKey.Enter);
                }
                else
                    Click(window, link);

                AssertFocusedHeading(window, destination);
                var marker = Assert.Single(layer.Children, c => AdornerLayer.GetAdornedElement(c) == heading);
                var name = heading.Children.OfType<TextBlock>().Single(t => t.Text == destination.Name);
                Assert.True(marker.IsEffectivelyVisible);
                Assert.InRange(marker.Bounds.Width, 2, name.Bounds.Left);
                Assert.InRange(marker.TranslatePoint(default, heading)!.Value.X, 0, name.Bounds.Left - marker.Bounds.Width);
                Assert.True(marker.Bounds.Height >= name.FontSize);
                AssertContrast(Composite(Assert.IsType<Border>(marker).Background, surface), surface, 3);

                Press(window, PhysicalKey.Tab);
                Assert.True(VisibleButton(window, "Edit details").IsFocused);
                Assert.DoesNotContain(marker, layer.Children);
            }
        });

    [Fact]
    public Task DivisionLinksNavigateByIdThroughArchivedGenerations() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var mother = store.List()[0];
            store.SaveEvent(mother.Id, new(null, "Division", "2022-05", ""), "Vanda", "Vanda");
            var child = store.List()[0];
            var sibling = store.List()[1];
            store.SaveEvent(child.Id, new(null, "Division", null, ""), "Léa");
            var grandchild = store.List()[0];
            store.Rename(mother.Id, "Blue");
            store.Archive(child.Id, "Sold", "2024", "");
            await WaitForFeedback(window, window.Show);
            window.FindControl<TextBox>("SearchInput")!.Text = "Léa";
            window.UpdateLayout();
            var list = window.FindControl<ListBox>("OrchidList")!;
            Click(window, list.ContainerFromIndex(0)!);
            Press(window, PhysicalKey.Enter);
            Button Link(string label) => Assert.Single(window.GetVisualDescendants().OfType<Button>(),
                b => b.IsEffectivelyVisible && ControlAutomationPeer.CreatePeerForElement(b)!.GetName() == label);
            Assert.Contains("Division · Date unknown", ProfileText(window));
            Click(window, Link($"Mother: Vanda #{child.Id} (archived)"));
            AssertProfile(window, child);
            Assert.True(VisibleButton(window, "Restore orchid").IsVisible);
            Assert.Contains("Division · May 2022", ProfileText(window));
            Link($"Child: Léa #{grandchild.Id}");
            Link($"Mother: Blue #{mother.Id}").Focus(NavigationMethod.Tab);
            Press(window, PhysicalKey.Enter);
            AssertProfile(window, mother with { Name = "Blue" });
            Assert.Single(ProfileText(window), label => label == "Division · May 2022");
            Link($"Child: Vanda #{child.Id} (archived)");
            Click(window, Link($"Child: Vanda #{sibling.Id}"));
            AssertProfile(window, sibling);
            Press(window, PhysicalKey.Enter);
            Assert.Equal(sibling, list.SelectedItem);
        }, "Vanda", "Vanda");

    [Fact]
    public Task DivisionEditorCreatesOnlySavedChildrenAndAppendsOnEdit() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var mother = store.List()[0];
            var history = await OpenProfileEditor(window, "History");
            var list = await LoadedHistory(history);
            Window StartDivision()
            {
                var draft = OpenEvent(history, VisibleButton(history, "Add event"));
                draft.FindControl<ComboBox>("Kind")!.SelectedItem = "Division";
                draft.UpdateLayout();
                Click(draft, VisibleButton(draft, "Add child"));
                Click(draft, VisibleButton(draft, "Add child"));
                return draft;
            }
            var editor = StartDivision();
            editor.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            await Task.Yield();
            Assert.Empty(history.OwnedWindows);
            Assert.Empty(store.History(mother.Id));
            Assert.Equal(2, store.List().Count);

            editor = StartDivision();
            var fields = editor.FindControl<StackPanel>("ChildNames")!.GetVisualDescendants().OfType<TextBox>().ToArray();
            Assert.Equal(["Vanda", "Vanda"], fields.Select(f => f.Text));
            fields[1].Text = " ";
            Click(editor, VisibleButton(editor, "Save changes"));
            Assert.True(fields[1].IsFocused);
            Assert.Empty(store.History(mother.Id));
            fields[1].Text = "Léa";
            VisibleButton(editor, "Save changes").Focus();
            await SubmitEditor(editor);
            await LoadedHistory(history);
            var saved = Assert.IsType<HistoryEntry>(Assert.Single(list.Items));
            Assert.Equal(4, store.List().Count);
            Assert.Equal("Léa", store.List()[0].Name);
            editor = OpenEvent(history, VisibleButton(history, "Edit event"));
            Assert.False(editor.FindControl<ComboBox>("Kind")!.IsEffectivelyEnabled);
            editor.FindControl<TextBox>("DateInput")!.Text = "2022";
            Click(editor, VisibleButton(editor, "Add child"));
            VisibleButton(editor, "Save changes").Focus();
            await SubmitEditor(editor);
            await LoadedHistory(history);
            Click(history, VisibleButton(history, "Close"));
            await Task.Yield();
            AssertProfile(window, mother);
            Assert.Contains("Division · 2022", ProfileText(window));
            ReturnToResults(window);
            var plants = window.FindControl<ListBox>("OrchidList")!.Items.Cast<Orchid>().ToArray();
            Assert.Equal(5, plants.Length);
            Assert.Equal(store.List(), plants);
            Assert.All(plants.Take(3), p => Assert.Equal(new DivisionOrigin(saved.EventId!.Value, mother.Id, "2022"), p.Origin));
        }, "Vanda", "Vanda");

    [Fact]
    public Task SavingEventSelectsTheCommittedEntryAfterAddAndCorrection() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plants = store.List();
            var bloom = store.SaveEvent(plants[0].Id, new(null, "Bloom", "2024", ""));
            var history = await OpenProfileEditor(window, "History");
            var list = await LoadedHistory(history);
            var editor = OpenEvent(history, VisibleButton(history, "Add event"));
            editor.FindControl<ComboBox>("Kind")!.SelectedItem = "Fertilizing";
            editor.FindControl<TextBox>("DateInput")!.Text = " 2023-02 ";
            editor.FindControl<TextBox>("FertilizerInput")!.Text = "Léa's mix";
            editor.FindControl<TextBox>("NoteInput")!.Text = "One scoop\nPer litre";
            var save = VisibleButton(editor, "Save changes");
            using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
            connection.Open();
            using var transaction = connection.BeginTransaction();
            save.Focus();
            var saving = SubmitEditor(editor);
            Assert.False(save.IsEffectivelyEnabled);
            Assert.Single(list.Items);
            editor.Close();
            Assert.Same(editor, Assert.Single(history.OwnedWindows));
            transaction.Rollback();
            await saving;
            await LoadedHistory(history);
            Assert.Equal(1, list.SelectedIndex);
            Assert.True(list.IsKeyboardFocusWithin);
            var feeding = Assert.IsType<HistoryEntry>(list.SelectedItem);
            Assert.NotNull(feeding.EventId);
            Assert.Equal(new HistoryEntry(feeding.EventId, "Fertilizing", "2023-02", "One scoop\nPer litre", "Léa's mix"), feeding);
            Assert.Equal(store.History(plants[0].Id), list.Items.Cast<HistoryEntry>());

            editor = OpenEvent(history, VisibleButton(history, "Edit event"));
            editor.FindControl<TextBox>("DateInput")!.Text = "2024-02-29";
            editor.FindControl<TextBox>("NoteInput")!.Clear();
            editor.FindControl<TextBox>("FertilizerInput")!.Text = "10-10-10";
            VisibleButton(editor, "Save changes").Focus();
            await SubmitEditor(editor);
            await LoadedHistory(history);
            Assert.Equal(0, list.SelectedIndex);
            var corrected = feeding with { Date = "2024-02-29", Fertilizer = "10-10-10", Note = "" };
            Assert.Equal(corrected, list.SelectedItem);
            var reopened = new OrchidStore(path);
            Assert.Equal([corrected, new(bloom, "Bloom", "2024", "")], reopened.History(plants[0].Id));
            Assert.Empty(reopened.History(plants[1].Id));
        }, "Vanda", "Vanda");

    [Theory]
    [InlineData(null, "9999")]
    [InlineData("Bloom", "2023-02-29")]
    public Task InvalidEventKeepsDraftUntilCorrected(string? initialKind, string invalidDate) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var history = await OpenProfileEditor(window, "History");
            var list = await LoadedHistory(history);
            var editor = OpenEvent(history, VisibleButton(history, "Add event"));
            var kind = editor.FindControl<ComboBox>("Kind")!;
            var date = editor.FindControl<TextBox>("DateInput")!;
            var note = editor.FindControl<TextBox>("NoteInput")!;
            var save = VisibleButton(editor, "Save changes");
            kind.SelectedItem = initialKind;
            note.Text = "First flower";
            date.Text = invalidDate;
            if (initialKind is null)
            {
                Click(editor, save);
                Assert.True(kind.IsKeyboardFocusWithin);
                Assert.Contains("event type", ControlAutomationPeer.CreatePeerForElement(kind)!.GetHelpText());
                kind.SelectedItem = "Bloom";
            }
            Click(editor, save);
            Assert.True(date.IsFocused);
            Assert.Contains("date", ControlAutomationPeer.CreatePeerForElement(date)!.GetHelpText());
            Assert.Equal(invalidDate, date.Text);
            Assert.Empty(list.Items);
            date.Clear();
            save.Focus();
            await SubmitEditor(editor);
            await LoadedHistory(history);
            var store = new OrchidStore(path);
            var saved = Assert.Single(store.History(Assert.Single(store.List()).Id));
            Assert.Equal(new HistoryEntry(saved.EventId, "Bloom", null, "First flower"), saved);
            Assert.Equal(saved, Assert.Single(list.Items));
        }, "Vanda");

    [Theory]
    [InlineData(true, "try again")]
    [InlineData(false, "reopen")]
    public Task FailedEventSaveKeepsDraftAndOriginalUntilRetry(bool offline, string nextStep) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plant = Assert.Single(store.List());
            store.SaveEvent(plant.Id, new(null, "Fertilizing", "2022", "Weekly", "Feed"));
            var saved = Assert.Single(store.History(plant.Id));
            var history = await OpenProfileEditor(window, "History");
            var list = await LoadedHistory(history);
            var editor = OpenEvent(history, VisibleButton(history, "Edit event"));
            var kind = editor.FindControl<ComboBox>("Kind")!;
            kind.SelectedItem = "Repotting";
            await FailProfileSave(editor, kind, path, offline, nextStep);
            Assert.Equal(saved, Assert.Single(list.Items));
            Assert.Equal("Repotting", kind.SelectedItem);
            Assert.True(kind.IsKeyboardFocusWithin);
            VisibleButton(editor, "Save changes").Focus();
            await SubmitEditor(editor);
            await LoadedHistory(history);
            var corrected = saved with { Kind = "Repotting", Fertilizer = "" };
            Assert.Equal(corrected, Assert.Single(list.Items));
            Assert.Equal(corrected, Assert.Single(store.History(plant.Id)));
        }, "Vanda");

    [Fact]
    public Task BackdatedEventKeepsAccessibleRowsInDisplayOrder() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plant = Assert.Single(store.List());
            store.SaveEvent(plant.Id, new(null, "Bloom", "2024", ""));
            var history = await OpenProfileEditor(window, "History");
            var list = await LoadedHistory(history);
            var editor = OpenEvent(history, VisibleButton(history, "Add event"));
            editor.FindControl<ComboBox>("Kind")!.SelectedItem = "Repotting";
            editor.FindControl<TextBox>("DateInput")!.Text = "2023";
            VisibleButton(editor, "Save changes").Focus();
            await SubmitEditor(editor);
            await LoadedHistory(history);
            var rows = list.GetVisualDescendants().OfType<ListBoxItem>().Where(row => row.IsEffectivelyVisible);
            Assert.Equal(["Bloom, 2024", "Repotting, 2023"],
                rows.Select(row => ControlAutomationPeer.CreatePeerForElement(row)!.GetName()));
            Assert.Equal(1, list.SelectedIndex);
        }, "Vanda");

    [Fact]
    public Task BackdatedEventIsVisibleAndFocusedBeyondFirstPage() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plant = Assert.Single(store.List());
            for (var i = 1; i <= 20; i++)
                store.SaveEvent(plant.Id, new(null, "Bloom", "2024", $"Flower {i}"));
            var history = await OpenProfileEditor(window, "History");
            var list = await LoadedHistory(history);
            var editor = OpenEvent(history, VisibleButton(history, "Add event"));
            editor.FindControl<ComboBox>("Kind")!.SelectedItem = "Repotting";
            editor.FindControl<TextBox>("DateInput")!.Text = "2022";
            VisibleButton(editor, "Save changes").Focus();
            await SubmitEditor(editor);
            await LoadedHistory(history);
            Assert.Equal(20, list.SelectedIndex);
            var row = Assert.IsType<ListBoxItem>(list.ContainerFromIndex(20));
            Assert.True(row.IsFocused);
            var top = row.TranslatePoint(default, list)!.Value.Y;
            Assert.InRange(top, 0, list.Bounds.Height - row.Bounds.Height);
            Press(history, PhysicalKey.ArrowUp);
            Assert.Equal(19, list.SelectedIndex);
        }, "Vanda");

    private static Window OpenEvent(Window history, Button action)
    {
        Click(history, action);
        var editor = Assert.Single(history.OwnedWindows);
        editor.UpdateLayout();
        return editor;
    }

    private static async Task<ListBox> LoadedHistory(Window history)
    {
        var list = Assert.Single(history.GetVisualDescendants().OfType<ListBox>());
        if (list.ItemsSource is null)
        {
            var loaded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            list.PropertyChanged += (_, change) =>
            {
                if (change.Property == ItemsControl.ItemsSourceProperty && list.ItemsSource is not null)
                    loaded.TrySetResult();
            };
            await loaded.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
        history.UpdateLayout();
        return list;
    }

    [Theory]
    [InlineData("Rename", "NameInput")]
    [InlineData("Notes", "NotesInput")]
    [InlineData("Seller", "SellerInput")]
    [InlineData("Price", "PriceInput")]
    [InlineData("Acquisition", "DateInput")]
    [InlineData("Classification", "Choices")]
    [InlineData("Archive", "Reason")]
    [InlineData("Restore", "Confirm")]
    [InlineData("Event", "Kind")]
    [InlineData("Backup", "Cancel")]
    public Task DialogReportsItsFirstFocusAfterLoading(string dialog, string target) =>
        WithIsolatedCollection(async (window, path) =>
        {
            await WaitForFeedback(window, window.Show);
            var store = new OrchidStore(path);
            Window editor = dialog switch
            {
                "Rename" => new RenameWindow { Store = store },
                "Notes" => new NotesWindow { Store = store },
                "Seller" => new SellerWindow { Store = store, Sellers = [] },
                "Price" => new PriceWindow { Store = store },
                "Acquisition" => new AcquisitionDateWindow { Store = store },
                "Classification" => new ClassificationWindow { Store = store },
                "Archive" or "Restore" => new ArchiveWindow { Store = store },
                "Event" => new EventWindow { Store = store },
                "Backup" => new ReplaceBackupWindow(),
                _ => throw new ArgumentOutOfRangeException(nameof(dialog))
            };
            var plant = Assert.Single(store.List());
            editor.DataContext = dialog == "Restore"
                ? plant with { Archive = new ArchiveEntry("Given away", null, "") }
                : plant;
            // Windows UI Automation misses initial focus events before the dialog loads.
            bool? loadedAtFirstFocus = null;
            editor.GotFocus += (_, _) => loadedAtFirstFocus ??= editor.IsLoaded;
            var closed = editor.ShowDialog(window);
            if (dialog == "Restore")
                Assert.Equal("Restore orchid", editor.Title);
            Dispatcher.UIThread.RunJobs();
            var field = editor.FindControl<Control>(target)!;
            Assert.True(field.IsKeyboardFocusWithin);
            Assert.True(loadedAtFirstFocus);
            Assert.True(AutomationRoot(editor).GetFocus()!.HasKeyboardFocus());
            editor.Close();
            await closed;
        }, "Vanda");

    private static Task<Window> OpenDate(MainWindow window) => OpenProfileEditor(window, "Edit acquisition date");

    private static Task<Window> OpenPrice(MainWindow window) => OpenProfileEditor(window, "Edit price");

    private static Task<Window> OpenSeller(MainWindow window) => OpenProfileEditor(window, "Edit seller");

    private static Task<Window> OpenNotes(MainWindow window) => OpenProfileEditor(window, "Edit notes");

    private static async Task<Window> OpenProfileEditor(MainWindow window, string action)
    {
        await WaitForFeedback(window, window.Show);
        window.UpdateLayout();
        Click(window, window.FindControl<ListBox>("OrchidList")!.ContainerFromIndex(0)!);
        Press(window, PhysicalKey.Enter);
        ClickProfileAction(window, action);
        var editor = Assert.Single(window.OwnedWindows);
        editor.UpdateLayout();
        return editor;
    }

    [Fact]
    public Task ProfileShowsEachDuplicatesClassificationAfterReopening() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plants = store.List();
            store.SaveClassification(plants[0].Id, Classification.Species);
            store.SaveClassification(plants[1].Id, Classification.Hybrid);
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            var list = window.FindControl<ListBox>("OrchidList")!;
            string[] labels = ["Species", "Hybrid", "Unspecified"];
            for (var index = 0; index < labels.Length; index++)
            {
                Click(window, list.ContainerFromIndex(index)!);
                Press(window, PhysicalKey.Enter);
                AssertProfile(window, plants[index]);
                var badge = window.FindControl<ScrollViewer>("Profile")!.GetVisualDescendants().OfType<TextBlock>()
                    .Single(t => t.Text == labels[index]).FindAncestorOfType<Border>()!;
                Assert.Equal($"Classification: {labels[index]}", ControlAutomationPeer.CreatePeerForElement(badge)!.GetName());
                Assert.Equal([labels[index]], ProfileText(window).Where(t => labels.Contains(t)));
                ReturnToResults(window);
            }
        }, "Vanda", "Vanda", "Vanda");

    [Fact]
    public Task ProfileShowsOnlyKnownAcquisitionDatePartsAfterReopening() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plants = store.List();
            store.SaveAcquisitionDate(plants[0].Id, "2024-02-29");
            store.SaveAcquisitionDate(plants[1].Id, "2022-03");
            store.SaveAcquisitionDate(plants[2].Id, "2021");
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            var list = window.FindControl<ListBox>("OrchidList")!;
            string[] dates = ["29 February 2024", "March 2022", "2021", "No date recorded"];
            for (var index = 0; index < dates.Length; index++)
            {
                Click(window, list.ContainerFromIndex(index)!);
                Press(window, PhysicalKey.Enter);
                AssertProfile(window, plants[index]);
                Assert.Contains("Acquisition date", ProfileText(window));
                Assert.Equal([dates[index]], ProfileText(window).Where(t => dates.Contains(t)));
                ReturnToResults(window);
            }
        }, "Vanda", "Vanda", "Vanda", "Vanda");

    [Fact]
    public Task ProfileShowsEuroPriceOrUnknownForEachDuplicateAfterReopening() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plants = store.List();
            store.SavePurchasePrice(plants[0].Id, 1205);
            store.SavePurchasePrice(plants[1].Id, 0);
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            var list = window.FindControl<ListBox>("OrchidList")!;
            foreach (var (index, price) in new[] { (0, "€12.05"), (1, "€0.00"), (2, "No price recorded") })
            {
                Click(window, list.ContainerFromIndex(index)!);
                Press(window, PhysicalKey.Enter);
                AssertProfile(window, plants[index]);
                Assert.Contains("Purchase price", ProfileText(window));
                Assert.Equal([price], ProfileText(window).Where(t => t == "No price recorded" || t?.StartsWith('€') == true));
                ReturnToResults(window);
            }
        }, "Vanda", "Vanda", "Vanda");

    [Fact]
    public Task ProfileShowsTheSelectedPlantsSellerAfterReopening() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plants = store.List();
            store.SaveSeller(plants[0].Id, "Orchid Garden");
            store.SaveSeller(plants[1].Id, "Maria Silva");
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            var list = window.FindControl<ListBox>("OrchidList")!;
            foreach (var (index, seller) in new[] { (0, "Orchid Garden"), (1, "Maria Silva"), (2, "Not recorded") })
            {
                Click(window, list.ContainerFromIndex(index)!);
                Press(window, PhysicalKey.Enter);
                AssertProfile(window, plants[index]);
                Assert.Contains("Bought from", ProfileText(window));
                Assert.Contains(seller, ProfileText(window));
                ReturnToResults(window);
            }
        }, "Vanda", "Vanda", "Vanda");

    [Fact]
    public Task ReenteringTheSameScrolledProfileRevealsItsIdentity() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plant = Assert.Single(store.List());
            store.SaveNotes(plant.Id, string.Concat(Enumerable.Repeat("Blue pot\n", 60)));
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            Click(window, window.FindControl<ListBox>("OrchidList")!.ContainerFromIndex(0)!);
            Press(window, PhysicalKey.Enter);
            var profile = window.FindControl<ScrollViewer>("Profile")!;
            profile.ScrollToEnd();
            Assert.True(profile.Offset.Y > 0);
            ReturnToResults(window);
            Press(window, PhysicalKey.Enter);
            Assert.Equal(0, profile.Offset.Y);
            AssertProfile(window, plant);
        }, "Vanda");

    [Fact]
    public Task LongNotesLeaveTheProfileIdClearOfTheScrollbar() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plant = Assert.Single(store.List());
            store.SaveNotes(plant.Id, string.Concat(Enumerable.Repeat("Blue pot\n", 40)));
            window.Width = window.MinWidth;
            window.Height = window.MinHeight;
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            Click(window, window.FindControl<ListBox>("OrchidList")!.ContainerFromIndex(0)!);
            Press(window, PhysicalKey.Enter);

            var profile = window.FindControl<ScrollViewer>("Profile")!;
            var id = Assert.Single(profile.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == $"#{plant.Id}");
            var bar = Assert.Single(profile.GetVisualDescendants().OfType<ScrollBar>(), b => b.IsEffectivelyVisible);
            Assert.True(id.TranslatePoint(new Point(id.Bounds.Width, 0), bar)!.Value.X <= 0);
        }, "Vanda");

    [Fact]
    public Task ProfileShowsNotesOnlyForTheSelectedDuplicate() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plants = store.List();
            const string notes = "Léa's pot\nBlue, chipped.";
            store.SaveNotes(plants[1].Id, notes);
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            var list = window.FindControl<ListBox>("OrchidList")!;
            Click(window, list.ContainerFromIndex(1)!);
            Press(window, PhysicalKey.Enter);
            AssertProfile(window, plants[1]);
            Assert.Contains(notes, ProfileText(window));

            ReturnToResults(window);
            Click(window, list.ContainerFromIndex(0)!);
            Press(window, PhysicalKey.Enter);
            AssertProfile(window, plants[0]);
            Assert.DoesNotContain(notes, ProfileText(window));
            Assert.Contains("No notes yet.", ProfileText(window));
        }, "Vanda", "Vanda");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task CancellingMultilineEditKeepsSavedNotes(bool useEscape) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plant = store.List()[1] with { Notes = "Léa's pot" };
            store.SaveNotes(plant.Id, plant.Notes);
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            Click(window, window.FindControl<ListBox>("OrchidList")!.ContainerFromIndex(1)!);
            Press(window, PhysicalKey.Enter);
            Press(window, PhysicalKey.Tab);
            var edit = VisibleButton(window, "Edit details");
            Assert.True(edit.IsFocused);
            Press(window, PhysicalKey.Tab);
            Assert.True(VisibleButton(window, "History").IsFocused);
            Press(window, PhysicalKey.Tab);
            Assert.True(VisibleButton(window, "Archive orchid").IsFocused);
            Press(window, PhysicalKey.Tab);
            Assert.True(window.FindControl<ScrollViewer>("Profile")!.IsKeyboardFocusWithin);
            for (var step = 0; step < 3; step++)
            {
                window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.Shift);
                window.KeyReleaseQwerty(PhysicalKey.Tab, RawInputModifiers.Shift);
            }
            ChooseMenuItem(window, edit, "Edit notes", keyboard: true);
            var editor = Assert.Single(window.OwnedWindows);
            editor.UpdateLayout();
            var draft = Assert.Single(editor.GetVisualDescendants().OfType<TextBox>());
            Assert.True(draft.IsFocused);
            Assert.Equal(plant.Notes, draft.Text);
            Assert.Contains(editor.GetVisualDescendants().OfType<TextBlock>(),
                t => t.IsEffectivelyVisible && t.Text == plant.Name);
            var label = ControlAutomationPeer.CreatePeerForElement(draft)!.GetName();
            Assert.Contains("Notes", label);
            Assert.Contains($"#{plant.Id}", label);
            draft.CaretIndex = plant.Notes.Length;
            Press(editor, PhysicalKey.Enter);
            Assert.Equal(plant.Notes + Environment.NewLine, draft.Text);
            Assert.Contains(plant.Notes, ProfileText(window));
            if (useEscape)
            {
                editor.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
                window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            }
            else
                Click(editor, VisibleButton(editor, "Cancel"));
            await Task.Yield();

            Assert.Empty(window.OwnedWindows);
            Assert.True(edit.IsFocused);
            Assert.Contains(plant.Notes, ProfileText(window));
            Assert.Equal(plant, new OrchidStore(path).List()[1]);
        }, "Vanda", "Vanda");

    [Theory]
    [InlineData("", "Léa's pot\nBlue, chipped.")]
    [InlineData("Blue pot", "White pot")]
    [InlineData("Blue pot", "")]
    public Task SavingNotesUpdatesTheProfileAndKeepsTheFilteredSelection(string initial, string notes) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plants = store.List();
            store.SaveNotes(plants[2].Id, initial);
            await WaitForFeedback(window, window.Show);
            var list = window.FindControl<ListBox>("OrchidList")!;
            window.FindControl<TextBox>("SearchInput")!.Text = "van";
            window.UpdateLayout();
            Click(window, list.ContainerFromIndex(1)!);
            Press(window, PhysicalKey.Enter);
            ClickProfileAction(window, "Edit notes");
            var editor = Assert.Single(window.OwnedWindows);
            editor.UpdateLayout();
            var draft = Assert.Single(editor.GetVisualDescendants().OfType<TextBox>());
            Assert.Equal(initial, draft.Text);
            draft.Text = notes;
            Press(editor, PhysicalKey.Tab);
            Assert.True(VisibleButton(editor, "Save changes").IsFocused);
            await SubmitEditor(editor);
            window.UpdateLayout();

            var updated = plants[2] with { Notes = notes };
            AssertProfile(window, updated);
            Assert.Contains(notes.Length == 0 ? "No notes yet." : notes, ProfileText(window));
            Assert.True(VisibleButton(window, "Edit details").IsFocused);
            ReturnToResults(window);
            Assert.Equal([plants[0], updated], list.Items.Cast<Orchid>());
            Assert.Equal(updated, list.SelectedItem);
            Assert.True(list.ContainerFromItem(updated)!.IsFocused);
            Assert.Equal([plants[0], plants[1], updated], new OrchidStore(path).List());
        }, "Vanda", "Cattleya", "Vanda");

    [Fact]
    public Task PendingNotesCannotBeDismissedOrSubmittedTwice() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var editor = await OpenNotes(window);
            var draft = Assert.Single(editor.GetVisualDescendants().OfType<TextBox>());
            draft.Text = "Blue pot";
            var save = VisibleButton(editor, "Save changes");
            save.Focus();
            var settings = new SqliteConnectionStringBuilder { DataSource = path, Pooling = false };
            using var connection = new SqliteConnection(settings.ToString());
            connection.Open();
            using var transaction = connection.BeginTransaction();
            var saving = SubmitEditor(editor);
            Assert.False(save.IsEffectivelyEnabled);
            Assert.False(draft.IsEffectivelyEnabled);
            Assert.Contains("No notes yet.", ProfileText(window));
            editor.Close();
            Assert.Same(editor, Assert.Single(window.OwnedWindows));
            transaction.Rollback();
            await saving;

            Assert.Contains("Blue pot", ProfileText(window));
            Assert.Equal("Blue pot", Assert.Single(new OrchidStore(path).List()).Notes);
        }, "Vanda");

    [Theory]
    [InlineData(true, "try again")]
    [InlineData(false, "reopen")]
    public Task FailedNotesSaveKeepsDraftAndSavedProfileUntilRetry(bool offline, string nextStep) =>
        CheckProfileRetry(offline, nextStep, OpenNotes, (store, id) => store.SaveNotes(id, "Blue pot"), plant => plant.Notes);

    [Theory]
    [InlineData(true, "try again")]
    [InlineData(false, "reopen")]
    public Task FailedSellerSaveKeepsDraftAndSavedProfileUntilRetry(bool offline, string nextStep) =>
        CheckProfileRetry(offline, nextStep, OpenSeller, (store, id) => store.SaveSeller(id, "Blue pot"), plant => plant.Seller);

    [Theory]
    [InlineData(true, "try again")]
    [InlineData(false, "reopen")]
    public Task FailedPriceSaveKeepsDraftAndSavedProfileUntilRetry(bool offline, string nextStep) =>
        CheckProfileRetry(offline, nextStep, OpenPrice, (store, id) => store.SavePurchasePrice(id, 500),
            plant => $"€{plant.PurchasePriceText}", "€5.00", "12,50", "€12.50");

    [Theory]
    [InlineData(true, "try again")]
    [InlineData(false, "reopen")]
    public Task FailedDateSaveKeepsDraftAndSavedProfileUntilRetry(bool offline, string nextStep) =>
        CheckProfileRetry(offline, nextStep, OpenDate, (store, id) => store.SaveAcquisitionDate(id, "2022"),
            plant => plant.AcquisitionDateText!, "2022", "2023-03", "March 2023");

    private static Task CheckProfileRetry(bool offline, string nextStep, Func<MainWindow, Task<Window>> open,
        Action<OrchidStore, long> seed, Func<Orchid, string> read,
        string original = "Blue pot", string replacement = "White pot", string expected = "White pot") =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            seed(store, Assert.Single(store.List()).Id);
            var editor = await open(window);
            var draft = Assert.Single(editor.GetVisualDescendants().OfType<TextBox>());
            draft.Text = replacement;
            await FailProfileSave(editor, draft, path, offline, nextStep);
            Assert.True(draft.IsFocused);
            Assert.Equal(replacement, draft.Text);
            Assert.Contains(original, ProfileText(window));

            Assert.Equal(original, read(Assert.Single(store.List())));
            VisibleButton(editor, "Save changes").Focus();
            await SubmitEditor(editor);
            Assert.Contains(expected, ProfileText(window));
            Assert.Equal(expected, read(Assert.Single(store.List())));
        }, "Vanda");

    private static async Task FailProfileSave(Window editor, Control draft, string path, bool offline, string nextStep,
        string action = "Save changes")
    {
        File.Move(path, path + ".original");
        if (offline)
            Directory.CreateDirectory(path);
        else
            _ = new OrchidStore(path);

        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        draft.PropertyChanged += (_, change) =>
        {
            if (change.Property == Control.IsEffectivelyEnabledProperty && draft.IsEffectivelyEnabled)
                ready.TrySetResult();
        };
        Click(editor, VisibleButton(editor, action));
        await ready.Task.WaitAsync(TimeSpan.FromSeconds(5));
        editor.UpdateLayout();
        var feedback = ControlAutomationPeer.CreatePeerForElement(draft)!.GetHelpText();
        Assert.Contains(nextStep, feedback, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(editor.GetVisualDescendants().OfType<TextBlock>(),
            t => t.IsEffectivelyVisible && t.Text == feedback);

        if (offline)
            Directory.Delete(path);
        else
            File.Delete(path);
        File.Move(path + ".original", path);
    }

    private static IEnumerable<string?> ProfileText(MainWindow window) =>
        window.FindControl<StackPanel>("ProfileFields")!.GetVisualDescendants().OfType<TextBlock>()
            .Where(t => t.IsEffectivelyVisible).Select(t => t.Text);

    private static IEnumerable<Button> VisibleClearButtons(Window window) =>
        window.GetVisualDescendants().OfType<Button>()
            .Where(b => b.IsEffectivelyVisible && AutomationProperties.GetName(b) == "Clear search");

    private static TextBox OpenAdd(MainWindow window)
    {
        window.UpdateLayout();
        Click(window, VisibleButton(window, "Add orchid"));
        var name = window.FindControl<TextBox>("NameInput")!;
        Assert.True(name.IsFocused);
        return name;
    }

    private static Button VisibleButton(Window window, string label) =>
        Assert.Single(window.GetVisualDescendants().OfType<Button>(),
            b => b.IsEffectivelyVisible && Equals(b.Content, label));

    private static (ScrollBar Bar, Thumb Thumb) ListScrollbar(ListBox list)
    {
        var bar = Assert.Single(list.GetVisualDescendants().OfType<ScrollBar>(), b => b.IsEffectivelyVisible);
        return (bar, Assert.Single(bar.GetVisualDescendants().OfType<Thumb>()));
    }

    private static void Click(TopLevel window, Control target)
    {
        var center = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), window)!.Value;
        window.MouseDown(center, MouseButton.Left);
        window.MouseUp(center, MouseButton.Left);
        window.UpdateLayout();
    }

    private static void Press(TopLevel window, PhysicalKey key)
    {
        window.KeyPressQwerty(key, RawInputModifiers.None);
        window.KeyReleaseQwerty(key, RawInputModifiers.None);
        window.UpdateLayout();
    }

    private static void ReturnToResults(MainWindow window)
    {
        var heading = window.FindControl<Panel>("ProfileHeading")!;
        if (!heading.IsFocused)
        {
            // After a dialog the action has focus. Re-enter the heading from the selected row.
            var list = window.FindControl<ListBox>("OrchidList")!;
            Click(window, list.ContainerFromIndex(list.SelectedIndex)!);
            Press(window, PhysicalKey.Enter);
        }
        Assert.True(heading.IsFocused);
        Press(window, PhysicalKey.Enter);
    }

    private static void AssertFocusedHeading(MainWindow window, Orchid plant)
    {
        var profile = window.FindControl<ScrollViewer>("Profile")!;
        var heading = Assert.Single(profile.GetVisualDescendants().OfType<Control>(), c => c.IsFocused);
        var labels = heading.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible);
        // The badge travels with the ID visually but is not part of the spoken heading.
        Assert.Equal([plant.Name, $"#{plant.Id}", plant.Classification.ToString()], labels.Select(t => t.Text));
        var peer = ControlAutomationPeer.CreatePeerForElement(heading)!;
        Assert.Equal(1, peer.GetHeadingLevel());
        Assert.Equal($"{plant.Name}, ID {plant.Id}", peer.GetName());
    }

    private static void AssertProfile(MainWindow window, Orchid plant)
    {
        var list = window.FindControl<ListBox>("OrchidList")!;
        Assert.True(list.IsEffectivelyVisible);
        Assert.Equal(plant.Id, Assert.IsType<Orchid>(list.SelectedItem).Id);
        var labels = ProfileText(window).ToArray();
        Assert.Contains(plant.Name, labels);
        Assert.Equal([$"#{plant.Id}"], labels.Where(t => t?.StartsWith('#') == true));
    }

    [Fact]
    public Task RenameOpensWithTheSelectedPlantsNameAndId() => InCollectionWindow(window =>
    {
        var list = window.FindControl<ListBox>("OrchidList")!;
        // The hidden profile's scroll presenter is not realized until the first selection.
        var edit = window.FindControl<DropDownButton>("EditDetailsAction")!;
        Assert.False(edit.IsEffectivelyEnabled);

        list.SelectedIndex = 1;
        window.UpdateLayout();
        Assert.Same(edit, VisibleButton(window, "Edit details"));
        var plant = Assert.IsType<Orchid>(list.SelectedItem);
        Assert.True(edit.IsEffectivelyEnabled && edit.IsEffectivelyVisible);
        edit.Focus(NavigationMethod.Tab);
        ChooseMenuItem(window, edit, "Rename", keyboard: true);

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
            await SubmitEditor(editor);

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
            await SubmitEditor(editor);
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
            var saving = SubmitEditor(editor);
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
        Press(window, PhysicalKey.Tab);
        Assert.True(window.FindControl<Thumb>("Divider")!.IsFocused);
        Press(window, PhysicalKey.Tab);
        ChooseMenuItem(window, VisibleButton(window, "Edit details"), "Rename", keyboard: true);
        var editor = Assert.Single(window.OwnedWindows);
        editor.UpdateLayout();
        return editor;
    }

    private static async Task SubmitEditor(Window editor)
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
                window.FindControl<TextBox>("SearchInput")!.Text = "mil";
                input.Text = "Vanda";
            }

            // Make the disposable database inaccessible without relying on OS-specific permissions.
            File.Move(path, path + ".offline");
            Directory.CreateDirectory(path);
            if (saving)
            {
                await WaitForAdd(input, () => window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None));
                Assert.Equal("Vanda", input.Text);
                Assert.True(input.IsFocused);
            }
            else
            {
                await WaitForFeedback(window, window.Show);
                Assert.False(input.IsEffectivelyEnabled);
                Assert.False(VisibleButton(window, "More").IsEffectivelyEnabled);
            }

            var feedback = window.FindControl<TextBlock>("Message")!.Text;
            Assert.Contains(nextStep, feedback, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("SQLite", feedback, StringComparison.OrdinalIgnoreCase);
            var list = window.FindControl<ListBox>("OrchidList")!;
            Assert.Empty(list.Items);
            if (saving)
            {
                var search = window.FindControl<TextBox>("SearchInput")!;
                Assert.Equal("mil", search.Text);
                Directory.Delete(path);
                File.Move(path + ".offline", path);
                Assert.Empty(new OrchidStore(path).List());
                // Keep the retry pending until the repeated Enter has been delivered.
                var settings = new SqliteConnectionStringBuilder { DataSource = path, Pooling = false };
                using var connection = new SqliteConnection(settings.ToString());
                connection.Open();
                using var transaction = connection.BeginTransaction();
                var retry = WaitForAdd(input, () => Press(window, PhysicalKey.Enter));
                var pending = ControlAutomationPeer.CreatePeerForElement(input)!.GetHelpText();
                Assert.False(VisibleButton(window, "Add orchid").IsEffectivelyEnabled);
                Press(window, PhysicalKey.Enter);
                transaction.Rollback();
                await retry;
                var added = Assert.Single(new OrchidStore(path).List());
                Assert.Equal("Vanda", added.Name);
                Assert.Equal(added, Assert.Single(list.Items));
                Assert.True(string.IsNullOrEmpty(search.Text));
                Assert.True(input.IsFocused);
                Assert.Equal("Saving…", pending);
                Assert.Equal($"Added {added.Name} #{added.Id}.", ControlAutomationPeer.CreatePeerForElement(input)!.GetHelpText());
                Assert.True(VisibleButton(window, "Done").IsEffectivelyEnabled);
            }
        });

    private static void AssertReadable(Color text, Color surface) => AssertContrast(text, surface, 4.5);

    private static void AssertContrast(Color text, Color surface, double minimum)
    {
        var ratio = (Luminance(text) + 0.05) / (Luminance(surface) + 0.05);
        var contrast = Math.Max(ratio, 1 / ratio);
        Assert.True(contrast >= minimum, $"Contrast {contrast:F2}:1 for {text} on {surface}");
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

    private static async Task WaitForAdd(TextBox input, Action submit)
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

    private static async Task CloseCollection(MainWindow window)
    {
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        window.Closed += (_, _) => closed.TrySetResult();
        window.Close();
        // A single close request finishes asynchronously while history is loading.
        if (window.IsVisible)
            await closed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(window.IsVisible, "The collection window refused to close after the test.");
    }

    private static Task WithIsolatedCollection(Func<MainWindow, string, Task> check, params string[] names) =>
        WithIsolatedCollection(typeof(App), check, names);

    private static async Task WithIsolatedCollection(Type entryPoint, Func<MainWindow, string, Task> check, params string[] names)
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
