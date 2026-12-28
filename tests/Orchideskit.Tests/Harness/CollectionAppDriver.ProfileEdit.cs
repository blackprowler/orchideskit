using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;

namespace Orchideskit.Tests.Harness;

internal sealed record ProfileDraft(string Name, Classification Classification, string Seller, string Price,
    string Date, string Notes);

public sealed partial class CollectionAppDriver
{
    private Window ProfileEditor => Window.OwnedWindows.SingleOrDefault() ?? Window;

    private T ProfileInput<T>(string label) where T : Control =>
        Assert.Single(ProfileEditor.GetVisualDescendants().OfType<T>(), field =>
            field.IsEffectivelyVisible && !ReferenceEquals(field, Find<TextBox>("SearchInput")) &&
            AccessibleName(field).Contains(label, StringComparison.OrdinalIgnoreCase));

    private TextBox ProfileField(string label) => ProfileInput<TextBox>(label);
    private SelectingItemsControl ClassificationChoice => ProfileInput<SelectingItemsControl>("classification");
    private AutoCompleteBox SellerChoice => Require(ProfileField("Bought from").FindAncestorOfType<AutoCompleteBox>());

    private Button ProfileSave => Assert.Single(ProfileEditor.GetVisualDescendants().OfType<Button>(), b =>
        b.IsEffectivelyVisible && b.Content is "Save" or "Save changes");

    internal ProfileDraft ReadProfileDraft() => new(
        ProfileField("name").Text ?? "",
        Assert.IsType<Classification>(ClassificationChoice.SelectedItem),
        SellerChoice.Text ?? "",
        ProfileField("price").Text ?? "",
        ProfileField("date").Text ?? "",
        ProfileField("notes").Text ?? "");

    internal async Task EditProfileAsync(Orchid plant, bool byKeyboard = false)
    {
        if (byKeyboard)
        {
            Press(Window, PhysicalKey.Tab);
            Assert.True(OrchidList.IsKeyboardFocusWithin);
            Press(Window, PhysicalKey.End);
            await WaitForTimelineLoadedAsync();
            AssertOrchidFocused(plant);
            EnterSelectedProfile();
        }
        else
            await SelectOrchidAsync(plant.Id);

        ActivateAction(Window, "Edit profile", byKeyboard);
        Dispatcher.UIThread.RunJobs();
        var editor = ProfileEditor;
        editor.UpdateLayout();
        AssertPlantLabel(editor == Window ? Find<Control>("Profile") : editor, plant);
        Assert.True(ProfileField("name").IsFocused);
        Assert.True(ProfileSave.IsEffectivelyEnabled);
        Assert.True(VisibleButton(editor, "Cancel").IsEffectivelyEnabled);
    }

    internal void AssertSavedRow(Orchid saved)
    {
        Assert.Equal(saved, SelectedOrchid);
        Assert.Equal(saved, Assert.Single(VisibleOrchids, plant => plant.Id == saved.Id));
        var row = Require(OrchidList.ContainerFromItem(saved));
        Assert.True(row.IsEffectivelyVisible);
        AssertPlantLabel(row, saved);
    }

    internal void FillProfile(ProfileDraft draft)
    {
        ProfileField("name").Text = draft.Name;
        ClassificationChoice.SelectedItem = draft.Classification;
        SellerChoice.Text = draft.Seller;
        ProfileField("price").Text = draft.Price;
        ProfileField("date").Text = draft.Date;
        ProfileField("notes").Text = draft.Notes;
        ProfileEditor.UpdateLayout();
        Assert.Equal(draft, ReadProfileDraft());
    }

    internal void ChangeProfileField(string label, string value)
    {
        ProfileField(label).Text = value;
        ProfileEditor.UpdateLayout();
    }

    internal void AppendNoteLine(string text)
    {
        var field = ProfileField("notes");
        var editor = ProfileEditor;
        var visited = new HashSet<IInputElement?>();
        while (!field.IsFocused && visited.Add(editor.FocusManager?.GetFocusedElement()))
            Press(editor, PhysicalKey.Tab);
        Assert.True(field.IsFocused);
        field.CaretIndex = field.Text?.Length ?? 0;
        Press(editor, PhysicalKey.Enter);
        Assert.True(field.IsFocused);
        editor.KeyTextInput(text);
        editor.UpdateLayout();
    }

    internal async Task<string[]> PickFirstSellerAsync(string fragment)
    {
        var editor = ProfileEditor;
        var seller = SellerChoice;
        seller.BringIntoView();
        editor.UpdateLayout();
        Click(editor, seller);
        var matches = new TaskCompletionSource<string[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        seller.Populated += (_, e) => matches.TrySetResult(e.Data.Cast<string>().ToArray());
        editor.KeyTextInput(fragment);
        var suggestions = await matches.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(seller.IsDropDownOpen);
        Assert.Equal(fragment, seller.Text);
        Press(editor, PhysicalKey.ArrowDown);
        Press(editor, PhysicalKey.Enter);
        Assert.False(seller.IsDropDownOpen);
        return suggestions;
    }

    internal void MoveAcquisitionDay(bool useDate)
    {
        var editor = ProfileEditor;
        var date = ProfileField("date");
        var typed = date.Text;
        var button = VisibleButton(editor, "Calendar");
        Assert.Contains("Acquisition date", AccessibleName(button), StringComparison.OrdinalIgnoreCase);
        ActivateAction(editor, "Calendar", byKeyboard: false);
        Dispatcher.UIThread.RunJobs();
        var flyout = Assert.IsType<Flyout>(button.Flyout);
        var content = Assert.IsAssignableFrom<Control>(flyout.Content);
        var popup = Require(TopLevel.GetTopLevel(content));
        popup.UpdateLayout();
        var calendar = Assert.Single(content.GetVisualDescendants().OfType<Calendar>());
        Assert.True(calendar.IsFocused);
        Assert.Equal(typed?.Length == 10, calendar.SelectedDate.HasValue);
        Press(popup, useDate ? PhysicalKey.ArrowRight : PhysicalKey.ArrowLeft);
        Assert.NotNull(calendar.SelectedDate);
        Assert.Equal(typed, date.Text);
        if (useDate)
            Click(popup, VisibleButton(content, "Use date"));
        else
        {
            popup.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            editor.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        }
        Assert.True(button.IsFocused);
        Assert.Empty(editor.OwnedWindows);
        Assert.False(flyout.IsOpen);
    }

    internal async Task CancelProfileAsync(bool escape)
    {
        var editor = ProfileEditor;
        if (escape)
        {
            editor.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        }
        else
            ActivateAction(editor, "Cancel", byKeyboard: false);
        await WaitForProfileReturnAsync();
        Assert.True(VisibleButton(Window, "Edit profile").IsFocused);
    }

    internal async Task ExpectProfileErrorAsync(string feedback)
    {
        var editor = ProfileEditor;
        var save = ProfileSave;
        var before = VisibleText(editor);
        ActivateAction(editor, Assert.IsType<string>(save.Content), byKeyboard: false);
        await WaitUntilAsync(() => !editor.IsVisible || save.IsEffectivelyEnabled);
        editor.UpdateLayout();
        Assert.True(editor.IsVisible);
        Assert.True(VisibleButton(editor, "Cancel").IsEffectivelyEnabled);
        Assert.True(ProfileSave.IsEffectivelyEnabled);
        var message = string.Join("\n", VisibleText(editor).Except(before));
        Assert.Contains(feedback, message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("SQLite", message, StringComparison.OrdinalIgnoreCase);
    }

    internal async Task SaveProfileAsync(bool byKeyboard = false, bool repeatDuringSave = false)
    {
        var editor = ProfileEditor;
        var save = ProfileSave;
        var label = Assert.IsType<string>(save.Content);
        if (repeatDuringSave)
        {
            var original = Require(SelectedOrchid);
            using var writer = Connection(DatabasePath);
            await writer.OpenAsync();
            using var transaction = await writer.BeginTransactionAsync();
            ActivateAction(editor, label, byKeyboard);
            Assert.False(save.IsEffectivelyEnabled);
            Click(editor, save);
            AssertSavedRow(original);
            await transaction.RollbackAsync();
        }
        else if (byKeyboard)
        {
            Assert.Same(save, VisibleButton(editor, label));
            Assert.True(save.IsEffectivelyEnabled);
            Assert.Contains(label, AccessibleName(save), StringComparison.OrdinalIgnoreCase);
            var visited = new HashSet<IInputElement?>();
            while (!save.IsFocused && visited.Add(editor.FocusManager?.GetFocusedElement()))
                Press(editor, PhysicalKey.Tab);
            Assert.True(save.IsFocused, $"Could not reach {label} by keyboard.");

            // Enter closes the modal, so its owner receives the key release.
            await SubmitDialogAsync(editor);
            Window.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        }
        else
            ActivateAction(editor, label, byKeyboard: false);
        await WaitForProfileReturnAsync();
    }

    private async Task WaitForProfileReturnAsync()
    {
        await WaitUntilAsync(() => Window.OwnedWindows.Count == 0 && Window.GetVisualDescendants().OfType<Button>()
            .Any(b => b.IsEffectivelyVisible && b.IsEffectivelyEnabled && Equals(b.Content, "Edit profile")));
        await Task.Yield();
        await WaitForTimelineLoadedAsync();
    }
}
