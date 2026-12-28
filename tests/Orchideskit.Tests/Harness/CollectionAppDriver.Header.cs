using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Xunit;
using IconPath = Avalonia.Controls.Shapes.Path;
using static Orchideskit.Tests.Harness.HeadlessCollectionHarness;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    private static readonly string[] SectionNames = ["My orchids", "Activity", "Archive"];
    private Control Header => Find<Control>("Header");

    public void EnterSelectedProfile()
    {
        Assert.True(OrchidList.IsKeyboardFocusWithin);
        Press(Window, PhysicalKey.Enter);
        Assert.True(ProfileHeadingFocused);
    }

    public void AssertSearchSummary(string expected)
    {
        Assert.Contains(expected, VisibleText(Window));
        var summary = ReadableLabel(Window, expected);
        var input = Find<TextBox>("SearchInput");
        Assert.Equal("Search by name", ControlAutomationPeer.CreatePeerForElement(input).GetName());
        var label = ReadableLabel(Window, "Search by name", allowWrapping: true);
        Assert.Equal(AutomationLiveSetting.Polite, ControlAutomationPeer.CreatePeerForElement(summary).GetLiveSetting());
        var left = WindowBounds(label);
        var right = WindowBounds(summary);
        var field = WindowBounds(input);
        Assert.True(left.Right < right.Left && left.Top < right.Bottom && right.Top < left.Bottom,
            $"Expected {expected} at {right} beside Search by name at {left}.");
        Assert.True(right.Bottom <= field.Top && right.Right <= field.Right,
            $"Expected {expected} at {right} above the search field at {field}.");
    }

    public void AssertActivityWithoutPlantControls()
    {
        Assert.Equal("Activity", CurrentSection);
        Assert.False(Find<TextBox>("SearchInput").IsEffectivelyVisible);
        Assert.DoesNotContain(VisibleText(Window), text => text is "Search by name" or "Add orchid" or "More"
            || text.EndsWith(" total", StringComparison.Ordinal));
    }

    public void AssertNavigationType(double size)
    {
        foreach (var name in SectionNames)
        {
            var label = VisibleLabel(Header, name);
            Assert.Equal(size, label.FontSize);
            Assert.Equal(FontWeight.SemiBold, label.FontWeight);
            AssertReadableLabel(label);
        }
    }

    public void AssertNoNavigationCounts() =>
        Assert.DoesNotContain(VisibleText(Header), text => text.Any(char.IsDigit));

    public (Rect Icon, Rect Label)[] NavigationPositions(string current)
    {
        AssertSectionNavigation(current);
        var line = Assert.Single(Header.GetVisualDescendants().OfType<Border>(),
            b => b.IsEffectivelyVisible && b.BorderThickness.Bottom > b.BorderThickness.Top);
        Assert.True(Window.TryFindResource("SystemControlHighlightAccentBrush", Window.ActualThemeVariant, out var accent));
        Assert.Equal(ColorOf(Assert.IsAssignableFrom<IBrush>(accent)), ColorOf(line.BorderBrush));

        (Rect Icon, Rect Label) Observe(string name)
        {
            var label = ReadableLabel(Header, name);
            Control section = line;
            if (name != current)
            {
                var button = VisibleButton(Header, name);
                Assert.Contains(name, ControlAutomationPeer.CreatePeerForElement(button).GetName(),
                    StringComparison.OrdinalIgnoreCase);
                section = button;
            }
            var icon = Assert.Single(section.GetVisualDescendants().OfType<IconPath>(), p => p.IsEffectivelyVisible);
            AssertInWindow(icon);
            Assert.NotNull(icon.Data);
            Assert.True(icon.Opacity > 0 && icon.StrokeThickness > 0);
            Assert.Equal(ColorOf(label.Foreground), ColorOf(icon.Stroke));
            var glyph = WindowBounds(icon);
            var text = WindowBounds(label);
            Assert.True(glyph.Right < text.Left && glyph.Top < text.Bottom && text.Top < glyph.Bottom,
                $"Expected a leading icon at {glyph} beside {name} at {text}.");
            var tab = WindowBounds(section);
            Assert.True(Math.Abs((glyph.Left - tab.Left) - (tab.Right - text.Right)) < glyph.Width,
                $"Unexpected empty space around {name} in {tab}, with icon at {glyph} and text at {text}.");
            return (glyph, text);
        }

        var positions = SectionNames.Select(Observe).ToArray();
        var home = positions[0];
        var activity = positions[1];
        var archive = positions[2];
        Assert.Equal(home.Icon.Size, activity.Icon.Size);
        Assert.Equal(home.Icon.Size, archive.Icon.Size);
        // Leave at least one icon's width between sections, with no extra badge slot.
        var firstGap = activity.Icon.Left - home.Label.Right;
        var secondGap = archive.Icon.Left - activity.Label.Right;
        var innerGap = home.Label.Left - home.Icon.Right;
        Assert.True(Math.Min(firstGap, secondGap) >= home.Icon.Width && Math.Abs(firstGap - secondGap) < innerGap,
            $"Section gaps were {firstGap} and {secondGap}, with {innerGap} between icon and label.");
        if (current != "Activity")
        {
            var more = WindowBounds(VisibleButton(Header, "More"));
            ReadableLabel(Header, "More");
            Assert.True(new Rect(Window.Bounds.Size).Contains(more));
            Assert.True(archive.Label.Right < more.Left || archive.Label.Bottom < more.Top);
            if (current == "My orchids")
            {
                var add = WindowBounds(VisibleButton(Header, "Add orchid"));
                ReadableLabel(Header, "Add orchid");
                Assert.True(new Rect(Window.Bounds.Size).Contains(add));
                Assert.True(archive.Label.Right < add.Left || archive.Label.Bottom < add.Top);
                Assert.True(add.Right < more.Left && add.Top < more.Bottom && more.Top < add.Bottom);
            }
            else
                Assert.DoesNotContain("Add orchid", VisibleText(Header));
        }
        return positions;
    }

    private Rect WindowBounds(Control control) =>
        new(RequireValue(control.TranslatePoint(default, Window)), control.Bounds.Size);

    private static TextBlock VisibleLabel(Control scope, string text) =>
        Assert.Single(scope.GetVisualDescendants().OfType<TextBlock>(), t => t.IsEffectivelyVisible && t.Text == text);

    private TextBlock ReadableLabel(Control scope, string text, bool allowWrapping = false)
    {
        var label = VisibleLabel(scope, text);
        AssertReadableLabel(label, allowWrapping);
        return label;
    }

    private void AssertReadableLabel(TextBlock label, bool allowWrapping = false)
    {
        AssertInWindow(label);
        if (!allowWrapping)
            Assert.Single(label.TextLayout.TextLines);
        Assert.DoesNotContain(label.TextLayout.TextLines, line => line.HasCollapsed);
        Assert.True(label.Bounds.Width >= label.TextLayout.Width && label.Bounds.Height >= label.TextLayout.Height,
            $"Expected {label.Text} to fit at {label.Bounds}.");
    }
}
