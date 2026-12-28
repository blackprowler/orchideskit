using Orchideskit.Tests.Harness;
using Xunit;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class ActivitySelectionReviewSpecs
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task UndoAfterArchivingTheFirstOrchidDuringInspectionRestoresTheRemainingOrder(bool removeLast) =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var a = app.VisibleOrchids.Single(plant => plant.Name == "Alba");
            var b = app.VisibleOrchids.Single(plant => plant.Name == "Bella");
            var c = app.VisibleOrchids.Single(plant => plant.Name == "Cora");
            var removed = removeLast ? c : b;
            var retained = removeLast ? b : c;
            app.OpenStore().SaveEvent(a.Id, new(null, "Bloom", "2024", "First flower"));

            app.BeginOrchidSelection();
            app.ClickChoice(a);
            app.ClickChoice(b);
            app.ClickChoice(c);
            app.AssertSelectionReviewInOrder(a, b, c);
            app.RemoveFromReview(removed);
            app.AssertSelectionReviewInOrder(a, retained);

            await app.OpenActivityAsync();
            app.SelectActivityMember(0, a);
            await app.InspectActivityPlantAsync(a);
            await app.ArchiveSelectedAsync("Sold");
            Assert.DoesNotContain(app.VisibleOrchids, plant => plant.Id == a.Id);
            await app.SelectOrchidAsync(retained.Id);
            var renamed = retained with { Name = "Snow" };
            await app.RenameSelectedAsync(renamed.Name);
            Assert.Equal(renamed, app.SelectedOrchid);

            app.ResumeOrchidSelection();
            app.AssertSelectionReviewInOrder(renamed);
            Assert.True(app.ChoiceChecked(renamed));
            Assert.False(app.ChoiceChecked(removed));
            app.UndoRemoval();
            app.AssertSelectionReviewInOrder(removeLast ? renamed : b, removeLast ? c : renamed);
            Assert.True(app.ChoiceChecked(renamed));
            Assert.True(app.ChoiceChecked(removed));
        }, "Alba", "Bella", "Cora");
}
