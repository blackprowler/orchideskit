using System.Text;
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
    private static readonly string[] HistoryArchiveReasons = ["Sold", "Given away"];

    public static Task RunWithMixedHistoryAsync(Func<CollectionAppDriver, Task> spec) =>
        RunWithSetupAsync(path =>
        {
            var store = new OrchidStore(path);
            var plant = store.Add("Vanda Blue");
            foreach (var kind in HistoryEntry.Kinds)
                Assert.NotNull(store.SaveEvent(plant.Id, new(null, kind, "2023", "")));
            Assert.NotNull(store.SaveEvent(plant.Id, new(null, "Bloom", "2024", "Two buds")));
            foreach (var reason in HistoryArchiveReasons)
            {
                Assert.True(store.Archive(plant.Id, reason, "2025", ""));
                Assert.True(store.Restore(plant.Id));
            }
        }, async app =>
        {
            await app.SelectOrchidAsync(Assert.Single(app.VisibleOrchids).Id);
            await spec(app);
        });

    public void ShowHistoryTheme(bool dark)
    {
        Window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        Window.UpdateLayout();
    }

    public void DraftHistoryType(HistoryEntry entry, string kind)
    {
        Assert.True(TimelineAction(entry, "Edit").Focus(NavigationMethod.Tab));
        Press(Window, PhysicalKey.Enter);
        PopulateEventDialog(EventDialog, kind, null, null, null);
        Assert.Equal(kind, Require(EventDialog.FindControl<ComboBox>("Kind")).SelectedItem);
    }

    public sealed record HistoryIcon(string Shape, Color Stroke, Color Tint, Color Label, Color Surface);

    public HistoryIcon ReadHistoryIcon(HistoryEntry entry)
    {
        // Two restorations on the same day have equal values and no event ID.
        var row = Assert.Single(Find<ItemsControl>("Timeline").GetRealizedContainers(),
            item => ReferenceEquals(item.DataContext, entry));
        var label = Assert.Single(row.GetVisualDescendants().OfType<TextBlock>(),
            t => t.IsEffectivelyVisible && t.Text == entry.Kind);
        var icon = Assert.Single(row.GetVisualDescendants().OfType<IconPath>(), p => p.IsEffectivelyVisible);
        var circle = Require(icon.FindAncestorOfType<Border>());
        Assert.Equal(circle.Bounds.Width, circle.Bounds.Height);
        var radii = circle.CornerRadius;
        Assert.All(new[] { radii.TopLeft, radii.TopRight, radii.BottomLeft, radii.BottomRight },
            radius => Assert.True(radius >= circle.Bounds.Width / 2));
        Assert.False(icon.Focusable);
        Assert.Equal(AccessibilityView.Raw, AutomationProperties.GetAccessibilityView(icon));
        Assert.Single(Names(ControlAutomationPeer.CreatePeerForElement(row)), name => name == entry.Kind);
        if (entry.EventId is null)
            Assert.DoesNotContain(row.GetVisualDescendants().OfType<Button>(), b => b.IsEffectivelyVisible);
        else
            Assert.Equal($"Edit {entry.Kind}, {entry.DateText}", AccessibleName(VisibleButton(row, "Edit")));

        var surface = ColorOf(Find<Border>("ProfileSurface").Background);
        var tint = circle.Background is null ? surface : Composite(circle.Background, surface, circle.Opacity);
        return new(PathShape(icon), Composite(icon.Stroke, tint, icon.Opacity * circle.Opacity), tint,
            Composite(label.Foreground, surface, label.Opacity), surface);

        static IEnumerable<string?> Names(AutomationPeer peer) =>
            peer.GetChildren().SelectMany(Names).Prepend(peer.GetName());
    }

    // Headless FillContains samples the bound path's points. Inspect the painted strokes natively.
    private static string PathShape(IconPath icon)
    {
        var geometry = Require(icon.Data);
        Assert.True(icon.StrokeThickness > 0);
        var shape = new StringBuilder();
        for (var y = 0; y < icon.Bounds.Height; y++)
            for (var x = 0; x < icon.Bounds.Width; x++)
                shape.Append(geometry.FillContains(new Point(x + 0.5, y + 0.5)) ? '#' : '.');
        var result = shape.ToString();
        Assert.Contains('#', result);
        return result;
    }

    public void AssertOtherIconsMatchTheirLabels()
    {
        var facts = Find<Grid>("Facts");
        var factInk = ColorOf(Assert.Single(facts.GetVisualDescendants().OfType<TextBlock>(),
            t => t.Text == "Bought from").Foreground);
        var icons = facts.GetVisualDescendants().OfType<IconPath>().ToArray();
        Assert.NotEmpty(icons);
        Assert.All(icons, icon => Assert.Equal(factInk, ColorOf(icon.Stroke)));
        Assert.Equal(ColorOf(Find<TextBlock>("CollectionTitle").Foreground), ColorOf(Find<IconPath>("SectionIcon").Stroke));
        var action = VisibleButton(Window, "Add event");
        var text = Assert.Single(action.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "Add event");
        Assert.Equal(ColorOf(text.Foreground), ColorOf(Assert.Single(action.GetVisualDescendants().OfType<IconPath>()).Stroke));
    }
}
