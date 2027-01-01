using Avalonia;
using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

internal static class EventPhotoCorrectionScenario
{
    internal static Task Run(Action<string> seed, Func<CollectionAppDriver, Task> scenario,
        Size? size = null, Type? entryPoint = null) =>
        CollectionAppDriver.RunWithSetupAsync(seed, async app =>
        {
            try
            {
                await scenario(app);
            }
            finally
            {
                await app.DismissEventPhotoWindowsAsync();
            }
        }, size, entryPoint);

    internal static HistoryEntry Entry(CollectionAppDriver app, long id = 40) =>
        Assert.Single(app.TimelineEntries, entry => entry.EventId == id);

    // Photos #3, #5 and #6 share one event. The edited middle picture has an accepted identical copy.
    // The other blooms deliberately share a date, note and part of their event number.
    internal static void SeedHistory(string db)
    {
        SeedAlbum(db);
        Sql(db, """
            INSERT INTO events (id, orchid_id, kind, event_date, note, fertilizer) VALUES
                (401, 5, 'Bloom', '2022-05', 'First flower', ''),
                (4012, 5, 'Bloom', '2022-05', 'First flower', ''),
                (42, 17, 'Bloom', '2022-05', 'First flower', ''),
                (44, 5, 'Repotting', '2021', 'Roots trimmed', ''),
                (45, 5, 'Bloom', '2023', 'Removed flower', '');
            """);
        var store = new OrchidStore(db);
        var first = Download(db, "flower.jpg", Camera());
        var other = Download(db, "other-event.jpg", Camera(3));
        store.Import(5, 40, [(first, null, "Opened today"), (first, null, "Accepted copy")]);
        store.Import(5, 401, [(other, null, "Another flower")]);
        store.Import(17, 42, [(first, null, "Other Vanda")]);
        store.Import(5, 45, [(first, null, "Hidden photo")]);
        store.ChangeActivityRemoval(45, restore: false);
        Sql(db, """
            UPDATE photos SET crop_x = 24, crop_y = 16, crop_width = 48, crop_height = 32, quarter_turns = 1
                WHERE id = 5;
            """);
        AssertPicture(store.Preview(5), 32, 48, "BRYG");
    }

    internal static void SeedArchive(string db)
    {
        SeedHistory(db);
        var store = new OrchidStore(db);
        Assert.True(store.Archive(5, "Sold", "2024", ""));
        Assert.True(store.Restore(5));
        Assert.True(store.Archive(5, "Given away", "2025", ""));
    }

    internal static void SeedLongHistory(string db)
    {
        SeedHistory(db);
        var store = new OrchidStore(db);
        var file = Download(db, "close-up.jpg", Camera(6));
        store.Import(5, 40, Enumerable.Range(1, 9)
            .Select(index => (file, (string?)null, $"Close-up {index}")).ToArray());
        for (var index = 1; index <= 10; index++)
            Assert.NotNull(store.SaveEvent(5, new(null, "Bloom", "2023", $"Newer spike {index}")));
    }

    internal static async Task<HistoryEntry> ManageMiddleAsync(CollectionAppDriver app, bool keyboard = false)
    {
        if (keyboard)
            await app.OpenPhotoProfileByKeyboardAsync(5);
        else
            await app.SelectOrchidAsync(5);
        var source = Entry(app);
        await app.ManageEventPhotosAsync(source, 3, keyboard);
        await app.SelectManagedPhotoAsync(1, 5, "Opened today", keyboard);
        return source;
    }
}
