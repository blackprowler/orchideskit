using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PestControlData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class CollectionOpenSpecs
{
    private const string InvalidData =
        "Couldn’t open your collection because some data is invalid. Keep the original safe and get help checking a copy.";

    private const string UnsupportedVersion =
        "This collection version isn’t supported. Open it with a compatible version of Orchideskit.";

    private const string AccessAdvice =
        "Couldn’t open your collection. Check access to the data folder, then restart Orchideskit.";

    [Fact]
    public Task AnInvalidDivisionLinkRollsBackTheUpgradeAndACorrectedCopyOpens()
    {
        byte[] original = [];
        return CollectionAppDriver.RunWithSetupAsync(path =>
        {
            CreateVersionEight(path);
            // Division #9 belongs to mother #5. Child #4 has a lower ID even though all foreign keys resolve.
            Sql(path, "INSERT INTO orchids (id, name, division_id) VALUES (4, 'Vanda', 9);");
            Assert.Null(Sql(path, "PRAGMA foreign_key_check;"));
            original = File.ReadAllBytes(path);
        }, async app =>
        {
            Assert.Equal(original, File.ReadAllBytes(app.DatabasePath));
            Assert.Equal(8L, Sql(app.DatabasePath, "PRAGMA user_version;"));
            app.AssertCollectionOpenBlocked(InvalidData);

            var preserved = Path.Combine(app.DataDirectory, "original.db");
            await app.ReopenAsync(path =>
            {
                File.Move(path, preserved);
                File.Copy(preserved, path);
                Sql(path, "UPDATE orchids SET id = 18 WHERE id = 4;");
            });
            Assert.True(app.IsAddEnabled);
            Assert.True(app.IsMoreEnabled);
            Assert.NotEqual(InvalidData, app.StatusMessage);
            Assert.Equal(13L, Sql(app.DatabasePath, "PRAGMA user_version;"));
            Assert.Equal([18L, 5L], app.VisibleOrchids.Select(plant => plant.Id));
            var child = app.VisibleOrchids[0];
            Assert.Equal(new DivisionOrigin(9, 5, "2020"), child.Origin);
            await app.ReopenAsync();
            Assert.Equal(child, app.VisibleOrchids[0]);
            Assert.Equal(original, File.ReadAllBytes(preserved));
        }, new(720, 600));
    }

    [Theory]
    [InlineData("ALTER TABLE events ADD COLUMN unexpected TEXT;")]
    [InlineData("ALTER TABLE events RENAME COLUMN recorded_at TO missing_time;")]
    [InlineData("UPDATE events SET kind = 'Watering', fertilizer = '' WHERE id = 21;")]
    [InlineData("PRAGMA foreign_keys = OFF; UPDATE archives SET orchid_id = 999 WHERE id = 8;")]
    public Task InvalidVersionElevenDataPromptsMeToKeepTheOriginalAndGetHelpWithACopy(string change) =>
        AssertFileRejectedAsync(path =>
        {
            CreateVersionEleven(path, enforceKinds: false);
            Sql(path, change);
        }, InvalidData);

    [Theory]
    [InlineData("PRAGMA user_version = 14;")]
    [InlineData("PRAGMA user_version = -1;")]
    public Task AnUnsupportedCollectionNeedsACompatibleReleaseAndCannotBeReplaced(string version) =>
        AssertFileRejectedAsync(path =>
        {
            new OrchidStore(path).Add("Vanda");
            Sql(path, version);
        }, UnsupportedVersion);

    [Fact]
    public Task AnInaccessibleFileKeepsTheFolderAdviceAndOpensAfterAccessReturns() =>
        CollectionAppDriver.RunWithSetupAsync(path =>
        {
            new OrchidStore(path + ".offline").Add("Vanda");
            Directory.CreateDirectory(path);
        }, async app =>
        {
            app.AssertCollectionOpenBlocked(AccessAdvice);
            await app.ReopenAsync(path =>
            {
                Directory.Delete(path);
                File.Move(path + ".offline", path);
            });
            Assert.True(app.IsAddEnabled);
            Assert.True(app.IsMoreEnabled);
            Assert.NotEqual(AccessAdvice, app.StatusMessage);
            Assert.Equal(new Orchid(1, "Vanda"), Assert.Single(app.VisibleOrchids));
        }, new(720, 600));

    private static Task AssertFileRejectedAsync(Action<string> seed, string expected)
    {
        byte[] original = [];
        return CollectionAppDriver.RunWithSetupAsync(path =>
        {
            seed(path);
            original = File.ReadAllBytes(path);
        }, app =>
        {
            Assert.Equal(original, File.ReadAllBytes(app.DatabasePath));
            app.AssertCollectionOpenBlocked(expected);
            return Task.CompletedTask;
        });
    }
}
