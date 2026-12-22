using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Orchideskit.Tests;

public sealed partial class CollectionWindowTests
{
    [Theory]
    [InlineData("Bloom", "")]
    [InlineData("Repotting", "")]
    [InlineData("Division", "")]
    [InlineData("General note", "")]
    [InlineData("Fertilizing", "Orchid Grow")]
    public Task AddEventFromTimelineSavesOnlyForTheSelectedDuplicate(string kind, string fertilizer) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var plants = new OrchidStore(path).List();
            var chosen = plants[1];
            await WaitForFeedback(window, window.Show);
            var search = window.FindControl<TextBox>("SearchInput")!;
            search.Text = "Blue";
            window.UpdateLayout();
            Click(window, window.FindControl<ListBox>("OrchidList")!.ContainerFromIndex(1)!);
            Assert.Empty((await LoadedTimeline(window)).Items);
            var add = VisibleButton(window, "Add event");
            Assert.Equal("Add event", ControlAutomationPeer.CreatePeerForElement(add)!.GetName());
            var editor = OpenEvent(window, add);
            Assert.Equal("Add event", editor.Title);
            var labels = editor.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible);
            Assert.Contains(labels, t => t.Text == chosen.Name);
            Assert.Contains(labels, t => t.Text == $"#{chosen.Id}");
            var type = editor.FindControl<ComboBox>("Kind")!;
            Assert.True(type.IsKeyboardFocusWithin);
            type.SelectedItem = kind;
            editor.FindControl<TextBox>("DateInput")!.Text = "2025-09";
            if (fertilizer.Length > 0)
                editor.FindControl<TextBox>("FertilizerInput")!.Text = fertilizer;
            editor.FindControl<TextBox>("NoteInput")!.Text = "Blue pot";
            VisibleButton(editor, "Save changes").Focus();
            await SubmitEditor(editor);
            var timeline = await LoadedTimeline(window);
            Assert.True(add.IsFocused);
            AssertProfile(window, chosen);
            Assert.Equal("Blue", search.Text);
            var reopened = new OrchidStore(path);
            var saved = Assert.Single(reopened.History(chosen.Id));
            Assert.Equal(new HistoryEntry(saved.EventId, kind, "2025-09", "Blue pot", fertilizer), saved);
            Assert.Equal(saved, Assert.Single(timeline.Items));
            Assert.Empty(reopened.History(plants[0].Id));
        }, "Vanda Blue", "Vanda Blue");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task TimelineAddEventShowsRestoredFocusWithoutKeyboardAdorner(bool dark) =>
        WithIsolatedCollection(async (window, _) =>
        {
            window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            window.Width = 1600;
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            Click(window, window.FindControl<ListBox>("OrchidList")!.ContainerFromIndex(0)!);
            await LoadedTimeline(window);
            var add = VisibleButton(window, "Add event");
            var face = Assert.IsType<ContentPresenter>(add.Presenter);
            var resting = face.BoxShadow;
            // Windows can restore owner focus before the editor's Tab focus request.
            Assert.True(add.Focus());
            window.UpdateLayout();
            Assert.DoesNotContain(AdornerLayer.GetAdornerLayer(add)!.Children, c => AdornerLayer.GetAdornedElement(c) == add);
            Assert.NotEqual(resting, face.BoxShadow);
            Assert.False(add.ClipToBounds);
            Assert.False(face.ClipToBounds);
            var outline = face.BoxShadow[0];
            var surface = window.FindControl<Border>("ProfileSurface")!;
            AssertContrast(outline.Color, ColorOf(surface.Background), 3);
            var profile = window.FindControl<ScrollViewer>("Profile")!;
            Assert.True(add.TranslatePoint(default, profile)!.Value.Y >= outline.Spread);
            Press(window, PhysicalKey.Tab);
            Assert.Equal(resting, face.BoxShadow);
        }, "Vanda");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task TimelineConfirmsOneSaveEvenWhenRefreshFails(bool failRefresh) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plant = Assert.Single(store.List());
            store.SaveNotes(plant.Id, string.Concat(Enumerable.Repeat("Long notes\n", 30)));
            window.Width = window.MinWidth;
            window.Height = window.MinHeight;
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            Click(window, window.FindControl<ListBox>("OrchidList")!.ContainerFromIndex(0)!);
            await LoadedTimeline(window);
            var add = VisibleButton(window, "Add event");
            var profile = window.FindControl<ScrollViewer>("Profile")!;
            var message = window.FindControl<TextBlock>("TimelineMessage")!;
            double Bottom(Control c) => c.TranslatePoint(new Point(0, c.Bounds.Height), profile)!.Value.Y;
            Assert.True(Bottom(add) > profile.Viewport.Height);
            profile.Offset = new Vector(0, Bottom(add) - profile.Viewport.Height + 4);
            window.UpdateLayout();
            Assert.InRange(Bottom(add), profile.Viewport.Height - 5, profile.Viewport.Height);
            Assert.True(Bottom(message) > profile.Viewport.Height);
            var editor = OpenEvent(window, add);
            var kind = editor.FindControl<ComboBox>("Kind")!;
            kind.SelectedItem = "Bloom";
            editor.FindControl<TextBox>("NoteInput")!.Text = "Three flowers";
            await FailProfileSave(editor, kind, path, offline: true, "try again");
            Assert.Empty(new OrchidStore(path).History(plant.Id));
            Assert.Equal("Three flowers", editor.FindControl<TextBox>("NoteInput")!.Text);
            var save = VisibleButton(editor, "Save changes");
            save.Focus();
            Task saving;
            using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString()))
            {
                connection.Open();
                using var transaction = connection.BeginTransaction();
                saving = SubmitEditor(editor);
                Assert.False(save.IsEffectivelyEnabled);
                Click(editor, save);
                editor.Close();
                Assert.True(editor.IsVisible);
                if (failRefresh)
                {
                    editor.Closing += (_, _) =>
                    {
                        File.Move(path, path + ".saved");
                        Directory.CreateDirectory(path);
                    };
                }
                transaction.Rollback();
            }
            await saving;
            var timeline = await LoadedTimeline(window);
            Assert.Equal(failRefresh, timeline.ItemCount == 0);
            Assert.Contains("saved", message.Text);
            Assert.Contains($"#{plant.Id}", message.Text);
            Assert.Equal(message.Text, ControlAutomationPeer.CreatePeerForElement(add)!.GetHelpText());
            Assert.True(add.IsFocused);
            Assert.InRange(Bottom(add), add.Bounds.Height, profile.Viewport.Height);
            Assert.InRange(Bottom(message), message.Bounds.Height, profile.Viewport.Height);
            if (failRefresh)
            {
                Assert.Empty(timeline.Items);
                Assert.Contains("History", message.Text);
                Directory.Delete(path);
                File.Move(path + ".saved", path);
                profile.ScrollToHome();
                window.UpdateLayout();
                Click(window, VisibleButton(window, "History"));
                var history = Assert.Single(window.OwnedWindows);
                Assert.Single((await LoadedHistory(history)).Items);
                Click(history, VisibleButton(history, "Close"));
                await Task.Yield();
                await LoadedTimeline(window);
                Assert.False(message.IsEffectivelyVisible);
            }
            var saved = Assert.Single(new OrchidStore(path).History(plant.Id));
            Assert.Equal("Three flowers", saved.Note);
            Assert.Equal(saved, Assert.Single(timeline.Items));
        }, "Vanda");

    [Theory]
    [InlineData("", null)]
    [InlineData("2023", "2023")]
    [InlineData("2023-02", "2023-02")]
    [InlineData("2024-02-28", "2024-02-29")]
    public Task EventCalendarChangesOnlyAnExplicitlyAcceptedDate(string text, string? expected) =>
        WithIsolatedCollection(async (window, path) =>
        {
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            Click(window, window.FindControl<ListBox>("OrchidList")!.ContainerFromIndex(0)!);
            await LoadedTimeline(window);
            var editor = OpenEvent(window, VisibleButton(window, "Add event"));
            editor.FindControl<ComboBox>("Kind")!.SelectedItem = "Bloom";
            var date = editor.FindControl<TextBox>("DateInput")!;
            date.Text = text;
            date.Focus();
            Press(editor, PhysicalKey.Tab);
            var button = VisibleButton(editor, "Calendar");
            Assert.True(button.IsFocused);
            Assert.Equal("Event date calendar", ControlAutomationPeer.CreatePeerForElement(button)!.GetName());
            Press(editor, PhysicalKey.Enter);
            var (popup, calendar) = OpenCalendarPopup(button);
            Assert.True(calendar.IsKeyboardFocusWithin);
            Assert.Equal(DateTime.Today, calendar.DisplayDateEnd);
            Assert.Equal(text.Length == 10 ? new DateTime(2024, 2, 28) : (DateTime?)null, calendar.SelectedDate);
            Press(popup, text.Length == 10 ? PhysicalKey.ArrowRight : PhysicalKey.ArrowLeft);
            Assert.Equal(text, date.Text);
            if (text.Length == 10)
            {
                Press(popup, PhysicalKey.Tab);
                Press(popup, PhysicalKey.Enter);
            }
            else
                Press(popup, PhysicalKey.Escape);
            Assert.True(button.IsFocused);
            Assert.Equal(expected ?? "", date.Text);
            Press(editor, PhysicalKey.Tab);
            editor.KeyTextInput("Backdated");
            Press(editor, PhysicalKey.Tab);
            Assert.True(VisibleButton(editor, "Save changes").IsFocused);
            await SubmitEditor(editor);
            var store = new OrchidStore(path);
            var saved = Assert.Single(store.History(Assert.Single(store.List()).Id));
            Assert.Equal(expected, saved.Date);
            Assert.Equal("Backdated", saved.Note);
        }, "Vanda");

    [Fact]
    public Task TimelineRecordsPastDivisionWithoutRestoringMotherOrCreatingChildren() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var mother = store.List()[0];
            store.Archive(mother.Id, "Sold", "2024-06", "With basket");
            var plants = store.ListAll();
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            Click(window, VisibleButton(window, "Archive"));
            Click(window, window.FindControl<ListBox>("OrchidList")!.ContainerFromIndex(0)!);
            await LoadedTimeline(window);
            var editor = OpenEvent(window, VisibleButton(window, "Add event"));
            editor.FindControl<ComboBox>("Kind")!.SelectedItem = "Division";
            editor.UpdateLayout();
            Assert.DoesNotContain(editor.GetVisualDescendants().OfType<Button>(),
                b => b.IsEffectivelyVisible && Equals(b.Content, "Add child"));
            Assert.Contains(editor.GetVisualDescendants().OfType<TextBlock>(),
                t => t.IsEffectivelyVisible && t.Text?.Contains("History") == true);
            editor.FindControl<TextBox>("DateInput")!.Text = "2023";
            VisibleButton(editor, "Save changes").Focus();
            await SubmitEditor(editor);
            Assert.Equal(["Archived: Sold", "June 2024", "With basket", "Division", "2023"],
                EventLabels(await LoadedTimeline(window)));
            AssertProfile(window, mother);
            VisibleButton(window, "Restore orchid");
            var reopened = new OrchidStore(path);
            Assert.Equal(plants, reopened.ListAll());
            Assert.Empty(reopened.History(plants[1].Id));
        }, "Vanda", "Vanda");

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
