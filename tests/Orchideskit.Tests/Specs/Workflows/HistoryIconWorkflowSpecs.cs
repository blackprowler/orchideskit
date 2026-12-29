using Orchideskit.Tests.Harness;
using Xunit;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class HistoryIconWorkflowSpecs
{
    private static readonly bool[] LightDarkLight = [false, true, false];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task MixedHistoryGivesEachKindItsOwnColorPairIncludingPurpleBloomAndGreenRepotting(bool dark) =>
        CollectionAppDriver.RunWithMixedHistoryAsync(app =>
        {
            app.ShowHistoryTheme(dark);
            app.AssertOtherIconsMatchTheirLabels();
            var icons = app.TimelineEntries.Select(entry => (entry.Kind, Icon: app.ReadHistoryIcon(entry))).ToArray();
            Assert.All(icons, item => Assert.NotEqual(item.Icon.Surface, item.Icon.Tint));
            var categories = icons.GroupBy(item => item.Kind.StartsWith("Archived: ", StringComparison.Ordinal)
                ? "Archived" : item.Kind);
            var pairs = categories.Select(group =>
                Assert.Single(group.Select(item => (item.Icon.Stroke, item.Icon.Tint)).Distinct())).ToArray();
            Assert.Equal(8, pairs.Length);
            Assert.Distinct(pairs);

            var blooms = icons.Where(item => item.Kind == "Bloom").Select(item => item.Icon).ToArray();
            Assert.Equal(2, blooms.Length);
            Assert.Equal(blooms[0], blooms[1]);
            var bloom = blooms[0];
            var repotting = Assert.Single(icons, item => item.Kind == "Repotting").Icon;
            Assert.True(bloom.Stroke.B > bloom.Stroke.R && bloom.Stroke.R > bloom.Stroke.G, $"Expected purple, got {bloom.Stroke}");
            Assert.True(repotting.Stroke.G > Math.Max(repotting.Stroke.R, repotting.Stroke.B), $"Expected green, got {repotting.Stroke}");
            Assert.NotEqual(bloom.Tint, repotting.Tint);
            return Task.CompletedTask;
        });

    [Fact]
    public Task ShapesDistinguishAllKindsWithoutColorIncludingPestControlAndAutomaticEntries() =>
        CollectionAppDriver.RunWithMixedHistoryAsync(app =>
        {
            var entries = app.TimelineEntries;
            var sold = app.ReadHistoryIcon(Assert.Single(entries, e => e.Kind == "Archived: Sold"));
            Assert.Equal(sold, app.ReadHistoryIcon(Assert.Single(entries, e => e.Kind == "Archived: Given away")));
            var restored = entries.Where(e => e.Kind == "Restored").Select(app.ReadHistoryIcon).ToArray();
            Assert.Equal(2, restored.Length);
            Assert.Equal(restored[0], restored[1]);

            var manual = HistoryEntry.Kinds.ToDictionary(kind => kind,
                kind => app.ReadHistoryIcon(entries.First(e => e.Kind == kind)));
            Assert.NotEqual(sold.Shape, manual["Pest control"].Shape);
            Assert.Distinct(manual.Values.Select(icon => icon.Shape).Append(sold.Shape).Append(restored[0].Shape));
            return Task.CompletedTask;
        });

    [Fact]
    public Task OnlySavingChangesTheSameEventsIconTintAndLabelAcrossReopenAndThemeSwitch() =>
        CollectionAppDriver.RunWithMixedHistoryAsync(async app =>
        {
            app.ShowHistoryTheme(dark: false);
            var plant = Assert.Single(app.VisibleOrchids);
            var original = Assert.Single(app.TimelineEntries, e => e.Note == "Two buds");
            var id = CollectionAppDriver.RequireValue(original.EventId);
            var bloom = app.ReadHistoryIcon(original);
            app.DraftHistoryType(original, "Repotting");
            await app.CancelEventAsync();
            Assert.Equal(bloom, app.ReadHistoryIcon(Current()));

            app.DraftHistoryType(original, "Repotting");
            await app.SaveEventDraftAsync();
            var corrected = Current();
            Assert.Equal(original with { Kind = "Repotting" }, corrected);
            Assert.True(app.TimelineActionFocused(corrected, "Edit"));
            var saved = app.ReadHistoryIcon(corrected);
            Assert.NotEqual(bloom.Shape, saved.Shape);
            Assert.NotEqual(bloom.Stroke, saved.Stroke);
            Assert.NotEqual(bloom.Tint, saved.Tint);
            Assert.Equal(bloom, app.ReadHistoryIcon(Assert.Single(app.TimelineEntries, e => e.Kind == "Bloom")));

            await app.ReopenAsync();
            await app.SelectOrchidAsync(plant.Id);
            foreach (var dark in LightDarkLight)
            {
                app.ShowHistoryTheme(dark);
                Assert.Equal(corrected, Current());
                var other = Assert.Single(app.TimelineEntries, e => e.Kind == "Repotting" && e.EventId != id);
                var actual = app.ReadHistoryIcon(Current());
                Assert.Equal(app.ReadHistoryIcon(other), actual);
                Assert.Equal(saved.Shape, actual.Shape);
                if (dark)
                    Assert.NotEqual(saved.Tint, actual.Tint);
                else
                    Assert.Equal(saved, actual);
            }

            HistoryEntry Current() => Assert.Single(app.TimelineEntries, e => e.EventId == id);
        });
}
