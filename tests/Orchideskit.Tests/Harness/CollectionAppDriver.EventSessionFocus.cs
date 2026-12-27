using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    public void AssertFocusedReceiptOpensWithEnter(string kind, Orchid[] plants)
    {
        var summary = $"{kind} saved to {Quantity(plants.Length)}.";
        var confirmation = Assert.Single(Window.GetVisualDescendants().OfType<Button>(), b =>
            b.IsEffectivelyVisible && ControlAutomationPeer.CreatePeerForElement(b).GetName() == summary);
        Assert.Empty(NamedLists(Window, "Saved orchids"));
        Assert.Multiple(
            () => Assert.Same(confirmation, Window.FocusManager?.GetFocusedElement()),
            () => AssertFullyVisible(confirmation, Find<ScrollViewer>("Profile")),
            () =>
            {
                Press(Window, PhysicalKey.Enter);
                AssertNamedPlants(Window, "Saved orchids", plants);
            });
    }

    public void TabToRemoveAndAssertRecipientVisible(Orchid plant)
    {
        var dialog = EventDialog;
        var recipients = Assert.Single(NamedLists(dialog, "Event recipients"));
        var row = Require(recipients.ContainerFromItem(plant));
        var remove = Assert.Single(row.GetVisualDescendants().OfType<Button>(), b =>
            ControlAutomationPeer.CreatePeerForElement(b).GetName() == $"Remove {plant.Name} #{plant.Id} from event");
        var visited = new HashSet<IInputElement?>();
        while (!remove.IsFocused && visited.Add(dialog.FocusManager?.GetFocusedElement()))
            Press(dialog, PhysicalKey.Tab);
        Assert.Same(remove, dialog.FocusManager?.GetFocusedElement());

        var viewport = Require(recipients.FindAncestorOfType<ScrollViewer>());
        Assert.True(row.Bounds.Height <= viewport.Viewport.Height);
        AssertFullyVisible(remove, viewport);
        foreach (var part in new[] { plant.Name, $"#{plant.Id}" })
        {
            var label = Assert.Single(row.GetVisualDescendants().OfType<TextBlock>(), text =>
                text.IsEffectivelyVisible && text.Text?.Contains(part, StringComparison.Ordinal) == true);
            Assert.DoesNotContain(label.TextLayout.TextLines, line => line.HasCollapsed);
            AssertFullyVisible(label, viewport);
        }
    }

    private static void AssertFullyVisible(Control control, ScrollViewer viewer)
    {
        var bounds = new Rect(RequireValue(control.TranslatePoint(default, viewer)), control.Bounds.Size);
        var target = control is TextBlock label
            ? $"{label.Text} ({label.TextLayout.TextLines.Count} lines)" : control.Name;
        Assert.True(bounds.Width > 0 && bounds.Height > 0 && new Rect(viewer.Viewport).Contains(bounds),
            $"Expected {target} at {bounds} inside {viewer.Viewport}.");
    }
}
