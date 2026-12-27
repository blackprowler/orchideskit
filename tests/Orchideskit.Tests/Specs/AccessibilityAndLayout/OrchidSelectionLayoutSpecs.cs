using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Orchideskit.Tests.Harness;
using Xunit;

namespace Orchideskit.Tests.Specs.AccessibilityAndLayout;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class OrchidSelectionLayoutSpecs
{
    [Fact]
    public Task NarrowingTheWorkspaceKeepsTheFocusedCheckedOrchidInView() =>
        CollectionAppDriver.RunWithSetupAsync(path =>
        {
            var store = new OrchidStore(path);
            store.Add("Cattleya José María ‘Étoile de la Méditerranée’");
            for (var i = 0; i < 32; i++)
                store.Add($"Cattleya {i}");
        }, app =>
        {
            var last = app.VisibleOrchids[^1];
            app.BeginOrchidSelection();
            app.Search("cat");
            app.TabFromSearchToFilteredResults();
            var window = app.Window;
            window.KeyPressQwerty(PhysicalKey.End, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.End, RawInputModifiers.None);
            app.ToggleFocusedChoice();
            var workspace = CollectionAppDriver.Require(window.FindControl<Grid>("Workspace"));

            foreach (var size in new Size[] { new(1280, 800), new(720, 600), new(1280, 800) })
            {
                workspace.Width = size.Width;
                workspace.Height = size.Height;
                window.UpdateLayout();
                Assert.True(app.ChoiceFocused(last));
                Assert.True(app.ChoiceChecked(last));
                Assert.Equal("33 matches", app.MatchCount);
                app.AssertSelectionReview(last);

                var choice = Assert.IsType<CheckBox>(window.FocusManager?.GetFocusedElement());
                var viewport = CollectionAppDriver.Require(choice.FindAncestorOfType<ScrollViewer>());
                var origin = CollectionAppDriver.RequireValue(choice.TranslatePoint(default, viewport));
                Assert.InRange(origin.Y, 0, viewport.Viewport.Height - choice.Bounds.Height);
            }
            return Task.CompletedTask;
        }, new(1280, 800));
}
