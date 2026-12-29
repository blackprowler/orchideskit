using Microsoft.Data.Sqlite;
using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PestControlData;
using static Orchideskit.Tests.Specs.Persistence.PhotoStorageData;

namespace Orchideskit.Tests.Specs.Persistence;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class PhotoStorageMigrationSpecs : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("orchideskit-photo-migration-");
    private string Database => Path.Combine(_directory.FullName, "collection.db");

    [Fact]
    public Task VersionTwelveKeepsBothVandasTheirHistoryAndRecentlyRemovedAndStartsWithEmptyAlbums()
    {
        StoredEvent[] events = [];
        byte[] original = [];
        return CollectionAppDriver.RunWithSetupAsync(path =>
        {
            CreateVersionTwelve(path);
            events = ReadEvents(path);
            original = File.ReadAllBytes(path);
            File.Copy(path, path + ".backup");
        }, async app =>
        {
            var path = app.DatabasePath;
            AssertPreserved(path, events);
            await app.ReopenAsync();
            var reopened = app.OpenStore();
            Assert.Equal(5L, Assert.Single(app.VisibleOrchids).Id);
            var archived = Assert.Single(reopened.ListAll(), plant => plant.Archive is not null);
            var removed = Assert.Single(events, row => row.RemovedAt is not null);
            Assert.Equal(archived.Id, removed.OrchidId);
            await app.OpenActivityAsync();
            await app.OpenRecentlyRemovedAsync();
            Assert.Equal(1, app.RemovedCount);
            app.AssertRemovedEntry(0, archived, removed.Entry);

            var added = new HistoryEntry(null, "Pest control", "2025-02", "After upgrade");
            Assert.Equal(23L, reopened.SaveEvent(5, added));
            await app.ReopenAsync();
            Assert.Contains(added with { EventId = 23 }, app.OpenStore().History(5));
            Assert.Equal(events, ReadEvents(path).Take(events.Length));
            AssertSession([ReadSessions(path)[^1]], 5);
            AssertEmptyAlbums(path);
            Assert.Equal(original, File.ReadAllBytes(path + ".backup"));
        });
    }

    [Theory]
    [InlineData(11)]
    [InlineData(12)]
    public void FailureAtTheMainPhotoIndexRollsBackAllStepsAndRetryAddsTheAlbumsOnce(int version)
    {
        if (version == 11)
            CreateVersionEleven(Database);
        else
            CreateVersionTwelve(Database);
        // This unrelated index survives the v12 event rebuild and collides with the final v13 index.
        Sql(Database, "CREATE INDEX photo_main ON orchids(name);");
        var original = File.ReadAllBytes(Database);
        var events = ReadEvents(Database);

        var error = Assert.Throws<SqliteException>(() => new OrchidStore(Database));
        Assert.Contains("photo_main", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(original, File.ReadAllBytes(Database));
        Assert.Equal((long)version, Sql(Database, "PRAGMA user_version;"));
        Assert.Equal(0L, Sql(Database, "SELECT count(*) FROM sqlite_schema WHERE name = 'photos';"));
        Assert.Equal(events, ReadEvents(Database));
        Assert.Equal(9L, Sql(Database, "SELECT division_id FROM orchids WHERE id = 17;"));

        Sql(Database, "DROP INDEX photo_main;");
        _ = new OrchidStore(Database);
        AssertPreserved(Database, events);
        var store = new OrchidStore(Database);
        Assert.Equal(23L, store.SaveEvent(5, new(null, "Pest control", "2025", "Retry")));
        var after = ReadEvents(Database);
        Assert.Equal(events, after.Take(events.Length));
        Assert.Equal("Retry", Assert.Single(after.Skip(events.Length)).Entry.Note);
        AssertFamily(Database);
    }

    [Theory]
    [InlineData("ALTER TABLE events ADD COLUMN unexpected TEXT;")]
    [InlineData("UPDATE orchids SET division_id = 11 WHERE id = 17;")]
    [InlineData("PRAGMA foreign_keys = OFF; UPDATE events SET orchid_id = 999 WHERE id = 21;")]
    public void InvalidVersionTwelveTablesOrLinksCannotBeUpgradedInPlace(string damage)
    {
        CreateVersionTwelve(Database);
        Sql(Database, damage);
        var original = File.ReadAllBytes(Database);
        Assert.Throws<IOException>(() => new OrchidStore(Database));
        Assert.Equal(original, File.ReadAllBytes(Database));
        Assert.Equal(12L, Sql(Database, "PRAGMA user_version;"));
    }

    public void Dispose() => _directory.Delete(recursive: true);
}
