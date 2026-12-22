using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.VisualTree;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Orchideskit.Tests;

public sealed partial class CollectionWindowTests
{
    [Fact]
    public Task ClosingDuringHistoryReadsKeepsTheCollectionUntilTheyFinish() =>
        WithIsolatedCollection(async (window, path) =>
        {
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            window.Closed += (_, _) => closed.TrySetResult();
            var settings = new SqliteConnectionStringBuilder { DataSource = path, Pooling = false };
            using (var connection = new SqliteConnection(settings.ToString()))
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = "BEGIN EXCLUSIVE";
                command.ExecuteNonQuery();
                var list = window.FindControl<ListBox>("OrchidList")!;
                Click(window, list.ContainerFromIndex(0)!);
                Press(window, PhysicalKey.ArrowDown);
                Assert.Equal(1, list.SelectedIndex);
                Assert.Equal("Opening history…", window.FindControl<TextBlock>("TimelineMessage")!.Text);
                window.Close();
                Assert.False(closed.Task.IsCompleted);
                Assert.Throws<IOException>(() => File.Open(path + "-lock", FileMode.Open, FileAccess.ReadWrite, FileShare.None).Dispose());
            }
            await closed.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.False(window.IsVisible);
            using var lease = File.Open(path + "-lock", FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }, "Vanda", "Vanda");

    [Fact]
    public Task WorkspaceTimelineFollowsOnlyTheSelectedDuplicate() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var basket = store.Add("Vanda Blue");
            var chipped = store.Add(basket.Name);
            store.SaveNotes(chipped.Id, "Small chip in the blue pot.");
            store.SaveEvent(chipped.Id, new(null, "General note", null, "New roots"));
            store.SaveEvent(chipped.Id, new(null, "Bloom", "2025-05-12", "Three flowers"));
            store.SaveEvent(chipped.Id, new(null, "Fertilizing", "2024-09", "Half strength", "Orchid Grow"));
            store.SaveEvent(chipped.Id, new(null, "Repotting", "2023", "Fresh bark"));
            store.SaveEvent(basket.Id, new(null, "Bloom", "2024", "One flower"));

            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            var list = window.FindControl<ListBox>("OrchidList")!;
            Click(window, list.ContainerFromIndex(0)!);
            Assert.Contains($"#{chipped.Id}", ProfileText(window));
            Assert.Contains("Small chip in the blue pot.", ProfileText(window));
            var timeline = await LoadedTimeline(window);
            Assert.Contains("Three flowers", EventLabels(timeline));
            Assert.DoesNotContain("Three flowers", ProfileText(window));
            Assert.Equal(["Bloom", "12 May 2025", "Three flowers", "Fertilizing", "September 2024",
                "Orchid Grow", "Half strength", "Repotting", "2023", "Fresh bark",
                "General note", "Date unknown", "New roots"], EventLabels(timeline));

            Press(window, PhysicalKey.ArrowDown);
            Assert.Contains($"#{basket.Id}", ProfileText(window));
            Assert.DoesNotContain("Three flowers", EventLabels(timeline));
            Assert.Equal(["Bloom", "2024", "One flower"], EventLabels(await LoadedTimeline(window)));
            Press(window, PhysicalKey.ArrowUp);
            Press(window, PhysicalKey.ArrowDown);
            Assert.Equal(["Bloom", "2024", "One flower"], EventLabels(await LoadedTimeline(window)));
            Assert.True(list.IsKeyboardFocusWithin);
            Assert.Empty(window.OwnedWindows);
        });

    [Fact]
    public Task AccessibleTimelineIdentifiesEachDuplicateByNameAndId() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var plants = new OrchidStore(path).List();
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            Click(window, window.FindControl<ListBox>("OrchidList")!.ContainerFromIndex(0)!);
            var timeline = await LoadedTimeline(window);
            var peer = ControlAutomationPeer.CreatePeerForElement(timeline)!;
            Assert.Equal($"Events for Vanda Blue, ID {plants[0].Id}", peer.GetName());
            Press(window, PhysicalKey.ArrowDown);
            Assert.Equal($"Events for Vanda Blue, ID {plants[1].Id}", peer.GetName());
        }, "Vanda Blue", "Vanda Blue");

    [Fact]
    public Task ClosingHistoryReplacesTheEmptyTimelineWithTheSavedEvent() =>
        WithIsolatedCollection(async (window, _) =>
        {
            var history = await OpenProfileEditor(window, "History");
            await LoadedHistory(history);
            Assert.Empty((await LoadedTimeline(window)).Items);
            var message = window.FindControl<TextBlock>("TimelineMessage")!;
            Assert.True(message.IsEffectivelyVisible);
            Assert.Equal("No events yet.", message.Text);
            var editor = OpenEvent(history, VisibleButton(history, "Add event"));
            editor.FindControl<ComboBox>("Kind")!.SelectedItem = "Bloom";
            editor.FindControl<TextBox>("DateInput")!.Text = "2024";
            editor.FindControl<TextBox>("NoteInput")!.Text = "First flowers";
            VisibleButton(editor, "Save changes").Focus();
            await SubmitEditor(editor);
            await LoadedHistory(history);
            Click(history, VisibleButton(history, "Close"));
            await Task.Yield();
            Assert.True(VisibleButton(window, "History").IsFocused);
            Assert.Equal(["Bloom", "2024", "First flowers"], EventLabels(await LoadedTimeline(window)));
            Assert.False(message.IsEffectivelyVisible);
        }, "Vanda");

    [Theory]
    [InlineData(720)]
    [InlineData(1600)]
    public Task TimelineFocusOutlineClearsTheReadingArea(int width) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plant = store.Add("Vanda Blue");
            store.SaveEvent(plant.Id, new(null, "Bloom", "2024", string.Concat(Enumerable.Repeat("Petals\n", 70))));
            window.Width = width;
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            Click(window, window.FindControl<ListBox>("OrchidList")!.ContainerFromIndex(0)!);
            await LoadedTimeline(window);
            VisibleButton(window, "Archive orchid").Focus(NavigationMethod.Tab);
            Press(window, PhysicalKey.Tab);
            Press(window, PhysicalKey.PageDown);
            var profile = window.FindControl<ScrollViewer>("Profile")!;
            Assert.True(profile.IsFocused && profile.Offset.Y > 0);
            var layer = AdornerLayer.GetAdornerLayer(profile)!;
            var marker = Assert.Single(layer.Children, c => AdornerLayer.GetAdornedElement(c) == profile);
            Assert.True(marker.IsEffectivelyVisible);
            var corner = marker.TranslatePoint(default, profile)!.Value;
            Assert.InRange(corner.X, -8, -4);
            Assert.InRange(corner.Y, -8, -4);
            Assert.True(marker.Bounds.Height + corner.Y > profile.Bounds.Height);
            var surface = ColorOf(window.FindControl<Border>("ProfileSurface")!.Background);
            AssertContrast(Composite(Assert.IsType<Border>(marker).BorderBrush, surface), surface, 3);
            Assert.False(AdornerLayer.GetIsClipEnabled(marker));
        });

    [Fact]
    public Task UnavailableTimelineClearsOldEventsAndRecoversThroughHistory() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plants = store.List();
            store.SaveEvent(plants[0].Id, new(null, "Bloom", null, "Old flowers"));
            store.SaveEvent(plants[1].Id, new(null, "Division", null, "New division"));
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            var list = window.FindControl<ListBox>("OrchidList")!;
            Click(window, list.ContainerFromIndex(0)!);
            Assert.Contains("Old flowers", EventLabels(await LoadedTimeline(window)));
            File.Move(path, path + ".original");
            Directory.CreateDirectory(path);
            Press(window, PhysicalKey.ArrowDown);
            Assert.Empty((await LoadedTimeline(window)).Items);
            var error = window.FindControl<TextBlock>("TimelineMessage")!;
            Assert.True(error.IsEffectivelyVisible);
            Assert.Contains("reopen History", error.Text);
            Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(error));
            Assert.True(list.IsKeyboardFocusWithin);
            Directory.Delete(path);
            File.Move(path + ".original", path);
            Click(window, VisibleButton(window, "History"));
            var dialog = Assert.Single(window.OwnedWindows);
            await LoadedHistory(dialog);
            Click(dialog, VisibleButton(dialog, "Close"));
            await Task.Yield();
            Assert.Equal(["Division", "Date unknown", "New division"], EventLabels(await LoadedTimeline(window)));
        }, "Vanda", "Vanda");

    [Theory]
    [InlineData(720, 600, false)]
    [InlineData(1280, 800, false)]
    [InlineData(1600, 900, true)]
    [InlineData(1920, 1080, true)]
    public Task HistoryFollowsNotesOrScrollsBesideTheProfile(int width, int height, bool wide) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plant = store.Add("Vanda Blue");
            store.SaveNotes(plant.Id, string.Concat(Enumerable.Repeat("Blue pot\n", 65)) + "End of notes");
            for (var i = 1; i <= 30; i++)
                store.SaveEvent(plant.Id, new(null, "Bloom", "2024", $"Flower {i}"));
            window.Width = width;
            window.Height = height;
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            Click(window, window.FindControl<ListBox>("OrchidList")!.ContainerFromIndex(0)!);
            var timeline = await LoadedTimeline(window);
            Assert.Equal(30, timeline.ItemCount);
            var profile = window.FindControl<ScrollViewer>("Profile")!;
            var notes = window.FindControl<Border>("NotesSection")!;
            var heading = window.FindControl<Control>("ProfileHeading")!;
            var history = window.FindControl<Border>("HistorySection")!;
            Rect Bounds(Control c) => new(c.TranslatePoint(default, profile)!.Value, c.Bounds.Size);
            var identity = Bounds(heading);
            Assert.Equal(new Size(width, height), window.ClientSize);
            if (wide)
            {
                Assert.True(Bounds(history).Left > Bounds(notes).Right, $"{Bounds(history)} beside {Bounds(notes)}");
                Assert.InRange(Bounds(history).Left / profile.Viewport.Width, .37, .43);
                Assert.InRange(Bounds(history).Top, 0, identity.Bottom);
            }
            else
            {
                Assert.True(Bounds(history).Top > Bounds(notes).Bottom);
                Assert.Equal(Bounds(notes).Left, Bounds(history).Left);
            }

            VisibleButton(window, "Archive orchid").Focus(NavigationMethod.Tab);
            Press(window, PhysicalKey.Tab);
            var scroller = Assert.IsType<ScrollViewer>(window.FocusManager!.GetFocusedElement());
            Assert.True(scroller.ScrollBarMaximum.Y > 0);
            void PageToEnd(ScrollViewer view)
            {
                for (var i = 0; i < 20 && view.Offset.Y < view.ScrollBarMaximum.Y; i++)
                    Press(window, PhysicalKey.PageDown);
                Assert.Equal(view.ScrollBarMaximum.Y, view.Offset.Y);
            }
            PageToEnd(scroller);
            Assert.True(scroller.Offset.Y > 0);
            if (wide)
            {
                Assert.InRange(Bounds(notes).Bottom, 1, profile.Viewport.Height);
                scroller.ScrollToHome();
                Press(window, PhysicalKey.Tab);
                Assert.True(profile.IsFocused);
                PageToEnd(profile);
                Assert.Equal(identity, Bounds(heading));
            }
            var last = Bounds(timeline.ContainerFromIndex(29)!);
            Assert.InRange(last.Top, 0, profile.Viewport.Height - last.Height);
        });

    [Theory]
    [InlineData("window")]
    [InlineData("divider")]
    [InlineData("text")]
    public Task ResizingKeepsTheSameEventInViewAcrossBothLayouts(string change) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plant = store.Add("Vanda Blue");
            for (var i = 1; i <= 40; i++)
                store.SaveEvent(plant.Id, new(null, "Bloom", "2024", i == 20 ? "First double spike" :
                    $"Bloom {i}. Several buds opened on the same day. The oldest flowers are still in good condition."));
            window.Width = 1600;
            await WaitForFeedback(window, window.Show);
            var workspace = window.FindControl<Grid>("Workspace")!;
            workspace.Width = 1440;
            var list = window.FindControl<ListBox>("OrchidList")!;
            window.FindControl<TextBox>("SearchInput")!.Text = "blue";
            window.UpdateLayout();
            Click(window, list.ContainerFromIndex(0)!);
            var timeline = await LoadedTimeline(window);
            var profile = window.FindControl<ScrollViewer>("Profile")!;
            var divider = window.FindControl<Thumb>("Divider")!;
            var notes = window.FindControl<Border>("NotesSection")!;
            var marker = timeline.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == "First double spike");
            Point Position(Control c) => c.TranslatePoint(default, profile)!.Value;
            var focus = change == "divider" ? (Control)divider : profile;
            focus.Focus(NavigationMethod.Tab);
            Assert.True(Position(marker).Y > profile.Viewport.Height);
            profile.Offset = new Vector(0, Position(marker).Y - 80);
            window.UpdateLayout();
            Assert.InRange(profile.Offset.Y, 500, profile.ScrollBarMaximum.Y - 500);
            CheckPosition(wide: true);
            Resize(wide: false);
            Resize(wide: true);

            void Resize(bool wide)
            {
                if (change == "divider")
                    Press(window, wide ? PhysicalKey.Home : PhysicalKey.End);
                else if (change == "text")
                    window.FontSize = wide ? 15 : 18;
                else
                    workspace.Width = wide ? 1440 : 720;
                window.UpdateLayout();
                CheckPosition(wide);
            }

            void CheckPosition(bool wide)
            {
                Assert.Equal(wide, Position(timeline).X > Position(notes).X + notes.Bounds.Width);
                Assert.Equal(plant.Id, Assert.IsType<Orchid>(list.SelectedItem).Id);
                Assert.Equal("blue", window.FindControl<TextBox>("SearchInput")!.Text);
                Assert.True(focus.IsFocused);
                Assert.InRange(Position(marker).Y, 0, profile.Viewport.Height - marker.Bounds.Height);
                Assert.InRange(Position(marker).Y, 40, 120);
            }
        });

    private static string[] EventLabels(ItemsControl timeline) =>
        timeline.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible)
            .Select(t => t.Text!).ToArray();

    private static async Task<ItemsControl> LoadedTimeline(MainWindow window)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var message = window.FindControl<TextBlock>("TimelineMessage")!;
        while (message.Text == "Opening history…")
            await Task.Delay(10, timeout.Token);
        window.UpdateLayout();
        return window.FindControl<ItemsControl>("Timeline")!;
    }
}
