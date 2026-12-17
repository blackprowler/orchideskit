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
    public Task ClearingAMissRestoresTheListWithoutChangingStoredPlants() =>
        WithIsolatedCollection(async (window, path) =>
        {
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            var saved = new OrchidStore(path).List();
            var list = window.FindControl<ListBox>("OrchidList")!;
            var search = window.FindControl<TextBox>("SearchInput")!;
            list.SelectedIndex = 0;
            search.Text = "Cattleya";
            window.UpdateLayout();
            Assert.Empty(list.Items);
            Assert.False(VisibleButton(window, "Profile").IsEffectivelyEnabled);
            const string hint = "No matches. Try another name or clear the search.";
            var message = Assert.Single(window.GetVisualDescendants().OfType<TextBlock>(),
                text => text.IsEffectivelyVisible && text.Text == hint);
            Assert.Equal(hint, ControlAutomationPeer.CreatePeerForElement(search)!.GetHelpText());
            Assert.Equal(AutomationLiveSetting.Polite, ControlAutomationPeer.CreatePeerForElement(message)!.GetLiveSetting());
            Assert.False(window.FindControl<TextBlock>("Message")!.IsEffectivelyVisible);

            Click(window, VisibleButton(window, "Clear"));
            Assert.True(search.IsFocused);
            Assert.True(string.IsNullOrEmpty(search.Text));
            Assert.False(message.IsEffectivelyVisible);
            Assert.Equal(saved, list.Items.Cast<Orchid>());
            Assert.Equal(saved, new OrchidStore(path).List());
        }, "Vanda", "Miltonia", "Vanda");

    [Fact]
    public Task EnterInSearchDoesNotSubmitTheAddDraft() => InCollectionWindow(window =>
    {
        var name = window.FindControl<TextBox>("NameInput")!;
        name.Text = "Draft";
        Press(window, PhysicalKey.Tab);
        Press(window, PhysicalKey.Tab);
        var search = window.FindControl<TextBox>("SearchInput")!;
        Assert.True(search.IsFocused);
        window.KeyTextInput("Van");
        Press(window, PhysicalKey.Enter);
        Assert.True(name.IsEffectivelyEnabled);
        Assert.Equal("Draft", name.Text);
        Assert.True(search.IsFocused);
    }, "Vanda");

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

    [Theory]
    [InlineData("Vanda Blue", true)]
    [InlineData("Cattleya", false)]
    public Task AddRevealsTheNewPlantAndKeepsSearchWhenItMatches(string name, bool matches) =>
        WithIsolatedCollection(async (window, path) =>
        {
            await WaitForFeedback(window, window.Show);
            var search = window.FindControl<TextBox>("SearchInput")!;
            search.Text = "van";
            var input = window.FindControl<TextBox>("NameInput")!;
            input.Text = name;
            var added = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            input.TextChanging += (_, _) => added.TrySetResult();
            Press(window, PhysicalKey.Enter);
            await added.Task.WaitAsync(TimeSpan.FromSeconds(5));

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
            Click(window, VisibleButton(window, "Rename"));
            var editor = Assert.Single(window.OwnedWindows);
            editor.UpdateLayout();
            Assert.Single(editor.GetVisualDescendants().OfType<TextBox>()).Text = name;
            await SubmitEditor(editor);
            window.UpdateLayout();
            if (fromProfile)
            {
                AssertProfile(window, renamed);
                Click(window, VisibleButton(window, "Back"));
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
    public Task CollectionCountFitsAfterLoadingMultipleDigits() => InCollectionWindow(window =>
    {
        var count = Assert.Single(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "13");
        Assert.True(count.Bounds.Width >= count.TextLayout.Width,
            $"Count needs {count.TextLayout.Width} but has {count.Bounds.Width}.");
    }, Enumerable.Repeat("Vanda", 13).ToArray());

    [Fact]
    public Task ProfileActionLeavesRoomForTheCollectionTitleAtMinimumSize() => WithIsolatedCollection(async (window, _) =>
    {
        window.Width = window.MinWidth;
        window.Height = window.MinHeight;
        await WaitForFeedback(window, window.Show);
        window.UpdateLayout();
        Assert.Equal(window.MinWidth, window.Bounds.Width);
        var title = Assert.Single(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "My orchids");
        Assert.True(title.TextLayout.TextLines.Count == 1,
            $"Title {title.Bounds}, list {window.FindControl<ListBox>("OrchidList")!.Bounds}, action {VisibleButton(window, "Profile").Bounds}.");
        Assert.True(title.Bounds.Width >= title.TextLayout.Width,
            $"Title needs {title.TextLayout.Width} but has {title.Bounds.Width}.");
        var profile = VisibleButton(window, "Profile");
        var titleBottom = title.TranslatePoint(new Point(0, title.Bounds.Height), window)!.Value.Y;
        Assert.True(profile.TranslatePoint(default, window)!.Value.Y >= titleBottom,
            "At minimum width the actions should sit below the title, not squeeze it.");
        var right = profile.TranslatePoint(new Point(profile.Bounds.Width, 0), window)!.Value.X;
        Assert.True(right <= window.Width, $"Profile ends at {right} in {window.Bounds}.");
        var height = window.FindControl<ListBox>("OrchidList")!.Bounds.Height;
        Assert.True(height >= 40, $"Only {height} DIPs left for the list.");
    }, Enumerable.Repeat("Vanda", 100).ToArray());

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public Task EnterOnRowOpensThatPlantsProfileInsteadOfAdding(int index) => InCollectionWindow(window =>
    {
        var list = window.FindControl<ListBox>("OrchidList")!;
        var input = window.FindControl<TextBox>("NameInput")!;
        input.Text = "Unsaved";
        list.SelectedIndex = index;
        var plant = Assert.IsType<Orchid>(list.SelectedItem);
        list.ContainerFromItem(plant)!.Focus(NavigationMethod.Tab);
        Press(window, PhysicalKey.Enter);

        AssertProfile(window, plant);
        Assert.False(input.IsEffectivelyVisible);
        Assert.True(input.IsEffectivelyEnabled);
        Assert.Equal("Unsaved", input.Text);
        Assert.Equal(2, list.ItemCount);
    }, "Vanda", "Vanda");

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public Task ProfileButtonOpensTheClickedPlant(int index) => InCollectionWindow(window =>
    {
        var list = window.FindControl<ListBox>("OrchidList")!;
        var profile = VisibleButton(window, "Profile");
        Assert.False(profile.IsEffectivelyEnabled);
        Click(window, list.ContainerFromIndex(index)!);
        var plant = Assert.IsType<Orchid>(list.Items[index]);
        Assert.True(profile.IsEffectivelyEnabled);
        Click(window, profile);

        AssertProfile(window, plant);
    }, "Vanda", "Vanda");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task BackRestoresTheRowAndNextProfileUsesTheNewSelection(bool useMouse) => InCollectionWindow(window =>
    {
        var list = window.FindControl<ListBox>("OrchidList")!;
        var older = Assert.IsType<Orchid>(list.Items[1]);
        Click(window, list.ContainerFromItem(older)!);
        Press(window, PhysicalKey.Enter);
        AssertProfile(window, older);
        var back = VisibleButton(window, "Back");
        Assert.True(back.IsFocused);
        Assert.Equal($"{older.Name}, ID {older.Id}", ControlAutomationPeer.CreatePeerForElement(back)!.GetHelpText());
        if (useMouse)
            Click(window, back);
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
            Assert.True(VisibleButton(window, "Rename").IsFocused);
            Press(window, PhysicalKey.Enter);
            var editor = Assert.Single(window.OwnedWindows);
            editor.UpdateLayout();
            var draft = Assert.Single(editor.GetVisualDescendants().OfType<TextBox>());
            draft.Text = "  Vanda Blue  ";
            AssertProfile(window, saved[1]);
            await SubmitEditor(editor);
            window.UpdateLayout();

            var renamed = saved[1] with { Name = "Vanda Blue" };
            AssertProfile(window, renamed);
            Assert.True(VisibleButton(window, "Rename").IsFocused);
            Click(window, VisibleButton(window, "Back"));
            Assert.True(list.IsEffectivelyVisible);
            Assert.Equal(renamed, list.SelectedItem);
            Assert.True(list.ContainerFromItem(renamed)!.IsFocused);
            Assert.Equal([saved[0], renamed], list.Items.Cast<Orchid>());
            Assert.Equal([saved[0], renamed], new OrchidStore(path).List());
        }, "Vanda", "Vanda");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ProfileRenameKeepsAVisibleFocusCueAfterDismissal(bool dark) =>
        WithIsolatedCollection(async (window, _) =>
        {
            window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            Click(window, window.FindControl<ListBox>("OrchidList")!.ContainerFromIndex(0)!);
            Press(window, PhysicalKey.Enter);
            var rename = VisibleButton(window, "Rename");
            var face = Assert.IsType<ContentPresenter>(rename.Presenter);
            var restingBorder = face.BorderBrush;
            Press(window, PhysicalKey.Tab);
            Press(window, PhysicalKey.Enter);
            var editor = Assert.Single(window.OwnedWindows);
            editor.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            await Task.Yield();

            Assert.True(rename.IsFocused);
            Assert.NotEqual(restingBorder, face.BorderBrush);
            Assert.True(face.BorderThickness.Left > 0);
            AssertReadable(Composite(face.BorderBrush, ColorOf(window.Background)), ColorOf(window.Background));
        }, "Vanda");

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
            Assert.True(VisibleButton(window, "Edit seller").IsFocused);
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
            Assert.True(VisibleButton(window, "Edit seller").IsFocused);
            Click(window, VisibleButton(window, "Back"));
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
            Click(window, VisibleButton(window, "Edit seller"));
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
            Assert.Contains("Blue Orchid Garden", ProfileText(window));
            Assert.Equal("Blue Orchid Garden", new OrchidStore(path).List()[0].Seller);
            Click(window, VisibleButton(window, "Back"));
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
            Assert.True(VisibleButton(window, "Edit price").IsFocused);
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
            Assert.True(VisibleButton(window, "Edit price").IsFocused);
            Click(window, VisibleButton(window, "Back"));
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
            Assert.True(VisibleButton(window, "Edit date").IsFocused);
            Assert.Contains("March 2022", ProfileText(window));
            Assert.Equal("2022-03", Assert.Single(new OrchidStore(path).List()).AcquisitionDate);
        }, "Vanda");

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
            Assert.True(VisibleButton(window, "Edit date").IsFocused);
            Click(window, VisibleButton(window, "Back"));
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
            Assert.True(VisibleButton(window, "Classify").IsFocused);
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
            Assert.True(VisibleButton(window, "Classify").IsFocused);
            Click(window, VisibleButton(window, "Back"));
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

    private static Task<Window> OpenDate(MainWindow window) => OpenProfileEditor(window, "Edit date");

    private static Task<Window> OpenPrice(MainWindow window) => OpenProfileEditor(window, "Edit price");

    private static Task<Window> OpenSeller(MainWindow window) => OpenProfileEditor(window, "Edit seller");

    private static Task<Window> OpenNotes(MainWindow window) => OpenProfileEditor(window, "Edit notes");

    private static async Task<Window> OpenProfileEditor(MainWindow window, string action)
    {
        await WaitForFeedback(window, window.Show);
        window.UpdateLayout();
        Click(window, window.FindControl<ListBox>("OrchidList")!.ContainerFromIndex(0)!);
        Press(window, PhysicalKey.Enter);
        Click(window, VisibleButton(window, action));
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
                Assert.Contains("Classification", ProfileText(window));
                Assert.Equal([labels[index]], ProfileText(window).Where(t => labels.Contains(t)));
                Click(window, VisibleButton(window, "Back"));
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
                Click(window, VisibleButton(window, "Back"));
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
                Click(window, VisibleButton(window, "Back"));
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
                Click(window, VisibleButton(window, "Back"));
            }
        }, "Vanda", "Vanda", "Vanda");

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

            Click(window, VisibleButton(window, "Back"));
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
            Press(window, PhysicalKey.Tab);
            var edit = VisibleButton(window, "Edit notes");
            Assert.True(edit.IsFocused);
            Press(window, PhysicalKey.Enter);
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
            Click(window, VisibleButton(window, "Edit notes"));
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
            Assert.True(VisibleButton(window, "Edit notes").IsFocused);
            Click(window, VisibleButton(window, "Back"));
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

    private static async Task FailProfileSave(Window editor, Control draft, string path, bool offline, string nextStep)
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
        Click(editor, VisibleButton(editor, "Save changes"));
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
        window.FindControl<ScrollViewer>("Profile")!.GetVisualDescendants().OfType<TextBlock>()
            .Where(t => t.IsEffectivelyVisible).Select(t => t.Text);

    private static Button VisibleButton(Window window, string label) =>
        Assert.Single(window.GetVisualDescendants().OfType<Button>(),
            b => b.IsEffectivelyVisible && Equals(b.Content, label));

    private static void Click(Window window, Control target)
    {
        var center = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), window)!.Value;
        window.MouseDown(center, MouseButton.Left);
        window.MouseUp(center, MouseButton.Left);
        window.UpdateLayout();
    }

    private static void Press(Window window, PhysicalKey key)
    {
        window.KeyPressQwerty(key, RawInputModifiers.None);
        window.KeyReleaseQwerty(key, RawInputModifiers.None);
        window.UpdateLayout();
    }

    private static void AssertProfile(MainWindow window, Orchid plant)
    {
        Assert.False(window.FindControl<ListBox>("OrchidList")!.IsEffectivelyVisible);
        var labels = window.GetVisualDescendants().OfType<TextBlock>()
            .Where(t => t.IsEffectivelyVisible).Select(t => t.Text).ToArray();
        Assert.Contains(plant.Name, labels);
        Assert.Equal([$"#{plant.Id}"], labels.Where(t => t?.StartsWith('#') == true));
    }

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
        window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.None);
        window.KeyReleaseQwerty(PhysicalKey.Tab, RawInputModifiers.None);
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        window.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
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
