using Avalonia;
using Avalonia.Input;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    internal async Task<(Vector Position, string Message)> OpenUnavailableEventPreviewAsync(
        HistoryEntry entry, int count, int preview)
    {
        // History already has its thumbnails. Interrupt only the fitted read,
        // including its fallback to rebuilding the optimized copy from the original.
        await AssertEventPicturesAsync(entry, count);
        var photo = Rows(DatabasePath).Where(row => row.Event == entry.EventId).ElementAt(preview);
        var original = Path.Combine(OriginalsFor(DatabasePath), photo.Key);
        var optimized = Path.Combine(PreviewsFor(DatabasePath), photo.Key + ".jpg");
        try
        {
            File.Move(optimized, optimized + ".offline");
            File.Move(original, original + ".offline");
            var position = await EnterHistoryDiaryAsync(entry, count, preview, keyboard: true);
            await WaitUntilAsync(() => DiaryButtons("Reload History").Any());
            Window.UpdateLayout();
            Assert.DoesNotContain("Reload History", TimelineMessage ?? "", StringComparison.Ordinal);
            Assert.Null(EventDiaryPicture.Source);
            Assert.Contains("Photo unavailable", VisibleAlbumText);
            var message = Assert.Single(VisibleAlbumText, text =>
                text != "Reload History" && text.Contains("Reload History", StringComparison.Ordinal));
            Assert.True(DiaryButton("Reload History").IsEffectivelyEnabled);
            return (position, message);
        }
        finally
        {
            if (File.Exists(original + ".offline"))
                File.Move(original + ".offline", original);
            if (File.Exists(optimized + ".offline"))
                File.Move(optimized + ".offline", optimized);
        }
    }

    internal void AssertEventPreviewRecovered(string failure)
    {
        Assert.DoesNotContain("Photo unavailable", VisibleAlbumText);
        Assert.DoesNotContain(failure, VisibleAlbumText);
        Assert.Empty(DiaryButtons("Reload History"));
    }

    internal async Task ReloadHistoryAndEscapeAsync()
    {
        // Hold the real History read until Escape has closed the diary. The
        // earlier fault has already been repaired, so every thumbnail can reload.
        using (var connection = Connection(DatabasePath))
        {
            await connection.OpenAsync();
            using var command = connection.CreateCommand();
            command.CommandText = "BEGIN EXCLUSIVE";
            await command.ExecuteNonQueryAsync();
            UsePhotoControl(Window, DiaryButton("Reload History"), keyboard: true);
            Assert.Equal("Opening history…", TimelineMessage);
            Press(Window, PhysicalKey.Escape);
            Assert.Empty(DiaryButtons("Back to History"));
        }
        await WaitForTimelineLoadedAsync();
    }
}
