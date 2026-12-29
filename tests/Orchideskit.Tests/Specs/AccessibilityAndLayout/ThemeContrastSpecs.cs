using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Harness.HeadlessCollectionHarness;

namespace Orchideskit.Tests.Specs.AccessibilityAndLayout;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class ThemeContrastSpecs
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task HistoryIconsAndLabelsRemainLegibleWhenSystemHighContrastChanges(bool dark) =>
        CollectionAppDriver.RunWithMixedHistoryAsync(app =>
        {
            app.ShowHistoryTheme(dark);
            var resources = Application.Current!.Resources;
            var normal = ReadAndCheck();
            CollectionAppDriver.HistoryIcon[] high;
            try
            {
                resources["HighContrast"] = true;
                high = ReadAndCheck();
            }
            finally
            {
                resources["HighContrast"] = false;
            }
            Assert.Equal(normal, ReadAndCheck());
            foreach (var (before, after) in normal.Zip(high))
            {
                Assert.Equal(before.Shape, after.Shape);
                Assert.NotEqual((before.Stroke, before.Tint), (after.Stroke, after.Tint));
            }
            return Task.CompletedTask;

            CollectionAppDriver.HistoryIcon[] ReadAndCheck()
            {
                app.Window.UpdateLayout();
                var icons = app.TimelineEntries.Select(app.ReadHistoryIcon).ToArray();
                Assert.NotEmpty(icons);
                foreach (var icon in icons)
                {
                    AssertContrast(icon.Stroke, icon.Tint, 3);
                    AssertReadable(icon.Label, icon.Surface);
                }
                return icons;
            }
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task SharedThemeBrushPairsMeetWcagContrastTargets(bool dark) =>
        CollectionAppDriver.RunAsync(app =>
        {
            var theme = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            app.Window.RequestedThemeVariant = theme;
            app.Window.UpdateLayout();

            var canvas = ResolveColor(app.Window, "SystemRegionBrush", theme);
            var surface = ResolveColor(app.Window, "ProfileSurfaceBrush", theme);
            var primaryInk = ResolveColor(app.Window, "SystemControlForegroundBaseHighBrush", theme);
            var secondaryInk = ResolveColor(app.Window, "SecondaryTextBrush", theme);
            var actionInk = ResolveColor(app.Window, "ActionTextBrush", theme);
            var accentFill = ResolveColor(app.Window, "SystemControlBackgroundAccentBrush", theme);
            var accentInk = ResolveColor(app.Window, "AccentButtonForeground", theme);
            var accentHover = ResolveColor(app.Window, "AccentButtonBackgroundPointerOver", theme);
            var accentPressed = ResolveColor(app.Window, "AccentButtonBackgroundPressed", theme);
            var tintFill = ResolveColor(app.Window, "SystemControlHighlightListAccentLowBrush", theme);
            var disabledFill = ResolveColor(app.Window, "ButtonBackgroundDisabled", theme);
            var disabledInk = ResolveColor(app.Window, "ButtonForegroundDisabled", theme);
            var disabledEdge = ResolveColor(app.Window, "ButtonBorderBrushDisabled", theme);
            var controlEdge = ResolveColor(app.Window, "ControlEdgeBrush", theme);
            var focusRing = ResolveColor(app.Window, "FocusBrush", theme);
            var scrollThumb = ResolveColor(app.Window, "ScrollThumbBrush", theme);

            // Text pairs: WCAG AA >= 4.5:1.
            AssertReadable(primaryInk, canvas);
            AssertReadable(primaryInk, surface);
            AssertReadable(secondaryInk, canvas);
            AssertReadable(secondaryInk, surface);
            AssertReadable(actionInk, surface);
            AssertReadable(actionInk, tintFill);
            AssertReadable(accentInk, accentFill);
            AssertReadable(accentInk, accentHover);
            AssertReadable(accentInk, accentPressed);
            AssertReadable(disabledInk, disabledFill);

            // Non-text UI controls, focus indicators, and scroll thumb: WCAG >= 3.0:1.
            AssertContrast(focusRing, canvas, 3);
            AssertContrast(focusRing, surface, 3);
            AssertContrast(focusRing, tintFill, 3);
            AssertContrast(controlEdge, surface, 3);
            AssertContrast(disabledEdge, disabledFill, 3);
            AssertContrast(scrollThumb, canvas, 3);
            AssertContrast(accentFill, surface, 3);
            return Task.CompletedTask;
        }, "Vanda");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task CheckedOrchidRemainsDistinguishableInBothThemes(bool dark) =>
        CollectionAppDriver.RunAsync(app =>
        {
            var theme = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            app.Window.RequestedThemeVariant = theme;
            var plant = Assert.Single(app.VisibleOrchids);
            app.BeginOrchidSelection();
            app.ClickChoice(plant);
            var choice = Assert.Single(app.Window.GetVisualDescendants().OfType<CheckBox>(),
                c => c.IsEffectivelyVisible && c.IsChecked == true);
            var tint = ResolveColor(choice, "SystemControlHighlightListAccentLowBrush", theme);
            AssertReadable(ResolveColor(choice, "SecondaryTextBrush", theme), tint);
            string[] states = ["", "PointerOver", "Pressed"];
            foreach (var state in states)
            {
                var fill = ResolveColor(choice, $"CheckBoxCheckBackgroundFillChecked{state}", theme);
                var tick = ResolveColor(choice, $"CheckBoxCheckGlyphForegroundChecked{state}", theme);
                AssertContrast(tick, fill, 3);
            }
            return Task.CompletedTask;
        }, "Vanda");

    [Theory]
    [InlineData(720, 600)]
    [InlineData(1280, 800)]
    public Task WorkspaceKeepsPrimaryActionsInsideViewportWithoutClipping(int width, int height) =>
        CollectionAppDriver.RunAsync(async app =>
        {
            await CloseCollection(app.Window);
            var sized = new MainWindow { Width = width, Height = height };
            try
            {
                await WaitForFeedback(sized, sized.Show);
                sized.UpdateLayout();

                string[] headerActions = ["Archive", "Add orchid", "More"];
                foreach (var label in headerActions)
                {
                    var button = Assert.Single(sized.GetVisualDescendants().OfType<Button>(),
                        b => b.IsEffectivelyVisible && Equals(b.Content, label));
                    var origin = CollectionAppDriver.RequireValue(button.TranslatePoint(default, sized));
                    Assert.True(origin.X >= 0 && origin.Y >= 0, $"{label} clipped at top/left ({origin}).");
                    Assert.True(origin.X + button.Bounds.Width <= sized.Bounds.Width, $"{label} overflows right edge.");
                    Assert.True(origin.Y + button.Bounds.Height <= sized.Bounds.Height, $"{label} overflows bottom edge.");
                }
            }
            finally
            {
                await CloseCollection(sized);
            }
        }, "Phalaenopsis 'Léa'");

    private static Color ResolveColor(Control host, string resourceKey, ThemeVariant theme)
    {
        Assert.True(host.TryFindResource(resourceKey, theme, out var resource), $"Missing theme resource '{resourceKey}'.");
        return ColorOf(Assert.IsAssignableFrom<IBrush>(resource));
    }
}
