using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(SidebarPhotoCollectionDefinition.Name)]
public sealed class SidebarThumbnailLayoutSpecs(SidebarPhotoFixture photos)
{
    [Theory]
    [InlineData(720, 600, false)]
    [InlineData(720, 600, true)]
    [InlineData(1280, 800, false)]
    [InlineData(1280, 800, true)]
    public Task OneAccessibleRowKeepsItsSquareAndAlignedIdThroughFocusClicksAndNarrowingAtLargerText(
        int width, int height, bool dark) =>
        photos.Renderer.RunSidebarLayoutAsync(ExerciseRowsAsync, width, height, dark);

    private static Task ExerciseRowsAsync(int width, int height, bool dark, bool skia) =>
        CollectionAppDriver.RunWithSetupAsync(db =>
        {
            var store = new OrchidStore(db);
            Sql(db, """
                WITH RECURSIVE numbers(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM numbers WHERE i < 32)
                INSERT INTO orchids (id, name) SELECT i, 'Orchid' FROM numbers;
                INSERT INTO orchids (id, name) VALUES
                    (122, 'Cattleya José María Étoile de la Méditerranée'),
                    (123, 'Vanda'), (124, 'Vanda');
                """);
            store.Import(124, null, [(Download(db, "main.jpg", Camera()), null, "")]);
        }, app => app.ExerciseSidebarRowsAsync(dark), new(width, height), skia ? typeof(SkiaPhotoReview) : null);
}
