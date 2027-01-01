using Avalonia;
using Orchideskit.Tests.Harness;
using Orchideskit.Tests.Specs.Persistence;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

internal static class EventSessionPhotoScenario
{
    internal static HistoryEntry Bloom => new(null, "Bloom", "2022-05", "First flower");

    internal static void SeedTrio(string db)
    {
        SeedPair(db);
        new OrchidStore(db).Add("Vanda Blue");
    }

    internal static Task RunSession(Action<string> seed, Func<CollectionAppDriver, Task> scenario, Size? size = null) =>
        CollectionAppDriver.RunWithSetupAsync(seed, async app =>
        {
            try
            {
                await scenario(app);
            }
            finally
            {
                await app.DismissOpenPhotographedEventAsync();
            }
        }, size);

    // Check the independently recorded event ID, the album row and the bytes on disk for each recipient.
    internal static async Task AssertSessionPhotosAsync(CollectionAppDriver app, HistoryEntry draft,
        params (Orchid Plant, (string Path, string Caption)[] Pictures)[] expected)
    {
        var db = app.DatabasePath;
        var events = ReadSessions(db);
        AssertSession(events, expected.Select(item => item.Plant.Id).ToArray());
        var photos = Rows(db);
        Assert.Equal(expected.Sum(item => item.Pictures.Length), photos.Length);
        Assert.Distinct(photos.Select(photo => photo.Key));
        foreach (var (plant, pictures) in expected)
        {
            var id = Assert.Single(events, row => row.OrchidId == plant.Id).EventId;
            var entry = draft with { EventId = id };
            await app.SelectOrchidAsync(plant.Id);
            Assert.Equal(entry, Assert.Single(app.TimelineEntries));
            await app.AssertEventPicturesAsync(entry, pictures.Length);
            var album = photos.Where(photo => photo.Orchid == plant.Id).ToArray();
            Assert.Equal(pictures.Select(item => item.Caption), album.Select(photo => photo.Caption));
            foreach (var (photo, picture) in album.Zip(pictures))
                AssertAttachment(db, photo, id, picture.Path);
        }
    }

    internal static void AssertAttachment(string db, PhotoFileData.Row photo, long? id, string source)
    {
        Assert.NotNull(id);
        Assert.Equal(id, photo.Event);
        Assert.Null(photo.Date);
        Assert.Null(photo.Main);
        var original = File.ReadAllBytes(Path.Combine(OriginalsFor(db), photo.Key));
        Assert.Equal(File.ReadAllBytes(source), original);
        Assert.Equal(EventPhotoDriver.Selected(source, photo.Caption).Digest, photo.Digest);
    }
}
