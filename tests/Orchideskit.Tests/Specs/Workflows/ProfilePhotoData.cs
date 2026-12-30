using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;

namespace Orchideskit.Tests.Specs.Workflows;

internal static class ProfilePhotoData
{
    internal static void SeedPair(string database)
    {
        _ = new OrchidStore(database);
        Sql(database, """
            INSERT INTO orchids (id, name, notes) VALUES
                (5, 'Vanda Blue', 'Chipped pot'), (17, 'Vanda Blue', 'White basket');
            """);
    }

    internal static void SeedAlbum(string database)
    {
        SeedPair(database);
        Sql(database, """
            INSERT INTO events (id, orchid_id, kind, event_date, note, fertilizer) VALUES
                (40, 5, 'Bloom', '2022-05', 'First flower', ''),
                (41, 5, 'Bloom', NULL, 'Uncertain', '');
            """);
        var store = new OrchidStore(database);
        var camera = Download(database, "camera.jpg", Camera());
        var pot = Download(database, "pot.png", Picture());
        var ids = store.Import(5, null, [(camera, "2021", "Blue pot"), (pot, "2023-04", "")]);
        store.Import(5, 40, [(pot, null, "Bloom caption")]);
        store.Import(17, null, [(camera, "2020", "Other plant")]);
        Sql(database, """
            UPDATE photos SET crop_x = 24, crop_y = 16, crop_width = 48, crop_height = 32, quarter_turns = 1
                WHERE main_for = 5;
            """);
        AssertPicture(store.Preview(ids[0]), 32, 48, "BRYG");
    }

    internal static string Download(string database, string name, byte[] bytes)
    {
        var path = Path.Combine(Path.GetDirectoryName(database)!, "Downloads", name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    internal static void AssertOriginals(string database, params byte[][] expected)
    {
        var rows = Rows(database);
        Assert.Equal(expected.Length, rows.Length);
        Assert.Distinct(rows.Select(row => row.Key));
        for (var index = 0; index < rows.Length; index++)
        {
            var path = Path.Combine(OriginalsFor(database), rows[index].Key);
            Assert.Equal(expected[index], File.ReadAllBytes(path));
        }
        AssertNoDebris(database);
    }
}
