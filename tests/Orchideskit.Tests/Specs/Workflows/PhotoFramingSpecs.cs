using Orchideskit.Tests.Harness;
using Orchideskit.Tests.Specs.Persistence;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventRemovalData;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileData;
using static Orchideskit.Tests.Specs.Persistence.PhotoFileImages;
using static Orchideskit.Tests.Specs.Persistence.PortableBackupData;
using static Orchideskit.Tests.Specs.Persistence.PortableRecoveryData;
using static Orchideskit.Tests.Specs.Workflows.EventPhotoCorrectionScenario;
using static Orchideskit.Tests.Specs.Workflows.PhotoFramingScenario;
using static Orchideskit.Tests.Specs.Workflows.ProfilePhotoData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class PhotoFramingSpecs
{
    [Fact]
    public Task CancelBothTabsWhileInspectingTheOriginalThenSaveAndRecoverTheSamePhonePhotoOffline() =>
        MainPhotoSkia.RunAsync(EditPhoneAsync);

    private static Task EditPhoneAsync() =>
        Run(SeedPhone, async app =>
        {
            var db = app.DatabasePath;
            var saved = Rows(db);
            await app.OpenPhotoProfileByKeyboardAsync(5);
            await app.AssertMainPixelsAsync(64, 96, "BRYG");
            await app.AssertSidebarPixelsAsync(5, "BRYG");
            await app.EnterProfileAlbumAsync(keyboard: true);
            app.StepInViewer(next: true, keyboard: true);
            await app.AssertAlbumPixelsAsync(1, 64, 96, "BRYG");
            await app.InspectOriginalAsync(keyboard: true);
            app.MagnifyPicture(keyboard: true);
            var position = app.DiaryListOffset();
            var before = ManagedFiles(db);
            await DraftPhoneAsync(app);
            await app.CancelProfileEditAsync(1, keyboard: true);
            app.AssertMagnifiedOriginal(64, 96, "BRYG");
            Assert.Equal(position, app.DiaryListOffset());
            Assert.Equal(saved, Rows(db));
            Assert.Equal(before, ManagedFiles(db));
            AssertFrame(db, 1, null, 0);

            var pending = app.OpenStore().PreparePreview(1);
            await DraftPhoneAsync(app);
            app.ShowPhotoDetails();
            app.AssertPhotoDraft(0, "2024-02", "First opening");
            await app.SavePhotoChangesAsync(keyboard: true);
            app.AssertPhotoEditFocused(0);
            await app.AssertDiaryPhotoAsync(1, 1, 2, "February 2024", "First opening", main: true);
            app.AssertFittedPicture();
            await app.AssertAlbumPixelsAsync(1, 64, 48, "YBGR");
            Assert.Null(pending());
            saved[0] = saved[0] with { Date = "2024-02", Caption = "First opening" };
            Assert.Equal(saved, Rows(db));
            AssertFrame(db, 1, (4, 24, 48, 64), 1);
            AssertFrame(db, 2, null, 0);
            AssertFrame(db, 3, null, 0);
            AssertOriginals(db, Camera(6), Camera(6), Camera(6));
            await CheckPhoneSurfacesAsync(app);
            await RecoverPhoneAsync(app);
        }, new(1280, 800), typeof(SkiaPhotoReview));

    private static async Task DraftPhoneAsync(CollectionAppDriver app)
    {
        await app.EditPhotoAsync(1, keyboard: true);
        app.AssertPhotoDetailsFocused(profile: true);
        app.AssertPhotoDraft(0, "2021", "Blue pot");
        app.SetPhotoDraft(0, "2024-02", "First opening");
        await app.ShowCropAsync();
        app.AssertTrim(0, 0, 0, 0);
        app.TurnPhoto(right: true);
        app.SetTrim("Left", 8);
        app.SetTrim("Top", 4);
        app.SetTrim("Right", 24);
        app.SetTrim("Bottom", 12);
        app.AssertTrim(8, 4, 24, 12);
    }

    private static async Task CheckPhoneSurfacesAsync(CollectionAppDriver app)
    {
        await app.InspectOriginalAsync(keyboard: true);
        await app.AssertAlbumPixelsAsync(1, 64, 96, "BRYG");
        await app.BackToPreviewAsync(keyboard: true);
        await app.AssertAlbumPixelsAsync(1, 64, 48, "YBGR");
        await app.OpenDiaryGridAsync(keyboard: true);
        app.AssertSelectedTilePixels(64, 48, "YBGR");
        app.PickDiaryTile(0, keyboard: true);
        await app.ReturnToProfileAsync(keyboard: true);
        await app.AssertMainPixelsAsync(64, 48, "YBGR");
        await app.AssertSidebarPixelsAsync(5, "YBGR");
        await app.AssertSidebarPixelsAsync(17, "BRYG");
    }

    private static async Task RecoverPhoneAsync(CollectionAppDriver app)
    {
        var db = app.DatabasePath;
        var expected = new RecoveryDiary(db);
        var backup = Destination(db);
        app.OpenStore().SavePortable(backup);
        using var target = new PhotoFileData();
        target.Store.Recover(backup, replace: true);
        expected.AssertRecovered(target.Database);
        AssertPicture(target.Store.Preview(1), 64, 48, "YBGR");
        AssertPicture(target.Store.Preview(2), 64, 96, "BRYG");

        var cached = app.OpenStore().Preview(1);
        await app.ReopenAsync(_ => File.Delete(cached));
        await app.OpenPhotoProfileByKeyboardAsync(5);
        await app.AssertMainPixelsAsync(64, 48, "YBGR");
        await app.EnterProfileAlbumAsync(keyboard: true);
        await app.AssertDiaryPhotoAsync(1, 1, 2, "February 2024", "First opening", main: true);
        await app.EditPhotoAsync(0, keyboard: true);
        await app.ShowCropAsync();
        app.AssertTrim(8, 4, 24, 12);
        await app.CancelProfileEditAsync(0, keyboard: true);
        AssertPicture(cached, 64, 48, "YBGR");
    }

    [Fact]
    public Task ReframeOneArchivedBloomInFullScreenAndReturnToItsOwnChangedHistoryThumbnail() =>
        MainPhotoSkia.RunAsync(ReframeBloomAsync);

    private static Task ReframeBloomAsync() =>
        Run(SeedArchive, async app =>
        {
            app.SwitchToArchive();
            var db = app.DatabasePath;
            var saved = Rows(db);
            var events = ReadEvents(db);
            var bloom = await EditBloomAsync(app, fullScreen: true);
            app.ChangeEventCaption(0, "Lip detail");
            await app.ShowCropAsync();
            app.AssertTrim(16, 24, 16, 24);
            app.TurnPhoto(right: true);
            app.AssertTrim(24, 16, 24, 16);
            app.SetTrim("Right", 0);
            app.SetTrim("Left", 48);
            app.SetTrim("Top", 8);
            app.SetTrim("Bottom", 8);
            await app.SaveScreenEventDialogAsync("Save changes", keyboard: true);
            app.AssertEventViewerActionFocused("Edit photo");
            await app.AssertFullScreenEventAsync(bloom, 5, 2, 3, "Lip detail");
            app.AssertFittedPicture();
            app.AssertFullScreenEventPixels(48, 48, "BBRR");
            await app.InspectOriginalAsync(keyboard: true);
            app.AssertFullScreenEventPixels(96, 64, "RGBY");
            await app.BackToPreviewAsync(keyboard: true);
            app.AssertFullScreenEventPixels(48, 48, "BBRR");
            app.ExitFullScreen(escape: true);
            await app.AssertEventDiaryAsync(bloom, numbered: true);
            await app.OpenEventGalleryAsync(3, 1, "Lip detail", keyboard: true);
            app.AssertEventTilePixels(1, "BBRR");
            app.AssertEventTilePixels(2, "RGBY");
            app.ShowCurrentEventPhoto(keyboard: true);
            await app.ReturnToHistoryAsync(bloom, 3, preview: 1);
            app.AssertEventPixels(bloom, 1, "BBRR");
            app.AssertEventPixels(bloom, 2, "RGBY");
            saved[4] = saved[4] with { Caption = "Lip detail" };
            Assert.Equal(saved, Rows(db));
            Assert.Equal(events, ReadEvents(db));
            AssertFrame(db, 5, (0, 8, 48, 48), 2);
            AssertFrame(db, 6, null, 0);
            AssertFrame(db, 1, (24, 16, 48, 32), 1);
            Assert.Equal(Camera(), File.ReadAllBytes(app.OpenStore().Original(5)));
        }, new(720, 600), typeof(SkiaPhotoReview));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task ResetOnlyTheFramingAcrossTabsThenCancelOnceBeforeSavingAndReopening(bool profile) =>
        MainPhotoSkia.RunAsync(ResetAsync, profile);

    private static Task ResetAsync(bool profile) =>
        Run(db =>
        {
            SeedHistory(db);
            Sql(db, "UPDATE events SET event_date = NULL WHERE id IN (40, 401, 4012);");
        }, async app =>
        {
            var db = app.DatabasePath;
            var saved = Rows(db);
            var events = ReadEvents(db);
            var id = profile ? 1L : 5L;
            var before = ManagedFiles(db);
            if (profile)
                await EditMainAsync(app);
            else
                await EditBloomAsync(app);
            await ResetDraftAsync(app, profile);
            await app.CancelEventViewerDialogAsync("Edit photo", keyboard: false);
            Assert.Equal(saved, Rows(db));
            AssertFrame(db, id, (24, 16, 48, 32), 1);
            Assert.Equal(before, ManagedFiles(db));
            await SaveResetAfterCancelAsync(app, profile);
            await CheckResetAsync(app, profile);
            await app.ReopenAsync();
            await app.OpenPhotoProfileByKeyboardAsync(5);
            if (profile)
                await app.EnterProfileAlbumAsync(keyboard: true);
            else
                await app.EnterHistoryDiaryAsync(Entry(app), 3, preview: 1, keyboard: true);
            await CheckResetAsync(app, profile);
            var index = profile ? 0 : 4;
            saved[index] = saved[index] with { Caption = "Keep this", Date = profile ? "2024" : null };
            Assert.Equal(saved, Rows(db));
            Assert.Equal(events, ReadEvents(db));
            AssertFrame(db, id, null, 0);
            AssertFrame(db, profile ? 5 : 1, (24, 16, 48, 32), 1);
            Assert.Equal(Camera(), File.ReadAllBytes(app.OpenStore().Original(id)));
        }, entryPoint: typeof(SkiaPhotoReview));

    private static async Task SaveResetAfterCancelAsync(CollectionAppDriver app, bool profile)
    {
        if (profile)
        {
            await app.AssertAlbumPixelsAsync(1, 32, 48, "BRYG");
            await app.EditPhotoAsync(1, keyboard: true);
        }
        else
        {
            app.AssertDiaryEventPixels(32, 48, "BRYG");
            await app.EditEventViewerPhotoAsync(Entry(app), 5, "Opened today", keyboard: true);
        }
        await ResetDraftAsync(app, profile);
        if (profile)
            await app.SavePhotoChangesAsync(keyboard: true);
        else
            await app.SaveEventCorrectionAsync("Save changes", keyboard: true);
        app.AssertEventViewerActionFocused("Edit photo");
    }

    private static async Task ResetDraftAsync(CollectionAppDriver app, bool profile)
    {
        if (profile)
            app.SetPhotoDraft(0, "2024", "Keep this");
        else
            app.ChangeEventCaption(0, "Keep this");
        await app.ShowCropAsync(keyboard: false);
        app.AssertTrim(16, 24, 16, 24);
        app.ResetPhotoEdits(keyboard: false);
        app.AssertTrim(0, 0, 0, 0);
        app.ShowPhotoDetails(keyboard: false);
        if (profile)
            app.AssertPhotoDraft(0, "2024", "Keep this");
        else
            app.AssertEventCaptions("Keep this");
        await app.ShowCropAsync();
        app.AssertTrim(0, 0, 0, 0);
    }

    private static async Task CheckResetAsync(CollectionAppDriver app, bool profile)
    {
        if (profile)
        {
            await app.AssertAlbumPixelsAsync(1, 96, 64, "RGBY");
            await app.ReturnToProfileAsync(keyboard: true);
            await app.AssertMainPixelsAsync(96, 64, "RGBY");
            await app.AssertSidebarPixelsAsync(5, "RGBY");
            return;
        }
        var bloom = Entry(app);
        await app.AssertEventDiaryAsync(bloom, numbered: true);
        app.AssertDiaryEventPixels(96, 64, "RGBY");
        await app.ReturnToHistoryAsync(bloom, 3, preview: 1);
        app.AssertEventPixels(bloom, 1, "RGBY");
    }
}
