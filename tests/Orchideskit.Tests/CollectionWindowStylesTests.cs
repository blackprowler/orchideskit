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

namespace Orchideskit.Tests;

public sealed partial class CollectionWindowTests
{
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
        Assert.Equal(4, facts.Length);
        foreach (var icon in facts)
        {
            Assert.Equal(AccessibilityView.Raw, AutomationProperties.GetAccessibilityView(icon));
            AssertContrast(Composite(icon.Stroke, surface), surface, 3);
        }

        string[] labels = ["History", "Archive orchid", "Edit notes"];
        foreach (var label in labels)
        {
            var button = VisibleButton(window, label);
            var peer = ControlAutomationPeer.CreatePeerForElement(button)!;
            Assert.Equal(label, peer.GetName());
            // Linux AT-SPI also exposes raw peers, including non-control labels.
            Assert.DoesNotContain(Descendants(peer), p => p.GetName() == label);
            var icon = Assert.Single(button.GetVisualDescendants().OfType<IconPath>());
            Assert.Equal(AccessibilityView.Raw, AutomationProperties.GetAccessibilityView(icon));
            Assert.True(icon.IsEffectivelyVisible && icon.Data != null && icon.Bounds.Width > 0);
            var text = Assert.Single(button.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == label);
            Assert.True(icon.TranslatePoint(new Point(icon.Bounds.Width, 0), text)!.Value.X < 0);
            AssertContrast(Composite(icon.Stroke, surface), surface, 3);
            AssertReadable(Composite(text.Foreground, surface), surface);
            var face = Assert.IsType<ContentPresenter>(button.Presenter);
            if (label != "History")
                Assert.Equal(surface, Composite(face.BorderBrush, surface));
        }
    }, "Vanda");

    [Theory]
    [InlineData(false, "#5D3CAF")]
    [InlineData(true, "#D5ABFF")]
    public Task LightweightEditIconFollowsItsLabelAcrossPointerStates(bool dark, string ink) =>
        InCollectionWindow(window =>
        {
            window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            Click(window, window.FindControl<ListBox>("OrchidList")!.ContainerFromIndex(0)!);
            var button = VisibleButton(window, "Edit notes");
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
            dialog.UpdateLayout();
            var cancel = VisibleButton(dialog, "Cancel");
            var replace = VisibleButton(dialog, "Replace collection");
            Assert.True(cancel.IsFocused);
            Assert.Equal(18, cancel.FontSize);
            AssertFits(dialog, cancel);
            AssertFits(dialog, replace);
            var destination = dialog.FindControl<TextBlock>("Destination")!;
            Assert.True(destination.FindAncestorOfType<ScrollViewer>()!.Viewport.Height >= destination.FontSize);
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
    public Task ListThumbGainsContrastWithoutShrinkingItsHitArea(bool dark) => InCollectionWindow(window =>
    {
        window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        var list = window.FindControl<ListBox>("OrchidList")!;
        var (_, thumb) = ListScrollbar(list);
        var face = Assert.Single(thumb.GetVisualDescendants().OfType<Border>());
        var surface = ColorOf(window.Background);
        var idle = Composite(face.Background, surface);
        Assert.Equal(4, face.Bounds.Width);
        AssertContrast(idle, surface, 3);
        Assert.True(thumb.Bounds.Width >= 16);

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
        var list = window.FindControl<ListBox>("OrchidList")!;
        var (bar, thumb) = ListScrollbar(list);
        var face = Assert.Single(thumb.GetVisualDescendants().OfType<Border>());
        var surface = ColorOf(window.Background);
        var width = bar.Bounds.Width;

        // The headless platform has no system contrast switch. Exercise the live style change.
        list.Classes.Set("highContrast", true);
        window.UpdateLayout();
        Assert.Equal(8, face.Bounds.Width);
        AssertContrast(Composite(face.Background, surface), surface, 7);
        window.MouseMove(thumb.TranslatePoint(new Point(2, 2), window)!.Value);
        window.UpdateLayout();
        Assert.Equal(12, face.Bounds.Width);
        AssertContrast(Composite(face.Background, surface), surface, 7);
        Assert.Equal(width, bar.Bounds.Width);
        window.MouseMove(default);
        list.Classes.Set("highContrast", false);
        window.UpdateLayout();
        Assert.Equal(4, face.Bounds.Width);
    }, Enumerable.Repeat("Vanda Blue", 30).ToArray());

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
            editor.FindControl<Grid>("Entry")!.IsEnabled = false;
            editor.UpdateLayout();
            var text = Assert.Single(draft.GetVisualDescendants().OfType<TextPresenter>());
            var edge = draft.GetVisualDescendants().OfType<Border>().First(b => b.BorderThickness.Left > 0);
            var fill = Composite(edge.Background, ColorOf(editor.Background));
            AssertReadable(Composite(text.Foreground, fill, text.Opacity), fill);
            AssertContrast(Composite(edge.BorderBrush, fill), fill, 3);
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
