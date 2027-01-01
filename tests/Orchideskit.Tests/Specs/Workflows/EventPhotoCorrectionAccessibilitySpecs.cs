using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Workflows.EventPhotoCorrectionScenario;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class EventPhotoCorrectionAccessibilitySpecs
{
    [Fact]
    public Task ActionNamesIdentifyTheFirstPhotoOnOpenAndAfterMoveCancellationAndFollowArrowKeys() =>
        Run(SeedHistory, async app =>
        {
            await app.SelectOrchidAsync(5);
            var source = Entry(app);
            await app.ManageEventPhotosAsync(source, 3, keyboard: false);
            app.AssertEventPhotoActionNames(3);

            await app.ChooseMoveDestinationAsync(source, Entry(app, 41), keyboard: true);
            await app.CancelEventCorrectionAsync("Move", 3, keyboard: true);
            app.AssertEventPhotoActionNames(3);

            await app.SelectManagedPhotoAsync(1, 5, "Opened today", keyboard: true);
            app.AssertEventPhotoActionNames(5);
            await app.SelectManagedPhotoAsync(0, 3, "Bloom caption", keyboard: true);
            app.AssertEventPhotoActionNames(3);
            await app.CancelPhotoManagerAsync(source, keyboard: true);
        });
}
