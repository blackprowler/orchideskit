using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    internal async Task AssertUnavailableSuccessorAsync(HistoryEntry bloom, long id, string caption)
    {
        // The thumbnail warning can arrive before the full-size preview fails and obscures it.
        await WaitUntilAsync(() => VisibleAlbumText.Contains("Photo unavailable"));
        Window.UpdateLayout();
        AssertEventScreenHeading(bloom, "1 of 2");
        Assert.Null(SelectedPicture.Source);
        Assert.Matches($@"(?i)\bphoto\s*#{id}\b", AccessibleName(SelectedPicture));
        Assert.Contains(caption, VisibleAlbumText);
        Assert.True(DiaryButton("Reload History").IsEffectivelyEnabled);
    }

    internal void AssertScreenRemovalWithRetry(HistoryEntry bloom, long removedId, bool cleanupPending)
    {
        var notices = VisibleAnnouncements();
        Assert.Contains(notices, text => text.Contains("Reload History", StringComparison.OrdinalIgnoreCase));
        var saved = Assert.Single(notices, text => text.Contains("removed", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(saved.IndexOf("removed", StringComparison.OrdinalIgnoreCase),
            saved.LastIndexOf("removed", StringComparison.OrdinalIgnoreCase));
        Assert.Matches($@"(?i)\bphoto\s*#{removedId}\b", saved);
        AssertEventNumber(saved, bloom);
        if (cleanupPending)
            Assert.Contains(notices, text => text.Contains("cleanup", StringComparison.OrdinalIgnoreCase));
    }

    internal async Task RemoveWithPendingScreenCleanupAsync(string key)
    {
        // Pin COMMIT as in CapturePictureChangeAsync. Block cleanup only after the healthy
        // original has been verified and the removal journal has been written.
        using var reader = Connection(DatabasePath);
        await reader.OpenAsync();
        using var transaction = reader.BeginTransaction(deferred: true);
        using var query = reader.CreateCommand();
        query.Transaction = transaction;
        query.CommandText = "SELECT count(*) FROM photos;";
        await query.ExecuteScalarAsync();
        var staging = Path.Combine(DatabasePath + ".files", "Staging");
        var original = Path.Combine(OriginalsFor(DatabasePath), key);
        var saving = SaveScreenEventDialogAsync("Remove", keyboard: true);
        string link;
        try
        {
            await WaitUntilAsync(() => File.Exists(DatabasePath + "-journal") &&
                Files(staging).Any(path => path.EndsWith(".change", StringComparison.Ordinal)));
            link = AddLink(DataDirectory, original);
        }
        finally
        {
            await transaction.RollbackAsync();
            await saving;
        }
        File.Delete(link);
        Assert.True(File.Exists(original));
    }
}
