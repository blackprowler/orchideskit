using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Xunit;
using IconPath = Avalonia.Controls.Shapes.Path;
using static Orchideskit.Tests.Harness.HeadlessCollectionHarness;

namespace Orchideskit.Tests;

public sealed partial class CollectionWindowTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task DesktopStartupUsesTheSystemTextSize(bool dark) =>
        WithIsolatedCollection(typeof(App).Assembly.EntryPoint!.DeclaringType!, async (window, _) =>
        {
            // Exercise the real startup path at the user's text setting without changing it.
            var scale = OperatingSystem.IsWindows() && Microsoft.Win32.Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Microsoft\Accessibility", "TextScaleFactor", null) is int percent
                ? percent / 100d : 1;
            Application.Current!.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            var editor = await OpenNotes(window);
            var title = window.FindControl<Panel>("ProfileHeading")!;
            var labels = title.GetVisualDescendants().OfType<TextBlock>().ToArray();

            Assert.Multiple(
                () => Assert.Equal(14 * scale, window.FindControl<TextBlock>("SearchLabel")!.FontSize),
                () => Assert.Equal(15 * scale, editor.FindControl<TextBox>("NotesInput")!.FontSize),
                () => Assert.Equal(16 * scale, labels.Single(t => t.Text == "#1").FontSize),
                () => Assert.Equal(18 * scale, VisibleButton(window, "Archive").FontSize),
                () => Assert.Equal(26 * scale, labels.Single(t => t.Text == "Vanda Blue").FontSize),
                () => Assert.Equal(new Size(1280, 800), window.ClientSize));
        }, "Vanda Blue");

    [Fact]
    public Task WorkspaceMenuAndDialogUseGrayscaleTextOnlyOnLinux() =>
        InCollectionWindow(window =>
        {
            Click(window, window.FindControl<ListBox>("OrchidList")!.ContainerFromIndex(0)!);
            var edit = VisibleButton(window, "Edit details");
            Click(window, edit);
            var menu = Assert.IsType<MenuFlyout>(edit.Flyout);
            var notes = Assert.Single(menu.Items.Cast<MenuItem>(), item => Equals(item.Header, "Edit notes"));
            var popup = TopLevel.GetTopLevel(notes)!;
            popup.UpdateLayout();
            var menuMode = TextOptions.GetTextRenderingMode(popup);
            Click(popup, notes);
            var dialog = Assert.Single(window.OwnedWindows);

            var expected = OperatingSystem.IsLinux() ? TextRenderingMode.Antialias : TextRenderingMode.Unspecified;
            Assert.Multiple(
                () => Assert.Equal(expected, TextOptions.GetTextRenderingMode(window)),
                () => Assert.Equal(expected, menuMode),
                () => Assert.Equal(expected, TextOptions.GetTextRenderingMode(dialog)));
        }, "Phalaenopsis 'Léa'");

    [Theory]
    [InlineData(false, "#FFFFFF")]
    [InlineData(true, "#202838")]
    public Task PlantIdentityLeadsFromListToNotes(bool dark, string surface) =>
        WithIsolatedCollection(async (window, _) =>
        {
            Application.Current!.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            var editor = await OpenNotes(window);
            var list = window.FindControl<ListBox>("OrchidList")!;
            var row = Assert.IsType<ListBoxItem>(list.ContainerFromIndex(0));
            var profile = window.FindControl<ScrollViewer>("Profile")!;

            static TextBlock Text(Visual view, string value) => view.GetVisualDescendants().OfType<TextBlock>()
                .Single(t => t.IsEffectivelyVisible && t.Text == value);

            Assert.Equal(15, Text(row, "Vanda Blue").FontSize);
            Assert.Equal(14, Text(row, "#1").FontSize);
            Assert.Equal(26, Text(profile, "Vanda Blue").FontSize);
            Assert.Equal(15, Text(profile, "Bought from").FontSize);
            Assert.Equal(18, Text(profile, "Notes").FontSize);
            Assert.Equal(18, Text(editor, "Vanda Blue").FontSize);
            Assert.Equal(FontWeight.SemiBold, Text(editor, "Vanda Blue").FontWeight);
            Assert.Equal(14, Text(editor, "Notes for #1").FontSize);
            Assert.Equal(15, editor.FindControl<TextBox>("NotesInput")!.FontSize);
            Assert.Equal(Color.Parse(surface), ColorOf(editor.Background));
            AssertReadable(ColorOf(Text(editor, "Notes for #1").Foreground), ColorOf(editor.Background));
        }, "Vanda Blue");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task PrimaryAndOutlinedActionsStayLegibleDuringInteraction(bool dark) =>
        WithIsolatedCollection(async (window, _) =>
        {
            Application.Current!.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            var editor = await OpenNotes(window);
            var surface = ColorOf(editor.Background);
            string[] actions = ["Save changes", "Cancel"];
            foreach (var label in actions)
            {
                var button = VisibleButton(editor, label);
                var face = Assert.IsType<ContentPresenter>(button.Presenter);
                Color ReadFace()
                {
                    var fill = Composite(face.Background, surface);
                    AssertReadable(Composite(face.Foreground, fill), fill);
                    if (label == "Cancel" || !button.IsEnabled)
                    {
                        var edge = Composite(face.BorderBrush, fill);
                        AssertContrast(edge, surface, 3);
                        AssertContrast(edge, fill, 3);
                    }
                    return fill;
                }

                Assert.Equal(14, face.FontSize);
                Assert.Equal(FontWeight.SemiBold, face.FontWeight);
                Assert.True(button.Bounds.Height >= 36);
                var normal = ReadFace();
                if (label == "Cancel")
                    Assert.Equal(surface, normal);
                else
                    AssertContrast(normal, surface, 3);

                CheckPointerStates(editor, button, normal, ReadFace);
                button.IsEnabled = false;
                Assert.NotEqual(normal, ReadFace());
                button.IsEnabled = true;
                button.Focus(NavigationMethod.Tab);
                Assert.True(button.IsFocused);
                Assert.Equal(normal, ReadFace());
            }
        }, "Vanda");

    [Theory]
    [InlineData(false, "#DCE1EA", "#EDE7FB", "#1B407A")]
    [InlineData(true, "#3D495B", "#392E56", "#95CDFF")]
    public Task ClassificationChoicesInsetHoverAndOutlineKeyboardFocus(bool dark, string edge, string tint, string focus) =>
        WithIsolatedCollection(async (window, _) =>
        {
            Application.Current!.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            var editor = await OpenProfileEditor(window, "Classify");
            var choices = Assert.Single(editor.GetVisualDescendants().OfType<ListBox>());
            var surface = ColorOf(editor.Background);
            Assert.Equal(surface, ColorOf(choices.Background));
            Assert.Equal(Color.Parse(edge), ColorOf(choices.BorderBrush));
            Assert.Equal(new Thickness(1), choices.BorderThickness);
            Assert.True(choices.CornerRadius.TopLeft > 0);

            var rows = choices.GetRealizedContainers().Cast<ListBoxItem>().ToArray();
            var labels = rows.Select(r => Assert.Single(r.GetVisualDescendants().OfType<TextBlock>())).ToArray();
            Assert.Equal(["Unspecified", "Species", "Hybrid"], labels.Select(t => t.Text));
            Assert.Single(labels.Select(t => t.TranslatePoint(default, choices)!.Value.X).Distinct());
            Assert.Equal(new Point(6, 6), rows[0].TranslatePoint(default, choices)!.Value);
            var end = rows[^1].TranslatePoint(new Point(rows[^1].Bounds.Width, rows[^1].Bounds.Height), choices)!.Value;
            Assert.Equal(new Point(choices.Bounds.Width - 6, choices.Bounds.Height - 6), end);

            // Opening the dialog must not paint a square adorner over the rounded focus border.
            Assert.True(rows[0].IsFocused);
            Assert.Equal(Color.Parse(focus), ColorOf(Assert.IsType<ContentPresenter>(rows[0].Presenter).BorderBrush));
            Assert.DoesNotContain(AdornerLayer.GetAdornerLayer(choices)!.Children, c =>
                AdornerLayer.GetAdornedElement(c) == rows[0] && c is Border { CornerRadius.TopLeft: 0 });

            var species = rows[1];
            editor.MouseMove(species.TranslatePoint(new Point(12, 12), editor)!.Value);
            var face = Assert.IsType<ContentPresenter>(species.Presenter);
            Assert.True(species.IsPointerOver && !species.IsSelected);
            Assert.True(face.CornerRadius.TopLeft > 0);
            Assert.Equal(Color.Parse(tint), Composite(face.Background, surface));
            AssertReadable(ColorOf(labels[1].Foreground), Color.Parse(tint));
            Assert.True(face.BorderBrush is null || ColorOf(face.BorderBrush).A == 0);

            Press(editor, PhysicalKey.ArrowDown);
            Assert.True(species.IsFocused && species.IsSelected && species.IsPointerOver);
            Assert.Equal(new Thickness(2), face.BorderThickness);
            Assert.Equal(Color.Parse(focus), ColorOf(face.BorderBrush));
            AssertContrast(ColorOf(face.BorderBrush), Composite(face.Background, surface), 3);
            AssertContrast(ColorOf(face.BorderBrush), surface, 3);
            Click(editor, VisibleButton(editor, "Cancel"));
        }, "Vanda Blue");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ClassificationBadgeFollowsTheSelectedNameAndId(bool dark) =>
        WithIsolatedCollection(async (window, path) =>
        {
            window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            var store = new OrchidStore(path);
            store.SaveClassification(store.List()[0].Id, Classification.Hybrid);
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            var list = window.FindControl<ListBox>("OrchidList")!;
            var profile = window.FindControl<ScrollViewer>("Profile")!;
            foreach (var plant in store.List())
            {
                Click(window, list.ContainerFromItem(plant)!);
                TextBlock Label(string text) => Assert.Single(profile.GetVisualDescendants().OfType<TextBlock>(),
                    t => t.IsEffectivelyVisible && t.Text == text);
                var name = Label(plant.Name);
                var id = Label($"#{plant.Id}");
                var classification = Label(plant.Classification.ToString());
                var badge = Assert.IsType<Border>(classification.Parent);
                Assert.InRange(id.TranslatePoint(default, name)!.Value.X - name.TextLayout.Width, 8, 16);
                Assert.InRange(badge.TranslatePoint(default, id)!.Value.X - id.Bounds.Width, 8, 16);
                Assert.InRange(badge.TranslatePoint(new Rect(badge.Bounds.Size).Center, name)!.Value.Y, 0, name.Bounds.Height);
                Assert.True(badge.CornerRadius.TopLeft > 0);
                AssertReadable(ColorOf(classification.Foreground), ColorOf(badge.Background));
                var peer = ControlAutomationPeer.CreatePeerForElement(badge)!;
                Assert.Equal($"Classification: {plant.Classification}", peer.GetName());
                Assert.DoesNotContain(Descendants(peer), p => p.GetName() == classification.Text);
            }
        }, "Vanda Blue", "Vanda Blue");

    [Theory]
    [InlineData(1280, "Rhynchostylis Méditerranéenne")]
    [InlineData(720, "Rhynchostylis Méditerranéenne")]
    [InlineData(1280, "Cattleya Méditerranée")]
    public Task ProfileIdAndBadgeMoveTogetherFromTheFirstLineToBelowTheName(int startWidth, string plantName) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plant = Assert.Single(store.List());
            store.SaveClassification(plant.Id, Classification.Hybrid);
            var workspace = window.FindControl<Grid>("Workspace")!;
            workspace.Width = startWidth;
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            Click(window, window.FindControl<ListBox>("OrchidList")!.ContainerFromIndex(0)!);
            var profile = window.FindControl<ScrollViewer>("Profile")!;
            TextBlock Label(string text) => Assert.Single(profile.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == text);
            var name = Label(plant.Name);
            Rect Bounds(Control c) => new(c.TranslatePoint(default, name)!.Value, c.Bounds.Size);

            foreach (var width in new[] { startWidth, startWidth == 720 ? 1280 : 720, startWidth })
            {
                workspace.Width = width;
                window.UpdateLayout();
                Assert.Equal(width, workspace.Bounds.Width);
                var id = Bounds(Label($"#{plant.Id}"));
                var badge = Bounds(Assert.IsType<Border>(Label("Hybrid").Parent));
                Assert.InRange(badge.Left - id.Right, 8, 16);
                Assert.InRange(Math.Abs(id.Center.Y - badge.Center.Y), 0, 1);
                Assert.True(badge.Right < Bounds(VisibleButton(window, "History")).Left);
                if (width == 1280)
                {
                    Assert.True(name.TextLayout.TextLines.Count > 1, $"Name {name.Bounds}, ID {id}, History {Bounds(VisibleButton(window, "History"))}");
                    Assert.InRange(id.Left - name.TextLayout.Width, 8, 16);
                    Assert.InRange(Math.Abs(id.Center.Y - name.TextLayout.TextLines[0].Height / 2), 0, 1);
                }
                else
                {
                    Assert.Equal(0, id.Left);
                    Assert.InRange(badge.Top - name.Bounds.Height, 4, 12);
                }
            }
        }, plantName);

    [Theory]
    [InlineData(1280, 800, false)]
    [InlineData(1280, 800, true)]
    [InlineData(720, 600, false)]
    [InlineData(720, 600, true)]
    public Task HistoryStaysAtTopRightWhenThePlantNameWraps(int width, int height, bool largeText) =>
        WithIsolatedCollection(async (window, path) =>
        {
            window.Width = width;
            window.Height = height;
            var profile = window.FindControl<ScrollViewer>("Profile")!;
            if (largeText)
            {
                profile.Resources["PlantTitleSize"] = 32d;
                profile.Resources["CaptionSize"] = 17d;
            }
            var store = new OrchidStore(path);
            var plants = store.List();
            var cattleya = plants[1];
            store.SaveClassification(cattleya.Id, Classification.Hybrid);
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            Rect Bounds(Control c) => new(c.TranslatePoint(default, profile)!.Value, c.Bounds.Size);
            Click(window, window.FindControl<ListBox>("OrchidList")!.ContainerFromIndex(0)!);
            AssertProfile(window, plants[0]);
            var history = Bounds(VisibleButton(window, "History"));
            Press(window, PhysicalKey.ArrowDown);
            AssertProfile(window, cattleya);
            Assert.Equal(history, Bounds(VisibleButton(window, "History")));
            Assert.Equal(0, history.Top);
            // The viewport excludes the scrollbar only while scrolling is possible.
            Assert.Equal(24, profile.Bounds.Width - history.Right);
            Assert.True(new Rect(profile.Viewport).Contains(history));
            // At minimum width the scrollbar fits inside the existing 24-DIP page margin.
            if (width == window.MinWidth)
                Assert.Equal(24, width - profile.TranslatePoint(history.TopRight, window)!.Value.X);

            foreach (var value in new[] { cattleya.Name, $"#{cattleya.Id}", "Hybrid" })
            {
                var label = Assert.Single(profile.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == value);
                Assert.True(label.Bounds.Width >= label.TextLayout.Width, value);
                Assert.True(label.Bounds.Height >= label.TextLayout.Height, value);
                Assert.True(Bounds(label).Right < history.Left, value);
            }
        }, "Cattleya José María ‘Étoile de la Méditerranée’", "Cymbidium Snow");

    [Theory]
    [InlineData(1280)]
    [InlineData(1600)]
    public Task ProfileExposesScrollControlsOnlyOnOverflowWithoutMovingHistory(int width) =>
        WithIsolatedCollection(async (window, path) =>
        {
            window.Width = width;
            var store = new OrchidStore(path);
            store.SaveNotes(store.List()[1].Id, string.Concat(Enumerable.Repeat("Blue pot\n", 60)));
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            var profile = window.FindControl<ScrollViewer>("Profile")!;
            var bars = profile.GetVisualDescendants().OfType<ScrollBar>();
            Point? HistoryPosition() => VisibleButton(window, "History").TranslatePoint(default, window);
            Click(window, window.FindControl<ListBox>("OrchidList")!.ContainerFromIndex(0)!);
            var position = HistoryPosition();
            Assert.DoesNotContain(bars, b => b.IsEffectivelyVisible);
            Press(window, PhysicalKey.ArrowDown);
            Assert.Single(bars, b => b.IsEffectivelyVisible && b.IsHitTestVisible && b.Opacity > 0);
            Assert.Equal(position, HistoryPosition());
            Press(window, PhysicalKey.ArrowUp);
            Assert.DoesNotContain(bars, b => b.IsEffectivelyVisible);
            Assert.Equal(position, HistoryPosition());
        }, "Vanda Blue", "Vanda Blue");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task CompactProfileKeepsFactsAndActionsBetweenIdentityAndNotes(bool narrow) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plant = store.List()[0];
            store.SaveSeller(plant.Id, "Orchid Garden");
            store.SaveNotes(plant.Id, "Small chip in the blue pot.");
            if (narrow)
            {
                window.Width = window.MinWidth;
                window.Height = window.MinHeight;
            }
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            Click(window, window.FindControl<ListBox>("OrchidList")!.ContainerFromIndex(0)!);
            var profile = window.FindControl<ScrollViewer>("Profile")!;
            Rect Bounds(Control c) => new(c.TranslatePoint(default, window)!.Value, c.Bounds.Size);
            TextBlock Text(string text) => Assert.Single(profile.GetVisualDescendants().OfType<TextBlock>(),
                t => t.IsEffectivelyVisible && t.Text == text);
            Rect Label(string text) => Bounds(Text(text));
            var name = Label(plant.Name);
            var badge = Bounds(Assert.IsType<Border>(Text(plant.Classification.ToString()).Parent));
            var history = Bounds(VisibleButton(window, "History"));
            var seller = Label("Bought from");
            var date = Label("Acquisition date");
            var price = Label("Purchase price");
            var edit = Bounds(VisibleButton(window, "Edit details"));
            var archive = Bounds(VisibleButton(window, "Archive orchid"));
            // Headless glyphs are wide enough to wrap the actions and even the fact labels.
            Assert.InRange(history.Center.Y, name.Top, name.Bottom);
            Assert.True(history.Left > name.Right);
            // The badge can wrap below the name, but History stays on the first line.
            var headerBottom = Math.Max(history.Bottom, Math.Max(name.Bottom, badge.Bottom));
            Assert.InRange(seller.Top - headerBottom, narrow ? 16 : 24, narrow ? 24 : 32);
            Assert.InRange(Label("Orchid Garden").Left - seller.Left, narrow ? 100 : 168, narrow ? 160 : 184);
            Assert.InRange(date.Top - seller.Bottom, narrow ? 8 : 12, narrow ? 16 : 20);
            Assert.InRange(price.Top - date.Bottom, narrow ? 8 : 12, narrow ? 16 : 20);
            Assert.InRange(edit.Top - price.Bottom, narrow ? 14 : 20, narrow ? 22 : 28);
            if (narrow && archive.Top > edit.Top)
                Assert.InRange(archive.Top - edit.Bottom, 8, 12);
            else
            {
                Assert.InRange(archive.Left - edit.Right, narrow ? 8 : 14, narrow ? 12 : 18);
                Assert.Equal(edit.Top, archive.Top);
            }
            Assert.InRange(Label("Notes").Top - archive.Bottom, narrow ? 32 : 44, narrow ? 38 : 50);
            Assert.True(Label("Small chip in the blue pot.").Bottom <= window.Height);
        }, "Vanda Blue");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task AcquisitionDateMatchesOtherProfileValuesWhenSetAndCleared(bool dark) =>
        WithIsolatedCollection(async (window, path) =>
        {
            window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            var store = new OrchidStore(path);
            store.SaveSeller(Assert.Single(store.List()).Id, "Orchid Garden");
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            Click(window, window.FindControl<ListBox>("OrchidList")!.ContainerFromIndex(0)!);
            var profile = window.FindControl<ScrollViewer>("Profile")!;
            Color Ink(string text) => ColorOf(Assert.Single(profile.GetVisualDescendants().OfType<TextBlock>(),
                t => t.IsEffectivelyVisible && t.Text == text).Foreground);

            async Task SaveDate(string date)
            {
                ClickProfileAction(window, "Edit acquisition date");
                var editor = Assert.Single(window.OwnedWindows);
                editor.FindControl<TextBox>("DateInput")!.Text = date;
                await SubmitEditor(editor);
                window.UpdateLayout();
            }

            var missing = Ink("No price recorded");
            var recorded = Ink("Orchid Garden");
            Assert.NotEqual(recorded, missing);
            Assert.Equal(missing, Ink("No date recorded"));
            await SaveDate("2022-03");
            Assert.Equal(recorded, Ink("March 2022"));
            await SaveDate("");
            Assert.Equal(missing, Ink("No date recorded"));
        }, "Vanda Blue");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task MinimumProfileKeepsUnspecifiedIdentityAndDirectActionsInReach(bool archived) =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            var plant = Assert.Single(store.List());
            if (archived)
                store.Archive(plant.Id, "Sold", "2024-04", "At the spring show.");
            window.Width = window.MinWidth;
            window.Height = window.MinHeight;
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            if (archived)
                Click(window, VisibleButton(window, "Archive"));
            Click(window, window.FindControl<ListBox>("OrchidList")!.ContainerFromIndex(0)!);
            var profile = window.FindControl<ScrollViewer>("Profile")!;
            profile.Resources["PlantTitleSize"] = 32d;
            profile.Resources["CaptionSize"] = 18d;
            window.FindControl<Thumb>("Divider")!.Focus(NavigationMethod.Tab);
            Press(window, PhysicalKey.End);
            Assert.Contains(archived ? "At the spring show." : "No notes yet.", ProfileText(window));
            foreach (var value in new[] { plant.Name, $"#{plant.Id}", "Unspecified" })
            {
                var label = Assert.Single(profile.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == value);
                if (value == plant.Name)
                    Assert.Equal(32, label.FontSize);
                if (value == "Unspecified")
                    Assert.Equal(18, label.FontSize);
                Assert.True(label.Bounds.Width >= label.TextLayout.Width, value);
                AssertInView(label);
            }
            foreach (var command in new[] { "Edit details", "History", archived ? "Restore orchid" : "Archive orchid" })
            {
                Press(window, PhysicalKey.Tab);
                var action = VisibleButton(window, command);
                Assert.True(action.IsFocused, command);
                AssertInView(action);
            }

            void AssertInView(Control control)
            {
                var bounds = new Rect(control.TranslatePoint(default, profile)!.Value, control.Bounds.Size);
                Assert.True(new Rect(profile.Viewport).Contains(bounds), $"{bounds} outside {profile.Viewport}");
            }
        }, "Miltonia");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ProfileIconsSupportLabelsWithoutRepeatingTheirNames(bool dark) => InCollectionWindow(window =>
    {
        window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        Click(window, window.FindControl<ListBox>("OrchidList")!.ContainerFromIndex(0)!);
        var profile = window.FindControl<ScrollViewer>("Profile")!;
        var surface = ColorOf(profile.GetVisualAncestors().OfType<Border>().First().Background);
        var facts = profile.GetVisualDescendants().OfType<IconPath>()
            .Where(p => p.IsEffectivelyVisible && p.FindAncestorOfType<Button>() == null && p.Data != null).ToArray();
        Assert.Equal(3, facts.Length); // Seller, acquisition date and price. Classification is a badge.
        foreach (var icon in facts)
        {
            Assert.Equal(AccessibilityView.Raw, AutomationProperties.GetAccessibilityView(icon));
            AssertContrast(Composite(icon.Stroke, surface), surface, 3);
        }

        string[] labels = ["Edit details", "History", "Archive orchid"];
        foreach (var label in labels)
        {
            var button = VisibleButton(window, label);
            var peer = ControlAutomationPeer.CreatePeerForElement(button)!;
            Assert.Equal(label, peer.GetName());
            // Linux AT-SPI also exposes raw peers, including non-control labels.
            Assert.DoesNotContain(Descendants(peer), p => p.GetName() == label);
            var icons = button.GetVisualDescendants().OfType<IconPath>().ToArray();
            Assert.Equal(label == "Edit details" ? 2 : 1, icons.Length); // The dropdown also has a chevron.
            var icon = Assert.Single(icons, p => p.Classes.Contains("lineIcon"));
            Assert.Equal(AccessibilityView.Raw, AutomationProperties.GetAccessibilityView(icon));
            Assert.True(icon.IsEffectivelyVisible && icon.Data != null && icon.Bounds.Width > 0);
            var text = Assert.Single(button.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == label);
            Assert.True(icon.TranslatePoint(new Point(icon.Bounds.Width, 0), text)!.Value.X < 0);
            AssertContrast(Composite(icon.Stroke, surface), surface, 3);
            AssertReadable(Composite(text.Foreground, surface), surface);
            if (label == "Archive orchid")
                Assert.Equal(surface, Composite(Assert.IsType<ContentPresenter>(button.Presenter).BorderBrush, surface));
        }
    }, "Vanda");

    [Theory]
    [InlineData(false, "#5D3CAF")]
    [InlineData(true, "#D5ABFF")]
    public Task LightweightArchiveIconFollowsItsLabelAcrossPointerStates(bool dark, string ink) =>
        InCollectionWindow(window =>
        {
            window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            Click(window, window.FindControl<ListBox>("OrchidList")!.ContainerFromIndex(0)!);
            var button = VisibleButton(window, "Archive orchid");
            var face = Assert.IsType<ContentPresenter>(button.Presenter);
            var icon = Assert.Single(button.GetVisualDescendants().OfType<IconPath>());
            var label = Assert.Single(button.GetVisualDescendants().OfType<TextBlock>());
            var surface = ColorOf(button.GetVisualAncestors().OfType<Border>().First(b => b.Background != null).Background);
            Color Check()
            {
                var fill = Composite(face.Background, surface);
                var text = Composite(label.Foreground, fill);
                AssertReadable(text, fill);
                Assert.Equal(text, Composite(icon.Stroke, fill));
                return fill;
            }

            Assert.Equal(Color.Parse(ink), ColorOf(label.Foreground));
            Assert.Equal(surface, Check());
            CheckPointerStates(window, button, surface, Check);
        }, "Vanda");

    private static void CheckPointerStates(Window window, Button button, Color normal, Func<Color> readFace)
    {
        var face = Assert.IsType<ContentPresenter>(button.Presenter);
        var edge = face.TranslatePoint(default, window);
        var point = button.TranslatePoint(new Point(8, 8), window)!.Value;
        window.MouseMove(point);
        var hover = readFace();
        Assert.NotEqual(normal, hover);
        window.MouseDown(point, MouseButton.Left);
        Assert.NotEqual(hover, readFace());
        // Scaling a 1-DIP outline between pixels drops its rendered contrast at 1×.
        Assert.Equal(edge, face.TranslatePoint(default, window));
        window.MouseMove(default);
        window.MouseUp(default, MouseButton.Left);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task RecoveryKeepsBothChoicesAndTheBackupPathVisibleWithLargerText(bool dark) =>
        WithIsolatedCollection(async (window, path) =>
        {
            Application.Current!.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            Application.Current.Resources["ControlContentThemeFontSize"] = 18d;
            Application.Current.Resources["CaptionSize"] = 18d;
            await WaitForFeedback(window, window.Show);
            window.PickRecoveryPath = () => Task.FromResult<string?>(path + ".backup");
            ChooseMore(window, "Recover", keyboard: true);
            var dialog = Assert.Single(window.OwnedWindows);
            try
            {
                dialog.UpdateLayout();
                var cancel = VisibleButton(dialog, "Cancel");
                var replace = VisibleButton(dialog, "Replace collection");
                Assert.True(cancel.IsFocused);
                Assert.Equal(18, cancel.FontSize);
                AssertFits(dialog, cancel);
                AssertFits(dialog, replace);
                var destination = dialog.FindControl<TextBlock>("Destination")!;
                Assert.True(destination.FindAncestorOfType<ScrollViewer>()!.Viewport.Height >= destination.FontSize);
            }
            finally
            {
                dialog.Close(false);
            }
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
            await WaitForFeedback(window, window.Show);
            var store = new OrchidStore(path);
            var editor = new NotesWindow { Store = store, DataContext = Assert.Single(store.List()) };
            editor.Width = editor.MinWidth;
            editor.Height = editor.MinHeight;
            var closed = editor.ShowDialog(window);
            editor.UpdateLayout();
            var draft = editor.FindControl<TextBox>("NotesInput")!;
            draft.Text = "Small chip in the blue pot.";
            await FailProfileSave(editor, draft, path, true, "try again");
            var feedback = editor.FindControl<TextBlock>("Message")!;
            var label = editor.FindControl<TextBlock>("NotesLabel")!;
            var cancel = VisibleButton(editor, "Cancel");
            Assert.Equal(18, draft.FontSize);
            Assert.True(draft.IsFocused);
            Assert.Equal("Notes for #1", label.Text);
            AssertFits(editor, label);
            AssertFits(editor, draft);
            AssertFits(editor, feedback);
            AssertFits(editor, VisibleButton(editor, "Save changes"));
            AssertFits(editor, cancel);
            Assert.True(draft.Bounds.Height <= feedback.TranslatePoint(default, draft)!.Value.Y,
                $"Draft {draft.Bounds} overlaps the error.");
            Assert.True(feedback.Bounds.Height >= feedback.TextLayout.Height);
            AssertReadable(ColorOf(feedback.Foreground), ColorOf(editor.Background));
            Click(editor, cancel);
            await closed.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Empty(Assert.Single(store.List()).Notes);
        }, "Cattleya José María ‘Étoile de la Méditerranée’");

    private static void AssertFits(Window window, Control control)
    {
        var start = control.TranslatePoint(default, window)!.Value;
        var end = start + new Vector(control.Bounds.Width, control.Bounds.Height);
        Assert.True(start.X >= 0 && start.Y >= 0 && end.X <= window.Bounds.Width && end.Y <= window.Bounds.Height,
            $"{control} at {start} to {end} outside {window.Bounds}.");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task HistoryAndProfileMatchTheCollectionScrollbar(bool dark) =>
        WithIsolatedCollection(async (window, path) =>
        {
            Application.Current!.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            var store = new OrchidStore(path);
            var id = store.List()[0].Id;
            store.SaveNotes(id, string.Concat(Enumerable.Repeat("New roots.\n", 40)));
            for (var i = 0; i < 16; i++)
                store.SaveEvent(id, new(null, "Bloom", "2025", "First flower"));

            var history = await OpenProfileEditor(window, "History");
            var entries = await LoadedHistory(history);
            var (bar, thumb, face) = AssertSlimScrollbar(entries);
            var collection = AssertSlimScrollbar(window.FindControl<ListBox>("OrchidList")!).Face;
            var profile = AssertSlimScrollbar(window.FindControl<ScrollViewer>("Profile")!).Face;
            Assert.Equal(ColorOf(collection.Background), ColorOf(face.Background));
            Assert.Equal(ColorOf(collection.Background), ColorOf(profile.Background));

            var row = entries.ContainerFromIndex(0)!;
            var size = row.Bounds.Size;
            var edge = thumb.TranslatePoint(new Point(2, thumb.Bounds.Height / 2), history)!.Value;
            history.MouseMove(edge);
            history.UpdateLayout();
            Assert.Equal(8, face.Bounds.Width);
            Assert.True(row.Bounds.Width <= bar.TranslatePoint(default, row)!.Value.X);
            var end = edge.WithY(edge.Y + 60);
            history.MouseDown(edge, MouseButton.Left);
            history.MouseMove(end, RawInputModifiers.LeftMouseButton);
            history.MouseUp(end, MouseButton.Left);
            history.MouseMove(default);
            history.UpdateLayout();
            Assert.True(bar.Value > 0);
            Assert.Equal(4, face.Bounds.Width);
            Assert.Equal(size, row.Bounds.Size);
            Assert.True(row.IsFocused);
        }, Enumerable.Repeat("Vanda Sunset", 30).ToArray());

    [Theory]
    [InlineData("Edit notes", "NotesInput")]
    [InlineData("Archive orchid", "NoteInput")]
    [InlineData("History", "NoteInput")]
    public Task OverflowingNotesKeepTheSlimScrollbarBesideTheText(string action, string inputName) =>
        WithIsolatedCollection(async (window, _) =>
        {
            var editor = await OpenProfileEditor(window, action);
            if (action == "History")
            {
                await LoadedHistory(editor);
                Click(editor, VisibleButton(editor, "Add event"));
                editor = Assert.Single(editor.OwnedWindows);
            }
            var input = editor.FindControl<TextBox>(inputName)!;
            input.Text = string.Concat(Enumerable.Repeat("New roots.\n", 40));
            editor.UpdateLayout();
            AssertSlimScrollbar(input);
            var viewer = Assert.Single(input.GetVisualDescendants().OfType<ScrollViewer>());
            Assert.True(viewer.Viewport.Width <= viewer.Bounds.Width - 16);
            input.Text = "Short note";
            editor.UpdateLayout();
            Assert.DoesNotContain(input.GetVisualDescendants().OfType<ScrollBar>(), b => b.IsEffectivelyVisible);
        }, "Vanda Sunset");

    [Fact]
    public Task SellerSuggestionsUseTheSlimScrollbarInThePopup() =>
        WithIsolatedCollection(async (window, path) =>
        {
            var store = new OrchidStore(path);
            foreach (var plant in store.List().Skip(1))
                store.SaveSeller(plant.Id, $"Garden {plant.Id}");
            var editor = await OpenSeller(window);
            editor.KeyTextInput("Garden");
            await Task.Yield();
            editor.UpdateLayout();
            var field = editor.FindControl<AutoCompleteBox>("SellerInput")!;
            Assert.True(field.IsDropDownOpen);
            var popup = Assert.Single(field.GetVisualDescendants().OfType<Popup>());
            AssertSlimScrollbar(popup.Child!);
        }, Enumerable.Repeat("Vanda Sunset", 12).ToArray());

    private static (ScrollBar Bar, Thumb Thumb, Border Face) AssertSlimScrollbar(Visual view)
    {
        var bar = Assert.Single(view.GetVisualDescendants().OfType<ScrollBar>(), b => b.IsEffectivelyVisible);
        var thumb = Assert.Single(bar.GetVisualDescendants().OfType<Thumb>());
        var face = Assert.Single(thumb.GetVisualDescendants().OfType<Border>());
        Assert.Equal(4, face.Bounds.Width);
        Assert.True(face.CornerRadius.TopLeft > 0);
        Assert.True(thumb.Bounds.Width >= 16);
        Assert.False(bar.AllowAutoHide);
        Assert.DoesNotContain(bar.GetVisualDescendants().OfType<Rectangle>(), r => r.IsEffectivelyVisible);
        Assert.DoesNotContain(bar.GetVisualDescendants().OfType<RepeatButton>(), b => b.IsEffectivelyVisible && b.Opacity > 0);
        return (bar, thumb, face);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ListThumbGainsContrastWithoutShrinkingItsHitArea(bool dark) => InCollectionWindow(window =>
    {
        window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        var list = window.FindControl<ListBox>("OrchidList")!;
        var (_, thumb, face) = AssertSlimScrollbar(list);
        var surface = ColorOf(window.Background);
        var idle = Composite(face.Background, surface);
        AssertContrast(idle, surface, 3);

        // Approach from outside the painted strip, still inside the standard drag target.
        var edge = thumb.TranslatePoint(new Point(2, thumb.Bounds.Height / 2), window)!.Value;
        window.MouseMove(edge);
        window.UpdateLayout();
        Assert.True(thumb.IsPointerOver);
        Assert.Equal(8, face.Bounds.Width);
        var active = Composite(face.Background, surface);
        Assert.True(dark ? Luminance(active) > Luminance(idle) : Luminance(active) < Luminance(idle));
        window.MouseDown(edge, MouseButton.Left);
        Assert.Equal(active, Composite(face.Background, surface));
        window.MouseUp(edge, MouseButton.Left);
        window.MouseMove(default);
        window.UpdateLayout();
        Assert.Equal(4, face.Bounds.Width);
        Assert.Equal(idle, Composite(face.Background, surface));
    }, Enumerable.Repeat("Vanda Blue", 30).ToArray());

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task HighContrastKeepsTheListThumbProminentAtRest(bool dark) => InCollectionWindow(window =>
    {
        window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        AssertHighContrastScrollbar(window, window.FindControl<ListBox>("OrchidList")!, ColorOf(window.Background));
    }, Enumerable.Repeat("Vanda Blue", 30).ToArray());

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task HighContrastAlsoReachesOpenDialogs(bool dark) =>
        WithIsolatedCollection(async (window, _) =>
        {
            Application.Current!.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            var editor = await OpenNotes(window);
            var input = editor.FindControl<TextBox>("NotesInput")!;
            input.Text = string.Concat(Enumerable.Repeat("New roots.\n", 40));
            editor.UpdateLayout();
            AssertHighContrastScrollbar(editor, input, ColorOf(input.Background));
        }, "Vanda Blue");

    private static void AssertHighContrastScrollbar(Window window, Control view, Color surface)
    {
        var (bar, thumb, face) = AssertSlimScrollbar(view);
        var width = bar.Bounds.Width;

        // The headless platform has no system contrast switch. Exercise the live style change.
        Application.Current!.Resources["HighContrast"] = true;
        window.UpdateLayout();
        Assert.Equal(8, face.Bounds.Width);
        AssertContrast(Composite(face.Background, surface), surface, 7);
        window.MouseMove(thumb.TranslatePoint(new Point(2, 2), window)!.Value);
        window.UpdateLayout();
        Assert.Equal(12, face.Bounds.Width);
        AssertContrast(Composite(face.Background, surface), surface, 7);
        Assert.Equal(width, bar.Bounds.Width);
        window.MouseMove(default);
        Application.Current.Resources["HighContrast"] = false;
        window.UpdateLayout();
        Assert.Equal(4, face.Bounds.Width);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task SixDotsMarkTheMiddleOfThePaneBoundary(bool dark) => InCollectionWindow(window =>
    {
        window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        var divider = window.FindControl<Thumb>("Divider")!;
        var dots = divider.GetVisualDescendants().OfType<Ellipse>().Where(d => d.IsEffectivelyVisible).ToArray();
        Assert.Equal(6, dots.Length);
        var split = window.FindControl<Grid>("Workspace")!.ColumnDefinitions[0].ActualWidth;
        var middle = divider.TranslatePoint(new Rect(divider.Bounds.Size).Center, window)!.Value.Y;
        var centers = dots.Select(d => d.TranslatePoint(new Rect(d.Bounds.Size).Center, window)!.Value).ToArray();
        Assert.Equal(6, centers.Distinct().Count());
        Assert.Equal(2, centers.DistinctBy(p => p.X).Count());
        Assert.Equal(3, centers.DistinctBy(p => p.Y).Count());
        Assert.Equal(split, centers.Average(p => p.X));
        Assert.InRange(centers.Average(p => p.Y), middle - 0.5, middle + 0.5);
        var surface = ColorOf(window.Background);
        foreach (var dot in dots)
        {
            Assert.InRange(dot.Bounds.Width, 2, 3);
            Assert.Equal(dot.Bounds.Width, dot.Bounds.Height);
            AssertContrast(Composite(dot.Fill, surface), surface, 3);
        }
        var line = DividerLine(divider);
        Assert.Equal(1, line.Bounds.Width);
        Assert.InRange(line.TranslatePoint(default, window)!.Value.X, split - 1, split);
    }, "Vanda Blue");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task WholeDividerHighlightsForHoverDragAndKeyboardFocus(bool dark) => InCollectionWindow(window =>
    {
        window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        var divider = window.FindControl<Thumb>("Divider")!;
        var list = window.FindControl<ListBox>("OrchidList")!;
        var (bar, thumb) = ListScrollbar(list);
        var width = list.Bounds.Width;
        var line = DividerLine(divider);
        var surface = ColorOf(window.Background);
        var idle = Composite(line.Background, surface);

        void CheckHighlight()
        {
            window.UpdateLayout();
            Assert.Equal(2, line.Bounds.Width);
            Assert.Equal(divider.Bounds.Height, line.Bounds.Height);
            var highlight = Composite(line.Background, surface);
            Assert.NotEqual(idle, highlight);
            AssertContrast(highlight, surface, 3);
            Assert.DoesNotContain(divider.GetVisualDescendants().OfType<Ellipse>(), d => d.IsEffectivelyVisible);
        }

        // Grab the edge of the target alongside the scrollbar, not the painted line.
        var start = new Point(divider.TranslatePoint(default, window)!.Value.X + 1,
            thumb.TranslatePoint(default, window)!.Value.Y + 2);
        window.MouseMove(start);
        Assert.True(divider.IsPointerOver);
        Assert.False(bar.IsPointerOver);
        CheckHighlight();
        Assert.Equal(width, list.Bounds.Width);
        window.MouseDown(start, MouseButton.Left);
        var end = start.WithX(start.X + 40);
        window.MouseMove(end, RawInputModifiers.LeftMouseButton);
        CheckHighlight();
        window.MouseUp(end, MouseButton.Left);
        Assert.Equal(width + 40, list.Bounds.Width);
        Assert.Equal(0, bar.Value);
        window.MouseMove(default);
        Assert.Equal(idle, Composite(line.Background, surface));

        Click(window, list.ContainerFromIndex(0)!);
        Press(window, PhysicalKey.Tab);
        Assert.True(divider.IsFocused);
        CheckHighlight();
    }, Enumerable.Repeat("Vanda Blue", 128).ToArray());

    private static Border DividerLine(Thumb divider) =>
        Assert.Single(divider.GetVisualDescendants().OfType<Border>(), b => b.Bounds.Height == divider.Bounds.Height);

    [Theory]
    [InlineData(false, "#FFFFFF", "#6B46C1")]
    [InlineData(true, "#202838", "#C084FC")]
    public Task UnderlineFollowsTheCurrentCollectionWithoutReorderingSections(bool dark, string surface, string accent) =>
        InCollectionWindow(window =>
        {
            window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            window.Width = window.MinWidth;
            window.Height = window.MinHeight;
            window.UpdateLayout();
            var list = window.FindControl<ListBox>("OrchidList")!;
            var more = VisibleButton(window, "More");
            var header = more.GetVisualAncestors().OfType<Border>().First();
            Assert.Equal(Color.Parse(surface), ColorOf(header.Background));
            Assert.NotEqual(ColorOf(window.Background), ColorOf(header.Background));
            Assert.DoesNotContain(header.GetVisualDescendants().OfType<Button>(), b => b.Content is "Activity");

            void Check(bool archived)
            {
                Assert.Null(list.SelectedItem);
                var other = VisibleButton(window, archived ? "My orchids" : "Archive");
                var title = Assert.Single(header.GetVisualDescendants().OfType<TextBlock>(),
                    t => t.IsEffectivelyVisible && t.Text == (archived ? "Archive" : "My orchids"));
                var line = Assert.Single(header.GetVisualDescendants().OfType<Border>(),
                    b => b.IsEffectivelyVisible && b.BorderThickness.Bottom >= 3);
                Assert.Equal(Color.Parse(accent), ColorOf(line.BorderBrush));
                AssertContrast(ColorOf(line.BorderBrush), ColorOf(header.Background), 3);
                AssertReadable(ColorOf(title.Foreground), ColorOf(header.Background));
                Assert.Contains(title, line.GetVisualDescendants());
                Assert.Equal(1, AutomationProperties.GetHeadingLevel(title));
                Assert.Contains(line.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == (archived ? "0" : "2"));
                Control left = archived ? other : line;
                Control right = archived ? line : other;
                Assert.True(left.TranslatePoint(new Point(left.Bounds.Width, 0), right)!.Value.X <= 0);
                Assert.True(right.TranslatePoint(new Point(right.Bounds.Width, 0), more)!.Value.X < 0);
                Assert.True(more.IsEffectivelyEnabled);
            }

            Check(false);
            Application.Current!.Resources["SectionSize"] = 22d;
            Application.Current.Resources["CaptionSize"] = 17d;
            window.UpdateLayout();
            Click(window, VisibleButton(window, "Archive"));
            Check(true);
            VisibleButton(window, "My orchids").Focus(NavigationMethod.Tab);
            Press(window, PhysicalKey.Enter);
            Check(false);
            Assert.True(window.FindControl<TextBox>("SearchInput")!.IsFocused);
        }, "Vanda Blue", "Vanda Blue");

    [Theory]
    [InlineData(false, 1280, 800, 18, 14, 1)]
    [InlineData(false, 720, 600, 19, 14, 1)] // Odd line height exposes a one-pixel baseline shift.
    [InlineData(true, 720, 600, 22, 17, 1)]
    [InlineData(true, 720, 600, 18, 14, 1.5)]
    public Task SwitchingCollectionsKeepsBothLabelsAndTheArchiveIconInPlace(
        bool dark, int width, int height, double sectionSize, double captionSize, double scale) =>
        WithIsolatedCollection(async (window, _) =>
        {
            window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            window.Width = width;
            window.Height = height;
            Application.Current!.Resources["SectionSize"] = sectionSize;
            Application.Current.Resources["CaptionSize"] = captionSize;
            window.SetRenderScaling(scale);
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            Assert.Equal(new Size(width, height), window.Bounds.Size);
            var more = VisibleButton(window, "More");
            var header = more.GetVisualAncestors().OfType<Border>().First();
            Rect Bounds(Control c) => new(c.TranslatePoint(default, window)!.Value, c.Bounds.Size);
            TextBlock Label(string text) => Assert.Single(header.GetVisualDescendants().OfType<TextBlock>(),
                t => t.IsEffectivelyVisible && t.Text == text);

            (Rect Home, Rect Icon, Rect Archive) Positions(string count)
            {
                var home = Label("My orchids");
                var archive = Label("Archive");
                var label = Bounds(archive);
                var icon = Assert.Single(header.GetVisualDescendants().OfType<IconPath>(),
                    p => p.IsEffectivelyVisible && Bounds(p).Right < label.Left && Bounds(p).Top < label.Bottom);
                Assert.Equal(sectionSize, home.FontSize);
                Assert.Equal(sectionSize, archive.FontSize);
                Assert.Equal(home.FontWeight, archive.FontWeight);
                Assert.NotEqual(ColorOf(home.Foreground), ColorOf(archive.Foreground));
                var total = Label(count);
                Assert.True(total.Bounds.Width >= total.TextLayout.Width);
                Assert.True(Bounds(total).Right < Bounds(more).Left);
                return (Bounds(home), Bounds(icon), label);
            }

            var start = Positions("128");
            var add = Bounds(VisibleButton(window, "Add orchid"));
            Assert.True(start.Archive.Right < add.Left || start.Archive.Bottom < add.Top);
            Assert.True(add.Right < Bounds(more).Left);
            Click(window, VisibleButton(window, "Archive"));
            Assert.Equal(start, Positions("0"));
            VisibleButton(window, "My orchids").Focus(NavigationMethod.Tab);
            Press(window, PhysicalKey.Enter);
            Assert.Equal(start, Positions("128"));
        }, Enumerable.Repeat("Vanda Blue", 128).ToArray());

    [Theory]
    [InlineData(1280, 800, false)]
    [InlineData(720, 600, false)]
    [InlineData(720, 600, true)]
    public Task BackFitsTheHeaderGapWithoutMovingTheProfile(int width, int height, bool large) =>
        WithIsolatedCollection(async (window, path) =>
        {
            window.Width = width;
            window.Height = height;
            if (large)
            {
                Application.Current!.Resources["SectionSize"] = 22d;
                Application.Current.Resources["CaptionSize"] = 17d;
            }
            var store = new OrchidStore(path);
            var mother = store.Add("Dendrobium Nobile");
            store.SaveEvent(mother.Id, new(null, "Division", "2022", ""), "Cymbidium Amber");
            var child = store.List()[0];
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            var list = window.FindControl<ListBox>("OrchidList")!;
            var back = window.FindControl<Button>("Back")!;
            var archive = VisibleButton(window, "Archive");
            var add = VisibleButton(window, "Add orchid");
            Rect Bounds(Control c) => new(c.TranslatePoint(default, window)!.Value, c.Bounds.Size);
            Rect[] Positions() => [Bounds(archive), Bounds(add), Bounds(VisibleButton(window, "More")),
                Bounds(window.FindControl<Panel>("ProfileHeading")!), Bounds(VisibleButton(window, "History")),
                Bounds(window.FindControl<Grid>("Facts")!), Bounds(VisibleButton(window, "Edit details")),
                Bounds(window.FindControl<Border>("NotesSection")!), Bounds(list.ContainerFromItem(child)!)];

            Click(window, list.ContainerFromItem(child)!);
            Assert.False(back.IsEffectivelyVisible);
            var direct = Positions();
            Click(window, list.ContainerFromItem(mother)!);
            Click(window, Assert.Single(window.FindControl<StackPanel>("DivisionLinks")!.Children.OfType<Button>()));
            AssertProfile(window, child);
            Assert.True(back.IsEffectivelyVisible);
            Assert.Equal(direct, Positions());
            var full = $"Back to {mother.Name} #{mother.Id}";
            var peer = ControlAutomationPeer.CreatePeerForElement(back)!;
            Assert.Equal(full, peer.GetName());
            Assert.Equal(full, ToolTip.GetTip(back));
            Assert.DoesNotContain(Descendants(peer), p => p.GetName()?.StartsWith("Back", StringComparison.Ordinal) == true);
            // Wide fonts can put Add and More together on the next line, even with Back hidden.
            Assert.True(Bounds(archive).Right <= Bounds(back).Left && Bounds(back).Bottom <= Bounds(archive).Bottom
                && (Bounds(back).Right <= Bounds(add).Left || Bounds(back).Bottom <= Bounds(add).Top),
                $"Archive {Bounds(archive)}, Back {Bounds(back)}, Add {Bounds(add)}");
            var label = Assert.Single(back.GetVisualDescendants().OfType<TextBlock>(),
                t => t.IsEffectivelyVisible && t.Bounds.Width > 0);
            Assert.True(label.Bounds.Width >= label.TextLayout.Width, $"{label.Text} clipped at {label.Bounds}");
            if (width == 1280)
                Assert.Equal(full, label.Text);
            else
                Assert.Contains(label.Text, new[] { $"Back to #{mother.Id}", "Back" });
            Click(window, list.ContainerFromItem(child)!);
            Assert.False(back.IsEffectivelyVisible);
            Assert.Equal(direct, Positions());
        });

    [Theory]
    [InlineData(1280, 14)]
    [InlineData(1280, 17)]
    [InlineData(720, 14)]
    public Task ClosingAddKeepsBackAndHeaderActionsInPlace(int width, double captionSize) =>
        WithIsolatedCollection(async (window, path) =>
        {
            window.Width = width;
            Application.Current!.Resources["CaptionSize"] = captionSize;
            var store = new OrchidStore(path);
            var mother = store.Add("Dendrobium Nobile");
            store.SaveEvent(mother.Id, new(null, "Division", "2022", ""), "Cymbidium Amber");
            await WaitForFeedback(window, window.Show);
            window.UpdateLayout();
            Click(window, window.FindControl<ListBox>("OrchidList")!.ContainerFromItem(mother)!);
            Click(window, Assert.Single(window.FindControl<StackPanel>("DivisionLinks")!.Children.OfType<Button>()));
            var back = window.FindControl<Button>("Back")!;
            var add = VisibleButton(window, "Add orchid");
            var more = VisibleButton(window, "More");
            Point Position(Control c) => c.TranslatePoint(default, window)!.Value;
            var positions = (Position(back), Position(add), Position(more));
            OpenAdd(window);
            Press(window, PhysicalKey.Tab);
            Press(window, PhysicalKey.Escape);
            Assert.True(add.IsFocused);
            Assert.True(back.IsEffectivelyVisible);
            Assert.Equal(positions, (Position(back), Position(add), Position(more)));
            Assert.True(Position(more).X + more.Bounds.Width <= width);
        });

    [Fact]
    public Task LargeNavigationLeavesBothHeaderActionsReadableAtMinimumWidth() => WithIsolatedCollection(async (window, _) =>
    {
        window.Width = window.MinWidth;
        window.Height = window.MinHeight;
        Application.Current!.Resources["SectionSize"] = 22d;
        Application.Current.Resources["CaptionSize"] = 17d;
        await WaitForFeedback(window, window.Show);
        window.UpdateLayout();
        Assert.Equal(window.MinWidth, window.Bounds.Width);
        string[] labels = ["Add orchid", "More"];
        foreach (var label in labels)
        {
            var button = VisibleButton(window, label);
            var text = Assert.Single(button.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == label);
            var end = text.TranslatePoint(new Point(text.TextLayout.Width, 0), button)!.Value.X;
            Assert.True(end <= button.Bounds.Width, $"{label} ends at {end} in a {button.Bounds.Width}-DIP button.");
            var right = button.TranslatePoint(new Point(button.Bounds.Width, 0), window)!.Value;
            Assert.True(right.X <= window.Width, $"{label} ends at {right} in {window.Bounds}.");
        }
    }, Enumerable.Repeat("Vanda Blue", 128).ToArray());

    [Theory]
    [InlineData(false, "#1B407A")]
    [InlineData(true, "#95CDFF")]
    public Task DuplicateRowsKeepAlignedIdsAndSeparateHoverSelectionAndFocus(bool dark, string focus) =>
        InCollectionWindow(window =>
        {
            window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            var list = window.FindControl<ListBox>("OrchidList")!;
            var divider = window.FindControl<Thumb>("Divider")!;
            var selected = Assert.IsType<ListBoxItem>(list.ContainerFromIndex(0));
            var other = Assert.IsType<ListBoxItem>(list.ContainerFromIndex(1));
            var face = Assert.IsType<ContentPresenter>(selected.Presenter);
            var hover = Assert.IsType<ContentPresenter>(other.Presenter);
            selected.FontSize = other.FontSize = 18;
            Application.Current!.Resources["CaptionSize"] = 17d;
            var surface = ColorOf(window.Background);
            foreach (var key in new[] { PhysicalKey.Home, PhysicalKey.End })
            {
                divider.Focus(NavigationMethod.Tab);
                Press(window, key);
                Click(window, other);
                Press(window, PhysicalKey.ArrowUp);
                window.MouseMove(other.TranslatePoint(new Point(20, 10), window)!.Value);
                window.UpdateLayout();
                Assert.True(selected.IsFocused && selected.IsSelected && other.IsPointerOver);
                var tint = Composite(face.Background, surface);
                var highlight = Composite(hover.Background, surface);
                Assert.NotEqual(surface, highlight);
                Assert.NotEqual(tint, highlight);
                Assert.Equal(Color.Parse(focus), ColorOf(face.BorderBrush));
                AssertContrast(ColorOf(face.BorderBrush), tint, 3);
                var marker = Assert.Single(selected.GetVisualDescendants().OfType<Border>(), b => b.Bounds.Width == 3);
                Assert.Equal(20, marker.Bounds.Height);
                Assert.InRange(marker.TranslatePoint(default, selected)!.Value.X, 0, 4);
                Assert.NotEqual(ColorOf(face.BorderBrush), ColorOf(marker.Background));
                AssertContrast(ColorOf(marker.Background), tint, 3);

                foreach (var row in new[] { selected, other })
                {
                    var text = row.GetVisualDescendants().OfType<TextBlock>().ToArray();
                    Assert.Equal(["Vanda Blue", row == selected ? "#124" : "#123"], text.Select(t => t.Text));
                    Assert.Equal(22, text[0].TranslatePoint(default, window)!.Value.X);
                    var end = text[1].TranslatePoint(new Point(text[1].Bounds.Width, 0), row)!.Value.X;
                    Assert.Equal(row.Bounds.Width - 14, end);
                    Assert.Equal(17, text[1].FontSize);
                    Assert.True(text[1].Bounds.Width >= text[1].TextLayout.Width);
                    foreach (var part in text)
                    {
                        Assert.Equal(row == selected ? FontWeight.SemiBold : FontWeight.Normal, part.FontWeight);
                        AssertReadable(ColorOf(part.Foreground), row == selected ? tint : highlight);
                    }
                }
                Press(window, PhysicalKey.Tab);
                Assert.True(divider.IsFocused && marker.IsEffectivelyVisible && selected.IsSelected);
                Assert.Equal(tint, Composite(face.Background, surface));
                Assert.NotEqual(Color.Parse(focus), (face.BorderBrush as ISolidColorBrush)?.Color);
            }
        }, [.. Enumerable.Repeat("Cattleya José María ‘Étoile de la Méditerranée’", 122), "Vanda Blue", "Vanda Blue"]);

    [Theory]
    [InlineData(false, "#EDE7FB", "#5D3CAF")]
    [InlineData(true, "#392E56", "#D5ABFF")]
    public Task SelectedPlantAndIdUseTheTintedListPalette(bool dark, string tint, string ink) =>
        InCollectionWindow(window =>
        {
            window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            var list = window.FindControl<ListBox>("OrchidList")!;
            list.SelectedIndex = 0;
            window.UpdateLayout();
            var row = Assert.IsType<ListBoxItem>(list.ContainerFromIndex(0));
            var face = Assert.IsType<ContentPresenter>(row.Presenter);
            var fill = Composite(face.Background, ColorOf(window.Background));
            Assert.Equal(Color.Parse(tint), fill);
            var text = row.GetVisualDescendants().OfType<TextBlock>().ToArray();
            Assert.Equal(["Vanda", "#2"], text.Select(t => t.Text));
            foreach (var part in text)
            {
                Assert.Equal(Color.Parse(ink), ColorOf(part.Foreground));
                AssertReadable(Composite(part.Foreground, fill), fill);
            }
            Assert.InRange(row.Bounds.Height, 40, 42);
            row.Focus(NavigationMethod.Tab);
            AssertContrast(Composite(face.BorderBrush, fill), fill, 3);
            list.SelectedIndex = 1;
            Assert.NotEqual(ColorOf(text[0].Foreground), ColorOf(text[1].Foreground));
        }, "Vanda", "Vanda");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task DisabledDraftRemainsReadableWhileSaving(bool dark) =>
        WithIsolatedCollection(async (window, _) =>
        {
            Application.Current!.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            var editor = await OpenNotes(window);
            var draft = editor.FindControl<TextBox>("NotesInput")!;
            draft.Text = "Small chip in the blue pot.";
            var entry = editor.FindControl<Grid>("Entry")!;
            entry.IsEnabled = false;
            try
            {
                editor.UpdateLayout();
                Assert.False(draft.IsEffectivelyEnabled);
                var text = Assert.Single(draft.GetVisualDescendants().OfType<TextPresenter>());
                var edge = draft.GetVisualDescendants().OfType<Border>().First(b => b.BorderThickness.Left > 0);
                var fill = Composite(edge.Background, ColorOf(editor.Background));
                AssertReadable(Composite(text.Foreground, fill, text.Opacity), fill);
                AssertContrast(Composite(edge.BorderBrush, fill), fill, 3);
            }
            finally
            {
                entry.IsEnabled = true;
                editor.Close();
            }
        }, "Vanda");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task LockedDivisionTypeStaysReadableDuringEventEditing(bool dark) =>
        WithIsolatedCollection(async (window, path) =>
        {
            Application.Current!.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            await WaitForFeedback(window, window.Show);
            var store = new OrchidStore(path);
            var editor = new EventWindow
            {
                DataContext = Assert.Single(store.List()),
                Store = store,
                Original = new HistoryEntry(1, "Division", null, ""),
                HasChildren = true
            };
            _ = editor.ShowDialog(window);
            editor.UpdateLayout();
            var kind = editor.FindControl<ComboBox>("Kind")!;
            Assert.False(kind.IsEffectivelyEnabled);
            var label = Assert.Single(kind.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "Division");
            var surface = ColorOf(editor.Background);
            foreach (var border in kind.GetVisualDescendants().OfType<Border>().Where(b => b.Bounds.Size == kind.Bounds.Size))
                if (border.Background is ISolidColorBrush brush)
                    surface = Composite(brush, surface, border.Opacity);
            AssertReadable(Composite(label.Foreground, surface, label.Opacity), surface);
        }, "Vanda");

    [Theory]
    [InlineData(false, "#1B407A")]
    [InlineData(true, "#95CDFF")]
    public Task FieldOutlineFollowsFocusAcrossTheArchiveEditor(bool dark, string focus) =>
        WithIsolatedCollection(async (window, _) =>
        {
            Application.Current!.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            var editor = await OpenProfileEditor(window, "Archive orchid");
            var reason = editor.FindControl<ComboBox>("Reason")!;
            var date = editor.FindControl<TextBox>("DateInput")!;
            var note = editor.FindControl<TextBox>("NoteInput")!;
            var surface = ColorOf(editor.Background);

            void Check(Control field)
            {
                var edge = field.GetVisualDescendants().OfType<Border>().First(b => b.BorderThickness.Left > 0);
                var fill = Composite(edge.Background, surface);
                var outline = Composite(edge.BorderBrush, fill);
                if (field.IsKeyboardFocusWithin)
                {
                    Assert.Equal(Color.Parse(focus), outline);
                    Assert.True(edge.BorderThickness.Left >= 2);
                    Assert.Equal(ColorOf(window.Background), fill);
                }
                else
                    Assert.NotEqual(Color.Parse(focus), outline);
                AssertContrast(outline, surface, 3);
                AssertContrast(outline, fill, 3);
            }

            Assert.True(reason.IsKeyboardFocusWithin);
            Check(reason);
            Press(editor, PhysicalKey.Tab);
            Assert.True(date.IsFocused);
            Check(reason);
            Check(date);
            Check(note);
            Press(editor, PhysicalKey.Tab);
            Press(editor, PhysicalKey.Tab);
            Assert.True(note.IsFocused);
            Check(date);
            Check(note);
        }, "Vanda");
}
