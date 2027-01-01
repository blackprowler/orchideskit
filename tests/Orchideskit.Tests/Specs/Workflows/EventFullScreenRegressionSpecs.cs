using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;
using static Orchideskit.Tests.Specs.Workflows.EventPhotoCorrectionScenario;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class EventFullScreenRegressionSpecs
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task AnUnavailableSuccessorKeepsTheRemovalResultVisibleAndReloadOnlyRestoresThePicture(bool cleanupPending) =>
        Run(SeedHistory, async app =>
        {
            var db = app.DatabasePath;
            var saved = Rows(db);
            var events = ReadEvents(db);
            await app.SelectOrchidAsync(5);
            var bloom = Entry(app);
            await app.EnterHistoryDiaryAsync(bloom, 3, preview: 0, keyboard: true);
            await app.AssertEventDiaryAsync(bloom, numbered: true);
            app.EnterFullScreen(keyboard: true);
            await app.AssertFullScreenEventAsync(bloom, 3, 1, 3, "Bloom caption");
            await app.ReviewDiaryEventRemovalAsync(3, keyboard: true);

            // Only the successor loses its files. The reviewed picture stays readable through removal.
            var successor = Assert.Single(saved, row => row.Id == 5 && row.Event == bloom.EventId);
            var original = Path.Combine(OriginalsFor(db), successor.Key);
            var preview = Path.Combine(PreviewsFor(db), successor.Key + ".jpg");
            try
            {
                File.Move(preview, preview + ".offline");
                File.Move(original, original + ".offline");
                if (cleanupPending)
                    await app.RemoveWithPendingScreenCleanupAsync(Assert.Single(saved, row => row.Id == 3).Key);
                else
                    await app.SaveScreenEventDialogAsync("Remove", keyboard: true);

                Assert.Equal(saved.Where(row => row.Id != 3), Rows(db));
                await app.AssertUnavailableSuccessorAsync(bloom, 5, "Opened today");
                app.AssertScreenRemovalWithRetry(bloom, 3, cleanupPending);
            }
            finally
            {
                if (File.Exists(original + ".offline"))
                    File.Move(original + ".offline", original);
                if (File.Exists(preview + ".offline"))
                    File.Move(preview + ".offline", preview);
            }

            var committed = Rows(db);
            await app.ReloadDiaryPicturesAsync();
            await app.AssertFullScreenEventAsync(bloom, 5, 1, 2, "Opened today");
            app.AssertUsefulDiaryFocus();
            app.ExitFullScreen(escape: true);
            await app.AssertEventDiaryAsync(bloom, numbered: true);
            await app.ReturnToHistoryAsync(bloom, 2, preview: null);
            Assert.Equal(5L, app.SelectedOrchid?.Id);
            Assert.Equal(committed, Rows(db));
            Assert.Equal(events, ReadEvents(db));
        }, new(1280, 800));
}
