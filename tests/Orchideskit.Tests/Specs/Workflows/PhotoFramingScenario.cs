using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Workflows.EventPhotoCorrectionScenario;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

internal static class PhotoFramingScenario
{
    // One download, accepted twice and also attached to the other Vanda.
    // The main picture starts second in the diary.
    internal static void SeedPhone(string db)
    {
        SeedPair(db);
        var phone = Download(db, "phone.jpg", Camera(6));
        var store = new OrchidStore(db);
        store.Import(5, null, [(phone, "2021", "Blue pot"), (phone, "2023-04", "Copy")]);
        store.Import(17, null, [(phone, "2020", "Other plant")]);
        File.Delete(phone);
    }

    internal static async Task EditMainAsync(CollectionAppDriver app, bool keyboard = true)
    {
        await app.OpenPhotoProfileByKeyboardAsync(5);
        await app.WaitForMainPreviewAsync();
        await app.EnterProfileAlbumAsync(keyboard);
        app.SelectDiaryPhoto(1, keyboard);
        await app.AssertDiaryPhotoAsync(1, 2, 2, "2021", "Blue pot", main: true);
        await app.EditPhotoAsync(1, keyboard);
        app.AssertPhotoDetailsFocused(profile: true);
    }

    internal static async Task<HistoryEntry> EditBloomAsync(CollectionAppDriver app, bool fullScreen = false)
    {
        await app.OpenPhotoProfileByKeyboardAsync(5);
        var bloom = Entry(app);
        await app.EnterHistoryDiaryAsync(bloom, 3, preview: 1, keyboard: true);
        await app.AssertEventDiaryAsync(bloom, numbered: true);
        if (fullScreen)
        {
            app.EnterFullScreen(keyboard: true);
            await app.AssertFullScreenEventAsync(bloom, 5, 2, 3, "Opened today");
        }
        await app.EditEventViewerPhotoAsync(bloom, 5, "Opened today", keyboard: true);
        app.AssertPhotoDetailsFocused(profile: false);
        return bloom;
    }

    // Read stored coordinates independently of the editor and display pipeline.
    internal static void AssertFrame(string db, long id, (int X, int Y, int Width, int Height)? crop, int turns)
    {
        using var connection = Connection(db);
        connection.Open();
        using var query = connection.CreateCommand();
        query.CommandText = """
            SELECT crop_x, crop_y, crop_width, crop_height, quarter_turns FROM photos WHERE id = $id;
            """;
        query.Parameters.AddWithValue("$id", id);
        using var row = query.ExecuteReader();
        Assert.True(row.Read(), $"Missing photo #{id}.");
        if (crop is { } area)
            Assert.Equal(area, (row.GetInt32(0), row.GetInt32(1), row.GetInt32(2), row.GetInt32(3)));
        else
            Assert.All(Enumerable.Range(0, 4), index => Assert.True(row.IsDBNull(index)));
        Assert.Equal(turns, row.GetInt32(4));
        Assert.False(row.Read());
    }
}
