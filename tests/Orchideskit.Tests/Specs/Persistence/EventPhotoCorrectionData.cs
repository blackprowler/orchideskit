using System.Security.Cryptography;
using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Harness.EventPhotoDriver;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;

namespace Orchideskit.Tests.Specs.Persistence;

internal static class EventPhotoCorrectionData
{
    // Two matching Blooms, an accepted copy and the same download in Profile and on another Vanda.
    // The target sorts between the two pictures already on the destination event.
    internal static Target SeedTarget(PhotoFileData diary)
    {
        var source = diary.Download("flower.jpg", Camera());
        var pot = diary.Download("pot.png", Picture());
        var store = diary.Store;
        store.Import(5, 41, [(pot, null, "Before")]);
        store.Import(5, 40, [(source, null, "First flower"), (source, null, "Second copy")]);
        store.Import(5, 41, [(pot, null, "After")]);
        store.Import(5, null, [(source, "2024", "Profile")]);
        store.Import(17, 42, [(source, null, "Other Vanda")]);
        Sql(diary.Database, """
            UPDATE photos SET crop_x = 24, crop_y = 16, crop_width = 48, crop_height = 32, quarter_turns = 1
                WHERE id = 2;
            """);
        AssertPicture(store.Preview(2), 32, 48, "BRYG");
        return Assert.Single(store.EventPictures(5), picture => picture.Id == 2);
    }

    internal static object? ReviewChange(PhotoFileData diary, bool replace)
    {
        var path = diary.Download("replacement.jpg", Camera(3));
        return replace ? diary.Store.ReviewReplacement(5, 40, path) : null;
    }

    internal static void AssertEdits(PhotoFileData diary)
    {
        Assert.Equal("[24,16,48,32,1]", Sql(diary.Database, """
            SELECT json_array(crop_x, crop_y, crop_width, crop_height, quarter_turns) FROM photos WHERE id = 2;
            """));
        AssertPicture(diary.Store.Preview(2), 32, 48, "BRYG");
    }

    internal static void AssertChange(PhotoFileData diary, PhotoFileData.Row[] before, bool replace,
        params string[] unrelated)
    {
        var old = before[1];
        var rows = diary.Rows();
        Assert.False(File.Exists(Path.Combine(diary.Originals, old.Key)));
        Assert.False(File.Exists(Path.Combine(diary.Optimized, old.Key + ".jpg")));
        if (replace)
        {
            var fresh = rows[1];
            Assert.NotEqual(old.Key, fresh.Key);
            Assert.DoesNotContain(before, item => item.Key == fresh.Key);
            var digest = Convert.ToHexString(SHA256.HashData(Camera(3)));
            Assert.Equal(before.Select(row => row == old ? old with { Key = fresh.Key, Digest = digest } : row), rows);
            Assert.Equal("[null,null,null,null,0]", Sql(diary.Database, """
                SELECT json_array(crop_x, crop_y, crop_width, crop_height, quarter_turns) FROM photos WHERE id = 2;
                """));
            Assert.Equal(Camera(3), File.ReadAllBytes(diary.Store.Original(old.Id)));
            AssertPicture(diary.Store.Preview(old.Id), 96, 64, "YBGR");
        }
        else
            Assert.Equal(before.Where(row => row != old), rows);

        foreach (var other in before.Where(row => row != old))
        {
            var bytes = other.Event == 41 ? Picture() : Camera();
            Assert.Equal(bytes, File.ReadAllBytes(diary.Store.Original(other.Id)));
            AssertPicture(Path.Combine(diary.Optimized, other.Key + ".jpg"));
        }
        Assert.Equal(Camera(), File.ReadAllBytes(Path.Combine(diary.Folder, "Downloads", "flower.jpg")));
        Assert.Equal(Picture(), File.ReadAllBytes(Path.Combine(diary.Folder, "Downloads", "pot.png")));
        Assert.Equal(Camera(3), File.ReadAllBytes(Path.Combine(diary.Folder, "Downloads", "replacement.jpg")));
        AssertNoDebris(diary.Database, unrelated);
    }
}
