using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;

namespace Orchideskit.Tests.Specs.Persistence;

public sealed class EventPhotoCaptionSpecs
{
    [Fact]
    public void AddEditAndClearOnAnArchivedBloomLeaveIdenticalCopiesNotesDatesAndOriginalsAlone()
    {
        using var diary = new PhotoFileData();
        SeedCopies(diary);
        Assert.True(diary.Store.Archive(5, "Sold", "2025", "Keep archived"));
        var saved = diary.Rows();
        var files = ManagedFiles(diary.Database);
        var events = ReadEvents(diary.Database);
        var plants = diary.Store.ListAll();
        var first = saved[0];
        var second = saved[1];
        var store = diary.Store;
        foreach (var caption in new[] { "First flower", "Léa’s first flower", "" })
        {
            Assert.True(store.SaveCaptions(5, 40, (first.Id, first.Key, caption)));
            store = new OrchidStore(diary.Database);
            Assert.Equal(first with { Caption = caption }, diary.Rows()[0]);
            Assert.Equal(saved[1..], diary.Rows()[1..]);
        }

        Assert.True(store.SaveCaptions(5, 40, (second.Id, second.Key, "Close-up"), (first.Id, first.Key, "Spike")));
        var reopened = new OrchidStore(diary.Database);
        Assert.Equal(plants, reopened.ListAll());
        Assert.Equal(events, ReadEvents(diary.Database));
        var rows = diary.Rows();
        Assert.Equal(first with { Caption = "Spike" }, rows[0]);
        Assert.Equal(second with { Caption = "Close-up" }, rows[1]);
        Assert.Equal(saved[2..], rows[2..]);
        Assert.Equal(files, ManagedFiles(diary.Database));
    }

    [Theory]
    [InlineData("wrong orchid")]
    [InlineData("other event")]
    [InlineData("profile")]
    [InlineData("stale key")]
    [InlineData("missing photo")]
    [InlineData("removed event")]
    public void AStaleOrMismatchedTargetRejectsTheWholeCaptionChange(string mismatch)
    {
        using var diary = new PhotoFileData();
        SeedCopies(diary);
        if (mismatch == "removed event")
        {
            Sql(diary.Database, "UPDATE events SET removed_at = '2025-09-10T12:15:00.1234567Z' WHERE id = 40;");
            var source = diary.Download("late.png", Picture());
            Assert.ThrowsAny<ArgumentException>(() => diary.Store.Import(5, 40, [(source, null, "Too late")]));
        }

        var before = new RecoveryDiary(diary.Database);
        var files = ManagedFiles(diary.Database);
        var rows = diary.Rows();
        var first = rows[0];
        var other = mismatch switch
        {
            "other event" => rows[2],
            "profile" => rows[3],
            "stale key" => rows[1] with { Key = first.Key },
            "missing photo" => rows[1] with { Id = 999 },
            _ => rows[1]
        };
        var owner = mismatch == "wrong orchid" ? 17L : 5L;
        Assert.False(diary.Store.SaveCaptions(owner, 40,
            (first.Id, first.Key, "Must roll back"), (other.Id, other.Key, "Must not change")));
        before.AssertPreservedForRepair(diary.Database);
        Assert.Equal(files, ManagedFiles(diary.Database));
    }

    private static void SeedCopies(PhotoFileData diary)
    {
        var file = diary.Download("flower.jpg", Camera());
        diary.Store.Import(5, 40, [(file, null, ""), (file, null, "Second copy")]);
        diary.Store.Import(5, 41, [(file, null, "Another Bloom")]);
        diary.Store.Import(5, null, [(file, "2024", "Profile")]);
        diary.Store.Import(17, 42, [(file, null, "Another Vanda")]);
    }
}
