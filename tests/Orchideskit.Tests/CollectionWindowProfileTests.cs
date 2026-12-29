using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Xunit;
using static Orchideskit.Tests.Harness.HeadlessCollectionHarness;

namespace Orchideskit.Tests;

public sealed partial class CollectionWindowTests
{
    [Fact]
    public Task ProfilePaneReportsItsFirstFocusAfterLoading() =>
        WithIsolatedCollection(async (window, _) =>
        {
            await SelectFirstProfile(window);
            bool? loadedAtFirstFocus = null;
            window.GotFocus += (_, e) =>
            {
                if (e.Source is Control field && field.FindAncestorOfType<ProfileEditor>() is { } pane)
                    loadedAtFirstFocus ??= pane.IsLoaded;
            };
            var editor = ClickEditProfile(window);
            var name = editor.FindControl<TextBox>("NameInput")!;
            Assert.True(name.IsKeyboardFocusWithin);
            Assert.True(loadedAtFirstFocus);
            var focused = AutomationRoot(window).GetFocus();
            Assert.Same(ControlAutomationPeer.CreatePeerForElement(name), focused);
            Assert.True(focused!.HasKeyboardFocus());
            Click(window, VisibleButton(editor, "Cancel"));
        }, "Vanda");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task FailedNotesEditKeepsDraftAndCancelReachableWithLargerText(bool dark) =>
        WithIsolatedCollection(async (window, path) =>
        {
            Application.Current!.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            Application.Current.Resources["ControlContentThemeFontSize"] = 18d;
            Application.Current.Resources["CaptionSize"] = 18d;
            Application.Current.Resources["SectionSize"] = 22d;
            window.Width = window.MinWidth;
            window.Height = window.MinHeight;
            var store = new OrchidStore(path);
            var editor = await OpenProfileEditor(window);
            await LoadedTimeline(window);
            editor.Width = 380;
            editor.Height = 340;
            editor.UpdateLayout();
            var draft = editor.FindControl<TextBox>("NotesInput")!;
            draft.Text = "Small chip in the blue pot.";
            TabTo(window, draft);
            var save = VisibleButton(editor, "Save changes");
            await FailProfileSave(editor, save, path, true, "try again");
            Assert.True(save.IsFocused);
            ShiftTab(window);
            var feedback = editor.FindControl<TextBlock>("Message")!;
            var label = editor.FindControl<TextBlock>("NotesLabel")!;
            var cancel = VisibleButton(editor, "Cancel");
            Assert.Equal(18, draft.FontSize);
            Assert.True(draft.IsFocused);
            Assert.Equal("Small chip in the blue pot.", draft.Text);
            Assert.Equal("Notes", label.Text);
            AssertFits(editor, Assert.Single(editor.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "#1"));
            AssertFits(editor, label);
            AssertFits(editor, draft);
            AssertFits(editor, feedback);
            AssertFits(editor, save);
            AssertFits(editor, cancel);
            Assert.True(draft.Bounds.Height <= feedback.TranslatePoint(default, draft)!.Value.Y,
                $"Draft {draft.Bounds} overlaps the error.");
            Assert.True(feedback.Bounds.Height >= feedback.TextLayout.Height);
            AssertReadable(ColorOf(feedback.Foreground), ColorOf(editor.Background));
            Click(window, cancel);
            Assert.Null(TopLevel.GetTopLevel(editor));
            Assert.True(VisibleButton(window, "Edit profile").IsFocused);
            Assert.Empty(Assert.Single(store.List()).Notes);
        }, "Cattleya José María ‘Étoile de la Méditerranée’");
}
