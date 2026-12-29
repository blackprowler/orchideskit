using Microsoft.Data.Sqlite;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoStorageData;

namespace Orchideskit.Tests.Specs.Persistence;

public sealed class PhotoStorageRecordSpecs : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("orchideskit-photo-records-");
    private string Database => Path.Combine(_directory.FullName, "collection.db");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FreshAndUpgradedAlbumsKeepIdentityOrderMainChoiceAndEditsAcrossEventDateCorrections(bool upgrade)
    {
        PreparePlantsAndBlooms(upgrade);
        var events = ReadEvents(Database);
        // The first accepted profile picture is main even though the fourth is newer.
        // Two pictures on #40 straddle the one on the otherwise identical Bloom #41.
        Sql(Database, """
            INSERT INTO photos (orchid_id, event_id, profile_date, caption, main_for, file_key, sha256) VALUES
                (5, NULL, '2023-02', 'Before', 5, randomblob(16), zeroblob(32)),
                (5, NULL, '2023-02', '', NULL, randomblob(16), zeroblob(32)),
                (17, NULL, NULL, 'Division', 17, randomblob(16), randomblob(32)),
                (5, NULL, '2024-02-29', 'New growth', NULL, randomblob(16), randomblob(32)),
                (5, NULL, '2022', 'First year', NULL, randomblob(16), randomblob(32)),
                (5, 40, NULL, 'Petals', NULL, randomblob(16), randomblob(32)),
                (5, 41, NULL, 'Bud', NULL, randomblob(16), randomblob(32)),
                (5, 40, NULL, 'Stem', NULL, randomblob(16), randomblob(32)),
                (17, 42, NULL, '', NULL, randomblob(16), randomblob(32));
            UPDATE photos SET crop_x = 8, crop_y = 0, crop_width = 32, crop_height = 24, quarter_turns = 1 WHERE id = 1;
            UPDATE photos SET quarter_turns = 3 WHERE id = 7;
            """);
        var files = FileIdentities();
        var reopened = new OrchidStore(Database);
        Assert.Equal(events, ReadEvents(Database));
        Assert.Equal(ExpectedPhotos, ReadPhotos());
        Assert.Equal(files, FileIdentities());

        var first = Assert.Single(reopened.History(5), entry => entry.EventId == 40);
        var second = Assert.Single(reopened.History(5), entry => entry.EventId == 41);
        Assert.Equal(first with { EventId = 41 }, second);
        Assert.Equal(40L, reopened.SaveEvent(5, first with { Date = "2024-05" }));
        Assert.Equal(41L, reopened.SaveEvent(5, second with { Date = null }));
        Sql(Database, """
            UPDATE photos SET profile_date = NULL WHERE id = 1;
            UPDATE photos SET profile_date = '2023-02' WHERE id = 3;
            """);

        var latest = new OrchidStore(Database);
        Assert.Contains(first with { Date = "2024-05" }, latest.History(5));
        Assert.Contains(second with { Date = null }, latest.History(5));
        Assert.Contains(first with { EventId = 42 }, latest.History(17));
        var corrected = ExpectedPhotos;
        corrected[0] = corrected[0] with { ProfileDate = null };
        corrected[2] = corrected[2] with { ProfileDate = "2023-02" };
        Assert.Equal(corrected, ReadPhotos());
        Assert.Equal(files, FileIdentities());
        Assert.Null(Sql(Database, "PRAGMA foreign_key_check;"));
    }

    [Theory]
    [InlineData("UPDATE photos SET orchid_id = 999 WHERE id = 2;")]
    [InlineData("UPDATE photos SET event_id = 999 WHERE id = 3;")]
    [InlineData("UPDATE photos SET event_id = 40 WHERE id = 3;")]
    [InlineData("UPDATE events SET orchid_id = 5 WHERE id = 42;")]
    [InlineData("UPDATE photos SET profile_date = '2024' WHERE id = 3;")]
    [InlineData("UPDATE photos SET main_for = 17 WHERE id = 2;")]
    [InlineData("UPDATE photos SET main_for = 17 WHERE id = 3;")]
    [InlineData("UPDATE photos SET main_for = 5 WHERE id = 2;")]
    [InlineData("UPDATE photos SET file_key = (SELECT file_key FROM photos WHERE id = 1) WHERE id = 2;")]
    [InlineData("UPDATE photos SET file_key = zeroblob(15) WHERE id = 2;")]
    [InlineData("UPDATE photos SET sha256 = zeroblob(31) WHERE id = 2;")]
    [InlineData("UPDATE photos SET crop_width = 10 WHERE id = 1;")]
    [InlineData("UPDATE photos SET crop_x = -1, crop_y = 0, crop_width = 10, crop_height = 5 WHERE id = 1;")]
    [InlineData("UPDATE photos SET crop_x = 0, crop_y = 0, crop_width = 10, crop_height = 0 WHERE id = 3;")]
    [InlineData("UPDATE photos SET quarter_turns = 4 WHERE id = 3;")]
    public void SqliteRejectsBrokenOwnersMainChoicesFilesAndEditsWithoutChangingEitherAlbum(string change)
    {
        PreparePlantsAndBlooms(upgrade: false);
        // Orchid #17 has no main, so a wrong owner or an event as main cannot fail on uniqueness alone.
        Sql(Database, """
            INSERT INTO photos (orchid_id, event_id, main_for, file_key, sha256) VALUES
                (5, NULL, 5, randomblob(16), zeroblob(32)),
                (5, NULL, NULL, randomblob(16), zeroblob(32)),
                (17, 42, NULL, randomblob(16), zeroblob(32));
            """);
        var before = ReadPhotos();
        var files = FileIdentities();
        var events = ReadEvents(Database);
        var error = Assert.Throws<SqliteException>(() => Sql(Database, "PRAGMA foreign_keys = ON; " + change));
        Assert.Equal(19, error.SqliteErrorCode); // SQLITE_CONSTRAINT
        Assert.Equal(before, ReadPhotos());
        Assert.Equal(files, FileIdentities());
        Assert.Equal(events, ReadEvents(Database));
    }

    private void PreparePlantsAndBlooms(bool upgrade)
    {
        if (upgrade)
            CreateVersionTwelve(Database);
        _ = new OrchidStore(Database);
        AssertPhotoStorage(Database);
        AssertEmptyAlbums(Database);
        if (!upgrade)
            Sql(Database, "INSERT INTO orchids (id, name) VALUES (5, 'Vanda'), (17, 'Vanda');");
        Sql(Database, """
            INSERT INTO events (id, orchid_id, kind, event_date, note, fertilizer) VALUES
                (40, 5, 'Bloom', '2024-06-03', 'White', ''),
                (41, 5, 'Bloom', '2024-06-03', 'White', ''),
                (42, 17, 'Bloom', '2024-06-03', 'White', '');
            """);
    }

    private sealed record Photo(long Id, long OrchidId, long? EventId, string? ProfileDate, string Caption)
    {
        public long? MainFor { get; init; }
        public (int X, int Y, int Width, int Height)? Crop { get; init; }
        public int QuarterTurns { get; init; }
    }

    private static Photo[] ExpectedPhotos =>
    [
        new(1, 5, null, "2023-02", "Before") { MainFor = 5, Crop = (8, 0, 32, 24), QuarterTurns = 1 },
        new(2, 5, null, "2023-02", ""),
        new(3, 17, null, null, "Division") { MainFor = 17 },
        new(4, 5, null, "2024-02-29", "New growth"),
        new(5, 5, null, "2022", "First year"),
        new(6, 5, 40, null, "Petals"),
        new(7, 5, 41, null, "Bud") { QuarterTurns = 3 },
        new(8, 5, 40, null, "Stem"),
        new(9, 17, 42, null, "")
    ];

    private string FileIdentities() => Assert.IsType<string>(Sql(Database, """
        SELECT group_concat(identity) FROM (SELECT hex(file_key) || hex(sha256) AS identity FROM photos ORDER BY id);
        """));

    private Photo[] ReadPhotos()
    {
        using var connection = Connection(Database);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, orchid_id, event_id, profile_date, caption, main_for,
                crop_x, crop_y, crop_width, crop_height, quarter_turns
            FROM photos ORDER BY id;
            """;
        using var reader = command.ExecuteReader();
        var photos = new List<Photo>();
        while (reader.Read())
        {
            photos.Add(new(reader.GetInt64(0), reader.GetInt64(1), reader.IsDBNull(2) ? null : reader.GetInt64(2),
                reader.IsDBNull(3) ? null : reader.GetString(3), reader.GetString(4))
            {
                MainFor = reader.IsDBNull(5) ? null : reader.GetInt64(5),
                Crop = reader.IsDBNull(6) ? null : (reader.GetInt32(6), reader.GetInt32(7), reader.GetInt32(8), reader.GetInt32(9)),
                QuarterTurns = reader.GetInt32(10)
            });
        }
        return [.. photos];
    }

    public void Dispose() => _directory.Delete(recursive: true);
}
