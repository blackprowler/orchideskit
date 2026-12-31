using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(SidebarPhotoCollectionDefinition.Name)]
public sealed class SidebarThumbnailChoiceSpecs(SidebarPhotoFixture photos)
{
    private static void SeedChoices(string db)
    {
        SeedPair(db);
        Sql(db, """
            UPDATE orchids SET name = 'Vanda Blue Cascade';
            INSERT INTO orchids (id, name) VALUES (3, 'Cattleya Snow');
            INSERT INTO events (id, orchid_id, kind, event_date, note, fertilizer)
                VALUES (40, 17, 'Bloom', '2022-05', 'First bloom', '');
            """);
        var store = new OrchidStore(db);
        store.Import(17, 40, [(Download(db, "bloom.jpg", Camera(3)), null, "")]);
        store.Import(5, null, [(Download(db, "main.jpg", Camera(6)), null, "")]);
    }

    [Fact]
    public Task CheckingSameNameOrchidsShowsTheSavedMainAndKeepsTheEventOnlyPlantAtTheSprout() =>
        photos.Renderer.InvokeAsync(InspectChoicePixelsAsync);

    private static Task InspectChoicePixelsAsync() =>
        CollectionAppDriver.RunWithSetupAsync(SeedChoices, async app =>
        {
            app.BeginOrchidSelection(byKeyboard: true);
            await app.AssertSidebarPixelsAsync(5, "BRYG");
            await app.AssertSidebarSproutAsync(17);
            app.Search("Snow");
            await app.AssertSidebarSproutAsync(3);
            app.Search("Blue");
            await app.AssertSidebarPixelsAsync(5, "BRYG");
            await app.AssertSidebarSproutAsync(17);
            app.AssertSelectionReview();
        }, entryPoint: typeof(SkiaPhotoReview));

    [Theory]
    [InlineData(720, 600, true)]
    [InlineData(1280, 800, false)]
    public Task NarrowCheckboxRowsKeepNotesOneTabStopAndChecksAcrossFilteringUntilCancelled(
        int width, int height, bool dark) =>
        photos.Renderer.RunSidebarLayoutAsync(ExerciseChoicesAsync, width, height, dark);

    private static Task ExerciseChoicesAsync(int width, int height, bool dark, bool skia) =>
        CollectionAppDriver.RunWithSetupAsync(SeedChoices, async app =>
        {
            app.ShowHistoryTheme(dark);
            app.EnlargeProfileText();
            var basket = app.VisibleOrchids.Single(plant => plant.Notes == "White basket");
            var chipped = app.VisibleOrchids.Single(plant => plant.Notes == "Chipped pot");
            app.BeginOrchidSelection(byKeyboard: true);
            app.Search("Blue");
            await app.AssertNarrowPhotoChoicesAsync(chipped, basket);
            app.ClickChoicePhotoOnce(chipped);
            app.AssertSelectionReview(chipped);
            Assert.False(app.ChoiceChecked(basket));

            app.Search("Snow");
            app.AssertSelectionReview(chipped);
            app.Search("Blue");
            app.TabFromSearchToFilteredResults();
            Assert.True(app.ChoiceFocused(basket));
            app.MoveChoiceDown();
            Assert.True(app.ChoiceFocused(chipped));
            Assert.True(app.ChoiceChecked(chipped));
            Assert.False(app.ChoiceChecked(basket));
            app.MoveChoiceUp();
            Assert.True(app.ChoiceFocused(basket));
            app.ToggleFocusedChoice();
            app.AssertSelectionReview(chipped, basket);
            app.TabOutOfPhotoChoices();
            app.CancelOrchidSelection();
            Assert.False(app.HasVisibleChoices);
            await app.AssertSidebarSproutAsync(basket.Id);
            app.BeginOrchidSelection(byKeyboard: true);
            app.AssertSelectionReview();
            Assert.False(app.ChoiceChecked(chipped));
            Assert.False(app.ChoiceChecked(basket));
        }, new(width, height), skia ? typeof(SkiaPhotoReview) : null);
}
