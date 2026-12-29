using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    private Window? DraftPrompt => Window.OwnedWindows.SelectMany(w => w.OwnedWindows)
        .Concat(Window.OwnedWindows).Append(Window).SingleOrDefault(w => w.IsVisible &&
            w.GetVisualDescendants().OfType<Button>().Any(b => b.IsEffectivelyVisible && b.Content is "Discard"));

    private Button CloseEditorAction
    {
        get
        {
            var close = Window.GetVisualDescendants().OfType<Button>()
                .SingleOrDefault(b => b.IsEffectivelyVisible && AccessibleName(b) == "Close editor");
            if (close is null)
                Assert.Fail("Expected a visible Close editor action in the profile pane.");
            return close;
        }
    }

    private Control[] DraftFields => [ProfileField("name"), ClassificationChoice, SellerChoice,
        ProfileField("price"), ProfileField("date"), ProfileField("notes")];

    internal void AssertEditorBesideSidebar(Orchid saved)
    {
        Assert.Empty(Window.OwnedWindows);
        AssertSavedRow(saved);
        var profile = Find<Control>("Profile");
        AssertPlantLabel(profile, saved);
        var identity = Assert.Single(profile.GetVisualDescendants().OfType<TextBlock>(), t =>
            t.IsEffectivelyVisible && (t.Text == $"#{saved.Id}" || t.Text == $"{saved.Name} #{saved.Id}"));
        AssertInWindow(identity);

        var search = Find<TextBox>("SearchInput");
        Assert.True(search.IsEffectivelyVisible && search.IsEffectivelyEnabled);
        Assert.True(OrchidList.IsEffectivelyVisible && OrchidList.IsEffectivelyEnabled);
        AssertInWindow(search);
        AssertInWindow(OrchidList);
        var sidebarEdge = Math.Max(WindowBounds(search).Right, WindowBounds(OrchidList).Right);
        Assert.True(WindowBounds(identity).Left >= sidebarEdge);

        // Let Tab reveal scrolled fields at minimum size without prescribing their arrangement.
        var cancel = VisibleButton(Window, "Cancel");
        var close = CloseEditorAction;
        Assert.NotSame(cancel, close);
        List<Control> remaining = [.. DraftFields, ProfileSave, cancel, close];
        var visited = new HashSet<IInputElement?>();
        while (remaining.Count > 0 && visited.Add(Window.FocusManager?.GetFocusedElement()))
        {
            var focused = remaining.SingleOrDefault(c => c.IsKeyboardFocusWithin);
            if (focused is not null)
            {
                Assert.Same(Window, TopLevel.GetTopLevel(focused));
                AssertInWindow(focused);
                Assert.True(WindowBounds(focused).Left >= sidebarEdge);
                if (focused.FindAncestorOfType<ScrollViewer>() is { } viewport)
                    AssertFullyVisible(focused, viewport);
                remaining.Remove(focused);
            }
            if (remaining.Count > 0)
                Press(Window, PhysicalKey.Tab);
        }
        Assert.Empty(remaining.Select(AccessibleName));
    }

    private void ActivateSidebar()
    {
        // Headless can route synthetic input to a window blocked by a native modal dialog.
        if (Window.OwnedWindows.Any(w => w.IsVisible && w.IsDialog))
            Assert.Fail("The open editor blocks the collection sidebar.");
        Window.Activate();
    }

    internal void SearchDuringEdit(string query)
    {
        ActivateSidebar();
        var search = Find<TextBox>("SearchInput");
        Click(Window, search);
        Assert.True(search.IsFocused, "Search must accept input while editing a profile.");
        Window.KeyTextInput(query);
        Window.UpdateLayout();
        Assert.Equal(query, SearchText);
    }

    internal void ClearSearchWithEscape()
    {
        Press(Window, PhysicalKey.Escape);
        Assert.True(string.IsNullOrEmpty(SearchText));
        Assert.True(Find<TextBox>("SearchInput").IsFocused);
    }

    private void ClickResultDuringEdit(Orchid plant)
    {
        ActivateSidebar();
        var row = Require(OrchidList.ContainerFromItem(plant));
        Assert.True(row.IsEffectivelyEnabled, "Results must stay usable while editing a profile.");
        Click(Window, row);
        Dispatcher.UIThread.RunJobs();
    }

    internal async Task ChooseWithoutPromptAsync(Orchid plant)
    {
        ClickResultDuringEdit(plant);
        await Task.Yield();
        Assert.Null(DraftPrompt);
        Assert.Equal(plant, SelectedOrchid);
    }

    internal async Task RequestProfileSwitchAsync(Orchid destination, bool byKeyboard = false)
    {
        var source = Require(SelectedOrchid);
        if (byKeyboard)
        {
            ActivateSidebar();
            Assert.True(Find<TextBox>("SearchInput").Focus(NavigationMethod.Tab));
            Press(Window, PhysicalKey.Tab);
            AssertOrchidFocused(source);
            Press(Window, PhysicalKey.ArrowUp);
        }
        else
            ClickResultDuringEdit(destination);
        await AssertDraftPromptAsync(source, destination);
    }

    internal Task RequestProfileCloseAsync(bool closeApp)
    {
        var source = Require(SelectedOrchid);
        if (closeApp)
            Window.Close();
        else
        {
            var close = CloseEditorAction;
            Assert.True(close.IsEffectivelyEnabled);
            AssertInWindow(close);
            Click(Window, close);
        }
        return AssertDraftPromptAsync(source);
    }

    private async Task AssertDraftPromptAsync(Orchid source, Orchid? destination = null)
    {
        await Task.Yield();
        Dispatcher.UIThread.RunJobs();
        var prompt = DraftPrompt;
        if (prompt is null)
            Assert.Fail("Expected Save, Discard and Cancel before leaving a changed profile.");
        prompt.UpdateLayout();
        var question = string.Join(" ", VisibleText(prompt));
        Assert.Contains(source.Name, question);
        Assert.Contains($"#{source.Id}", question);
        if (destination is not null)
        {
            Assert.Contains(destination.Name, question);
            Assert.Contains($"#{destination.Id}", question);
        }
        foreach (var label in new[] { "Save", "Discard", "Cancel" })
        {
            var choice = VisibleButton(prompt, label);
            Assert.True(choice.IsEffectivelyEnabled);
            Assert.Contains(label, AccessibleName(choice), StringComparison.OrdinalIgnoreCase);
        }
        AssertSavedRow(source);
    }

    internal async Task AnswerDraftPromptAsync(string choice, bool byKeyboard = false)
    {
        var prompt = Require(DraftPrompt);
        if (choice == "Escape")
        {
            prompt.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        }
        else if (byKeyboard)
        {
            var action = VisibleButton(prompt, choice);
            var visited = new HashSet<IInputElement?>();
            while (!action.IsFocused && visited.Add(prompt.FocusManager?.GetFocusedElement()))
                Press(prompt, PhysicalKey.Tab);
            Assert.True(action.IsFocused, $"Could not reach {choice} by keyboard.");

            // Enter can dismiss the prompt immediately or leave it open while the writer is held.
            var owner = prompt.Owner ?? Window;
            prompt.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            (prompt.IsVisible ? prompt : owner).KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        }
        else
            ActivateAction(prompt, choice, byKeyboard: false);
        await Task.Yield();
        Dispatcher.UIThread.RunJobs();
    }

    internal void AssertDraftFocused()
    {
        Assert.Null(DraftPrompt);
        Assert.Contains(DraftFields, field => field.IsKeyboardFocusWithin);
    }

    internal async Task ExpectRejectedPromptSaveAsync(string feedback)
    {
        await AnswerDraftPromptAsync("Save");
        await WaitUntilAsync(() => DraftPrompt is null && ProfileSave.IsEffectivelyEnabled);
        var editor = ProfileEditor;
        editor.UpdateLayout();
        var messages = VisibleText(editor);
        Assert.Contains(messages, text => text.Contains(feedback, StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(messages, text => text.Contains("SQLite", StringComparison.OrdinalIgnoreCase));
    }

    internal async Task SaveBeforeSwitchUnderLockAsync(Orchid destination, Orchid other)
    {
        var name = ProfileField("name");
        var source = Require(SelectedOrchid);
        var save = ProfileSave;
        await RequestProfileSwitchAsync(destination, byKeyboard: true);
        var close = CloseEditorAction;
        await SaveWithWriterHeldAsync(source, () =>
        {
            Assert.True(name.IsEffectivelyVisible);
            Click(Window, save);
            Click(Window, Require(OrchidList.ContainerFromItem(other)));
            Click(Window, close);
            Assert.True(name.IsEffectivelyVisible);
            Window.Close();
            Assert.True(name.IsEffectivelyVisible);
        });
        await AssertSwitchedAsync(destination);
    }

    internal async Task SaveWithWriterHeldAsync(Orchid source, Action? whileSaving = null)
    {
        using var writer = Connection(DatabasePath);
        await writer.OpenAsync();
        using var transaction = await writer.BeginTransactionAsync();
        await AnswerDraftPromptAsync("Save", byKeyboard: true);
        if (whileSaving is not null)
        {
            AssertSavedRow(source);
            whileSaving();
        }
        Assert.True(Window.IsVisible);
        AssertSavedRow(source);
        await transaction.RollbackAsync();
    }

    internal async Task AssertSwitchedAsync(Orchid destination)
    {
        await WaitForProfileReturnAsync();
        AssertSelectedProfile(destination);
        AssertOrchidFocused(destination);
    }

    internal async Task AssertProfileCloseCompletedAsync(bool closeApp, Orchid saved)
    {
        if (closeApp)
            await WaitUntilAsync(() => !Window.IsVisible);
        else
        {
            await WaitForProfileReturnAsync();
            Assert.True(Window.IsVisible);
            AssertSelectedProfile(saved);
        }
    }

    internal async Task CloseDuringDestinationHistoryAsync(Orchid destination)
    {
        using (var connection = Connection(DatabasePath))
        {
            await connection.OpenAsync();
            using var command = connection.CreateCommand();
            command.CommandText = "BEGIN EXCLUSIVE";
            await command.ExecuteNonQueryAsync();
            await AnswerDraftPromptAsync("Discard");
            await WaitUntilAsync(() => SelectedOrchid == destination);
            Assert.Equal("Opening history…", TimelineMessage);
            Window.Close();
            Assert.True(Window.IsVisible);
            Assert.Throws<IOException>(() =>
                File.Open(DatabasePath + "-lock", FileMode.Open, FileAccess.ReadWrite, FileShare.None).Dispose());
        }
        await WaitUntilAsync(() => !Window.IsVisible);
        using var lease = File.Open(DatabasePath + "-lock", FileMode.Open, FileAccess.ReadWrite, FileShare.None);
    }

    internal async Task BackToRelativeAsync(Orchid plant)
    {
        var back = Find<Button>("Back");
        Assert.True(back.IsEffectivelyVisible);
        Assert.Contains(plant.Name, AccessibleName(back));
        Assert.Contains($"#{plant.Id}", AccessibleName(back));
        Click(Window, back);
        await WaitForTimelineLoadedAsync();
        AssertSelectedProfile(plant);
        Assert.True(ProfileHeadingFocused);
    }

    internal void ReturnFromHeading(Orchid? matchingRow)
    {
        Assert.True(ProfileHeadingFocused);
        Press(Window, PhysicalKey.Enter);
        Assert.False(Find<Button>("Back").IsEffectivelyVisible);
        if (matchingRow is not null)
            AssertOrchidFocused(matchingRow);
        else
        {
            Assert.Null(SelectedOrchid);
            Assert.True(Find<TextBox>("SearchInput").IsFocused);
        }
    }
}
