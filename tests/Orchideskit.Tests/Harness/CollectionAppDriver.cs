using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Xunit;
using static Orchideskit.Tests.Harness.HeadlessCollectionHarness;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    private CollectionAppDriver(MainWindow window, string dataDirectory, string databasePath)
    {
        Window = window;
        DataDirectory = dataDirectory;
        DatabasePath = databasePath;
    }

    public MainWindow Window { get; private set; }
    public string DataDirectory { get; }
    public string DatabasePath { get; }

    public OrchidStore OpenStore() => new(DatabasePath);

    public IReadOnlyList<Orchid> VisibleOrchids =>
        OrchidList.Items.Cast<Orchid>().ToArray();

    public Orchid? SelectedOrchid => OrchidList.SelectedItem as Orchid;
    public string? StatusMessage => Find<TextBlock>("Message").Text;
    public string? SearchMessage => Find<TextBlock>("SearchMessage").Text;
    public string? TimelineMessage => Find<TextBlock>("TimelineMessage").Text;
    public string? CurrentSection => Find<TextBlock>("CollectionTitle").Text;
    public bool ProfileHeadingFocused => Find<Control>("ProfileHeading").IsFocused;

    public IReadOnlyList<HistoryEntry> TimelineEntries =>
        Find<ItemsControl>("Timeline").Items.Cast<HistoryEntry>().ToArray();

    public string[] VisibleProfileText => VisibleText(Find<StackPanel>("ProfileFields"));

    public bool IsAddEnabled => Find<Border>("Entry").IsEnabled;
    public bool IsMoreEnabled => VisibleButton(Window, "More").IsEffectivelyEnabled;

    private ListBox OrchidList => Find<ListBox>("OrchidList");

    public static Task RunAsync(Func<CollectionAppDriver, Task> spec, params string[] initialOrchids) =>
        RunWithSetupAsync(path =>
        {
            var store = new OrchidStore(path);
            foreach (var name in initialOrchids)
                store.Add(name);
        }, spec);

    public static async Task RunWithSetupAsync(Action<string> seedDatabase, Func<CollectionAppDriver, Task> spec,
        Size? initialSize = null)
    {
        const string variable = "ORCHIDESKIT_DATA_DIR";
        var previous = Environment.GetEnvironmentVariable(variable);
        var directory = Directory.CreateTempSubdirectory("orchideskit-spec-");
        try
        {
            Environment.SetEnvironmentVariable(variable, directory.FullName);
            var databasePath = Path.Combine(directory.FullName, "collection.db");
            seedDatabase(databasePath);

            await using var session = HeadlessUnitTestSession.StartNew(typeof(App));
            await session.Dispatch(async () =>
            {
                var window = new MainWindow();
                var driver = new CollectionAppDriver(window, directory.FullName, databasePath);
                try
                {
                    if (initialSize is { } size)
                    {
                        window.Width = size.Width;
                        window.Height = size.Height;
                    }
                    await WaitForFeedback(window, window.Show);
                    window.UpdateLayout();
                    if (initialSize.HasValue)
                        Assert.Equal(initialSize.Value, window.Bounds.Size);
                    await spec(driver);
                }
                finally
                {
                    await CloseCollection(driver.Window);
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

    internal void AssertCollectionOpenBlocked(string expected)
    {
        Assert.False(IsAddEnabled);
        Assert.False(VisibleButton(Window, "Add orchid").IsEffectivelyEnabled);
        Assert.False(IsMoreEnabled);
        Assert.Empty(VisibleOrchids);
        Assert.True(CollectionLocked());
        Assert.Equal(expected, StatusMessage);
        Assert.Contains(expected, VisibleAnnouncements());
    }

    public Task ReopenAsync() => ReopenAsync(null);

    internal async Task ReopenAsync(Action<string>? whileClosed)
    {
        await CloseCollection(Window);
        if (whileClosed is not null)
        {
            Assert.False(CollectionLocked());
            whileClosed(DatabasePath);
        }
        var next = new MainWindow();
        Window = next;
        await WaitForFeedback(next, next.Show);
        next.UpdateLayout();
    }

    public async Task AddOrchidAsync(string name)
    {
        var input = OpenAddRowIfHidden();
        input.Text = name;
        input.Focus();
        await WaitForAdd(input, () => Press(Window, PhysicalKey.Enter));
        Window.UpdateLayout();
    }

    public void CloseAddRow()
    {
        var close = Find<Button>("CloseAddAction");
        Click(Window, close);
    }

    public void Search(string query)
    {
        var input = Find<TextBox>("SearchInput");
        input.Text = query;
        Window.UpdateLayout();
    }

    public void ClearSearch()
    {
        var clear = Assert.Single(Window.GetVisualDescendants().OfType<Button>(),
            b => b.IsEffectivelyVisible && AutomationProperties.GetName(b) == "Clear search");
        Click(Window, clear);
    }

    public void BeginOrchidSelection(bool byKeyboard = false)
    {
        var select = VisibleButton(Window, "Select orchids");
        Assert.Equal("Select orchids", ControlAutomationPeer.CreatePeerForElement(select).GetName());
        Assert.True(select.IsEffectivelyEnabled);
        AssertInWindow(select);
        if (byKeyboard)
        {
            Assert.True(select.Focus(NavigationMethod.Tab));
            Press(Window, PhysicalKey.Enter);
        }
        else
            Click(Window, select);
    }

    public void CancelOrchidSelection() => Click(Window, VisibleButton(Window, "Cancel selection"));

    public void ClickChoice(Orchid plant) => Click(Window, Choice(plant));

    public void TabFromSearchToFilteredResults()
    {
        Assert.True(Find<TextBox>("SearchInput").Focus(NavigationMethod.Tab));
        Press(Window, PhysicalKey.Tab);
        Assert.Equal("Clear search", AutomationProperties.GetName(Assert.IsAssignableFrom<Control>(
            Window.FocusManager?.GetFocusedElement())));
        Press(Window, PhysicalKey.Tab);
    }

    public void MoveChoiceDown() => Press(Window, PhysicalKey.ArrowDown);
    public void MoveChoiceUp() => Press(Window, PhysicalKey.ArrowUp);
    public void ToggleFocusedChoice() => Press(Window, PhysicalKey.Space);
    public bool ChoiceFocused(Orchid plant) => Choice(plant).IsKeyboardFocusWithin;
    public bool? ChoiceChecked(Orchid plant) => Choice(plant).IsChecked;
    public string[] ChoiceText(Orchid plant) => VisibleText(Choice(plant));
    public bool HasVisibleChoices => VisibleChoices.Any();

    public void EscapeInEmptySearch()
    {
        var search = Find<TextBox>("SearchInput");
        Assert.True(search.IsFocused);
        Assert.True(string.IsNullOrEmpty(search.Text));
        Press(Window, PhysicalKey.Escape);
        Assert.True(search.IsFocused);
    }

    public void AssertSelectionReview(params Orchid[] expected)
    {
        var total = Assert.Single(Window.GetVisualDescendants().OfType<TextBlock>(),
            t => t.IsEffectivelyVisible && t.Text == $"{expected.Length} selected");
        AssertInWindow(total);
        var review = Assert.Single(Window.GetVisualDescendants().OfType<ItemsControl>(),
            c => c.IsEffectivelyVisible && AutomationProperties.GetName(c) == "Selected orchids");
        var rows = review.GetRealizedContainers().Select(VisibleText).ToArray();
        Assert.Equal(expected.Length, rows.Length);
        foreach (var plant in expected)
            Assert.Single(rows, row => row.Contains(plant.Name) && row.Contains($"#{plant.Id}"));
    }

    public void RemoveFromReview(Orchid plant)
    {
        var action = Assert.Single(Window.GetVisualDescendants().OfType<Button>(), b =>
            b.IsEffectivelyVisible && ControlAutomationPeer.CreatePeerForElement(b).GetName() ==
                $"Remove {plant.Name} #{plant.Id} from selection");
        Click(Window, action);
    }

    public void UndoRemoval() => Click(Window, VisibleButton(Window, "Undo removal"));

    private IEnumerable<CheckBox> VisibleChoices =>
        Window.GetVisualDescendants().OfType<CheckBox>().Where(box => box.IsEffectivelyVisible);

    private CheckBox Choice(Orchid plant) =>
        Assert.Single(VisibleChoices, box =>
            ControlAutomationPeer.CreatePeerForElement(box).GetName() == $"{plant.Name}, ID {plant.Id}");

    private static string[] VisibleText(Control row) => row.GetVisualDescendants().OfType<TextBlock>()
        .Where(t => t.IsEffectivelyVisible && t.Text is not null).Select(t => t.Text!).ToArray();

    private void AssertInWindow(Control control)
    {
        var bounds = new Rect(RequireValue(control.TranslatePoint(default, Window)), control.Bounds.Size);
        Assert.True(bounds.Width > 0 && bounds.Height > 0 && new Rect(Window.Bounds.Size).Contains(bounds),
            $"Expected {bounds} to fit in the {Window.Bounds.Size} window.");
    }

    public void SwitchToArchive()
    {
        Click(Window, VisibleButton(Window, "Archive"));
    }

    public void SwitchToMyOrchids()
    {
        Click(Window, VisibleButton(Window, "My orchids"));
    }

    public async Task SelectOrchidAsync(long id)
    {
        var plant = VisibleOrchids.Single(p => p.Id == id);
        var container = Require(OrchidList.ContainerFromItem(plant));
        Click(Window, container);
        await WaitForTimelineLoadedAsync();
    }

    public async Task ArchiveSelectedAsync(string reason, string? date = null, string note = "")
    {
        Click(Window, VisibleButton(Window, "Archive orchid"));
        var dialog = Assert.Single(Window.OwnedWindows);
        dialog.UpdateLayout();
        Require(dialog.FindControl<ComboBox>("Reason")).SelectedItem = reason;
        if (date is not null)
            Require(dialog.FindControl<TextBox>("DateInput")).Text = date;
        Require(dialog.FindControl<TextBox>("NoteInput")).Text = note;
        VisibleButton(dialog, "Archive orchid").Focus();
        await SubmitDialogAsync(dialog);
        Window.UpdateLayout();
    }

    public async Task RestoreSelectedAsync()
    {
        Click(Window, VisibleButton(Window, "Restore orchid"));
        var dialog = Assert.Single(Window.OwnedWindows);
        dialog.UpdateLayout();
        VisibleButton(dialog, "Restore orchid").Focus();
        await SubmitDialogAsync(dialog);
        Window.UpdateLayout();
    }

    public async Task AddTimelineEventAsync(string kind, string? date = null, string note = "", string fertilizer = "")
    {
        Click(Window, VisibleButton(Window, "Add event"));
        var dialog = Assert.Single(Window.OwnedWindows);
        dialog.UpdateLayout();
        PopulateEventDialog(dialog, kind, date, note, fertilizer);
        await SaveEventDraftAsync();
    }

    public async Task EditTimelineEventAsync(int index, string? kind = null, string? date = null,
        string? note = null, Action<Window>? beforeSubmit = null)
    {
        var edit = TimelineAction(TimelineEntries[index], "Edit");
        edit.BringIntoView();
        Window.UpdateLayout();
        Click(Window, edit);
        var dialog = Assert.Single(Window.OwnedWindows);
        dialog.UpdateLayout();
        PopulateEventDialog(dialog, kind, date, note, null);
        beforeSubmit?.Invoke(dialog);
        await SaveEventDraftAsync();
    }

    public bool CanChangeEventType =>
        Require(EventDialog.FindControl<ComboBox>("Kind")).IsEffectivelyEnabled;

    public bool TimelineActionFocused(HistoryEntry entry, string label) =>
        TimelineAction(entry, label).IsFocused;

    public void BeginAddingChildren(HistoryEntry division)
    {
        var action = TimelineAction(division, "Add child");
        var name = ControlAutomationPeer.CreatePeerForElement(action).GetName();
        Assert.Contains("Add child", name);
        Assert.Contains(division.DateText, name);
        Assert.True(action.Focus(NavigationMethod.Tab));
        Press(Window, PhysicalKey.Enter);
        EventDialog.UpdateLayout();
    }

    private Window EventDialog => Assert.Single(Window.OwnedWindows);

    private TextBox[] ChildFields => EventDialog.GetVisualDescendants().OfType<TextBox>()
        .Where(input => input.IsEffectivelyVisible &&
            ControlAutomationPeer.CreatePeerForElement(input).GetName() == "New child name").ToArray();

    public string[] ChildNames => ChildFields.Select(input => input.Text ?? "").ToArray();
    public bool ChildNameFocused(int index) => ChildFields[index].IsFocused;
    public void SetChildName(int index, string name) => ChildFields[index].Text = name;

    public void AddAnotherChild()
    {
        var dialog = EventDialog;
        Assert.True(VisibleButton(dialog, "Add child").Focus(NavigationMethod.Tab));
        Press(dialog, PhysicalKey.Enter);
    }

    public async Task CancelEventAsync()
    {
        EventDialog.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        await Task.Yield();
        Assert.Empty(Window.OwnedWindows);
        Window.UpdateLayout();
    }

    public async Task<string?> AttemptRejectedSaveAsync()
    {
        var dialog = EventDialog;
        var save = VisibleButton(dialog, "Save changes");
        Click(dialog, save);
        await WaitUntilAsync(() => save.IsEffectivelyEnabled || !dialog.IsVisible);
        Assert.True(dialog.IsVisible, "A rejected save must keep the draft open.");
        return Require(dialog.FindControl<TextBlock>("Message")).Text;
    }

    public async Task SaveEventDraftAsync(Action? onClosing = null)
    {
        var dialog = EventDialog;
        if (onClosing is not null)
            dialog.Closing += (_, _) => onClosing();
        VisibleButton(dialog, "Save changes").Focus();
        await SubmitDialogAsync(dialog);
        await WaitForTimelineLoadedAsync();
    }

    public async Task ReloadHistoryAsync()
    {
        var reload = VisibleButton(Window, "Reload History");
        Assert.True(reload.Focus(NavigationMethod.Tab));
        Press(Window, PhysicalKey.Enter);
        Assert.Empty(Window.OwnedWindows);
        await WaitForTimelineLoadedAsync();
    }

    public async Task FollowProfileLinkAsync(string label, string divisionDate)
    {
        var link = Assert.Single(Find<StackPanel>("DivisionLinks").GetVisualDescendants().OfType<Button>(),
            b => b.IsEffectivelyVisible && ControlAutomationPeer.CreatePeerForElement(b)?.GetName() == label);
        var profile = VisibleProfileText;
        Assert.Contains(label, profile);
        var heading = profile.TakeWhile(text => text != label)
            .LastOrDefault(text => text.StartsWith("Division · ", StringComparison.Ordinal));
        Assert.Equal($"Division · {divisionDate}", heading);
        Assert.True(link.Focus(NavigationMethod.Tab));
        Press(Window, PhysicalKey.Enter);
        await WaitForTimelineLoadedAsync();
    }

    private Button TimelineAction(HistoryEntry entry, string label) =>
        VisibleButton(Require(Find<ItemsControl>("Timeline").ContainerFromItem(entry)), label);

    public async Task BackUpToAsync(string path, bool confirmOverwrite = false)
    {
        Window.PickBackupPath = _ => Task.FromResult<string?>(path);
        ChooseMoreItem("Back up");
        await Task.Yield();
        if (Window.OwnedWindows.Count > 0)
        {
            var confirm = Assert.Single(Window.OwnedWindows);
            confirm.UpdateLayout();
            var label = confirmOverwrite ? "Replace backup" : "Cancel";
            Click(confirm, VisibleButton(confirm, label));
        }
        await WaitUntilAsync(() => Find<MenuItem>("BackupAction").IsEnabled);
        Window.UpdateLayout();
    }

    public async Task<string?> RecoverFromAsync(string path, bool confirmReplace = true)
    {
        Window.PickRecoveryPath = () => Task.FromResult<string?>(path);
        ChooseMoreItem("Recover");
        await Task.Yield();
        if (Window.OwnedWindows.Count > 0)
        {
            var confirm = Assert.Single(Window.OwnedWindows);
            confirm.UpdateLayout();
            var label = confirmReplace ? "Replace collection" : "Cancel";
            VisibleButton(confirm, label).Focus();
            await SubmitDialogAsync(confirm);
        }

        await WaitUntilAsync(() => Window.OwnedWindows.Count > 0 || IsMoreEnabled);
        string? safetyPath = null;
        if (Window.OwnedWindows.Count > 0)
        {
            var receipt = Assert.Single(Window.OwnedWindows);
            receipt.UpdateLayout();
            safetyPath = receipt.GetVisualDescendants().OfType<TextBox>().FirstOrDefault()?.Text;
            Click(receipt, VisibleButton(receipt, "Close"));
        }
        await WaitUntilAsync(() => IsMoreEnabled);
        Window.UpdateLayout();
        return safetyPath;
    }

    public async Task WaitForTimelineLoadedAsync()
    {
        await WaitUntilAsync(() => TimelineMessage != "Opening history…");
        Window.UpdateLayout();
    }

    private TextBox OpenAddRowIfHidden()
    {
        var input = Find<TextBox>("NameInput");
        if (!input.IsEffectivelyVisible)
            Click(Window, VisibleButton(Window, "Add orchid"));
        return input;
    }

    private void ChooseMoreItem(string header)
    {
        var more = VisibleButton(Window, "More");
        Click(Window, more);
        var menu = Assert.IsType<MenuFlyout>(more.Flyout);
        var item = Assert.Single(menu.Items.Cast<MenuItem>(), i => Equals(i.Header, header));
        var popup = Require(TopLevel.GetTopLevel(item));
        popup.UpdateLayout();
        Click(popup, item);
    }

    private static void PopulateEventDialog(Window dialog, string? kind, string? date, string? note, string? fertilizer)
    {
        if (kind is not null)
        {
            Require(dialog.FindControl<ComboBox>("Kind")).SelectedItem = kind;
            dialog.UpdateLayout();
        }
        if (date is not null)
            Require(dialog.FindControl<TextBox>("DateInput")).Text = date;
        if (fertilizer is { Length: > 0 })
            Require(dialog.FindControl<TextBox>("FertilizerInput")).Text = fertilizer;
        if (note is not null)
            Require(dialog.FindControl<TextBox>("NoteInput")).Text = note;
    }

    private T Find<T>(string name) where T : Control => Require(Window.FindControl<T>(name));

    public static T Require<T>(T? value) where T : class
    {
        Assert.NotNull(value);
        return value;
    }

    public static T RequireValue<T>(T? value) where T : struct
    {
        Assert.NotNull(value);
        return value.Value;
    }

    private static Button VisibleButton(Control scope, string label)
    {
        var actions = scope.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible).ToArray();
        Assert.Contains(label, actions.Select(b => b.Content));
        return Assert.Single(actions, b => Equals(b.Content, label));
    }

    private static void Click(TopLevel topLevel, Control target)
    {
        var center = RequireValue(target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), topLevel));
        topLevel.MouseDown(center, MouseButton.Left);
        topLevel.MouseUp(center, MouseButton.Left);
        topLevel.UpdateLayout();
    }

    private static void Press(TopLevel topLevel, PhysicalKey key)
    {
        topLevel.KeyPressQwerty(key, RawInputModifiers.None);
        topLevel.KeyReleaseQwerty(key, RawInputModifiers.None);
        topLevel.UpdateLayout();
    }

    private static async Task SubmitDialogAsync(Window dialog)
    {
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        dialog.Closed += (_, _) => closed.TrySetResult();
        dialog.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        await closed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await Task.Yield();
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (!condition())
            await Task.Delay(10, timeout.Token);
    }
}
