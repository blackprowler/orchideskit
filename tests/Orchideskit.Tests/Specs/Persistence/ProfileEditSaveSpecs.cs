using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.ProfileEditData;

namespace Orchideskit.Tests.Specs.Persistence;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class ProfileEditSaveSpecs
{
    [Theory]
    [InlineData(false, "12,50")]
    [InlineData(true, "12.50")]
    public Task CombinedSaveChangesOnlyTheOlderNamesakeAndPreservesHistoryAndArchive(bool archived, string euros) =>
        CollectionAppDriver.RunWithSetupAsync(path => SeedDuplicates(path, archived), async app =>
        {
            if (archived)
                app.SwitchToArchive();
            var before = app.OpenStore().ListAll();
            Assert.Equal(before, app.VisibleOrchids);
            var target = before[^1];
            var history = app.OpenStore().History(target.Id);
            var otherHistory = app.OpenStore().History(before[0].Id);
            await app.EditProfileAsync(target);
            Assert.Equal(Original, app.ReadProfileDraft());
            app.FillProfile(Changed with { Price = euros });
            app.AssertSavedRow(target);
            Assert.Equal(before, app.VisibleOrchids);
            Assert.Equal(before, app.OpenStore().ListAll());
            AssertWrites(app, 0);

            await app.SaveProfileAsync();
            var saved = Updated(target);
            app.AssertSavedRow(saved);
            Assert.Contains(saved.Seller, app.VisibleProfileText);
            Assert.Contains("€12.50", app.VisibleProfileText);
            Assert.Contains("February 2023", app.VisibleProfileText);
            Assert.Contains(saved.Notes, app.VisibleProfileText);
            await app.ReopenAsync();
            if (archived)
            {
                Assert.Empty(app.VisibleOrchids);
                app.SwitchToArchive();
            }
            Assert.Equal([before[0], saved], app.VisibleOrchids);
            var store = app.OpenStore();
            Assert.Equal([before[0], saved], store.ListAll());
            Assert.Equal(history, store.History(saved.Id));
            Assert.Equal(otherHistory, store.History(before[0].Id));
            AssertWrites(app, 1);
            await app.EditProfileAsync(saved);
            Assert.Equal(Changed with { Price = "12.50" }, app.ReadProfileDraft());
            await app.CancelProfileAsync(escape: true);
        });

    [Fact]
    public Task LateUpdateFailureRollsBackEveryFieldAndRetryCommitsTheRetainedDraftOnlyOnce() =>
        CollectionAppDriver.RunWithSetupAsync(path => SeedDuplicates(path), async app =>
        {
            var before = app.OpenStore().ListAll();
            var target = before[^1];
            await app.EditProfileAsync(target);
            app.FillProfile(Changed);

            // Interrupt only once all six changes reach SQLite, even across multiple statements.
            Sql(app.DatabasePath, """
                CREATE TABLE originals AS SELECT * FROM orchids;
                CREATE TRIGGER interrupt AFTER UPDATE ON orchids
                WHEN EXISTS (
                    SELECT 1 FROM originals AS p WHERE p.id = NEW.id
                      AND p.name <> NEW.name AND p.classification <> NEW.classification
                      AND p.seller <> NEW.seller AND p.purchase_price_cents IS NOT NEW.purchase_price_cents
                      AND p.acquisition_date IS NOT NEW.acquisition_date AND p.notes <> NEW.notes
                )
                BEGIN SELECT RAISE(ABORT, 'Profile update interrupted'); END;
                """);
            await app.ExpectProfileErrorAsync("try again");
            Assert.Equal(Changed, app.ReadProfileDraft());
            app.AssertSavedRow(target);
            Assert.Equal(before, app.VisibleOrchids);
            Assert.Equal(before, app.OpenStore().ListAll());
            AssertWrites(app, 0);

            Sql(app.DatabasePath, "DROP TRIGGER interrupt;");
            await app.SaveProfileAsync(repeatDuringSave: true);
            await app.ReopenAsync();
            Assert.Equal([before[0], Updated(target)], app.VisibleOrchids);
            AssertWrites(app, 1);
        });

    [Fact]
    public Task ReloadingHistoryAfterACommittedEditCannotResubmitTheProfile() =>
        CollectionAppDriver.RunWithSetupAsync(path => SeedDuplicates(path), async app =>
        {
            var before = app.OpenStore().ListAll();
            var target = before[^1];
            var history = app.OpenStore().History(target.Id);
            await app.EditProfileAsync(target);
            app.FillProfile(Changed);

            // Only the History projection loses a column. Profile writes and collection reads still work.
            Sql(app.DatabasePath, "ALTER TABLE events RENAME COLUMN fertilizer TO unavailable;");
            try
            {
                await app.SaveProfileAsync();
                app.AssertSavedRow(Updated(target));
                Assert.Contains("Reload History", app.TimelineMessage ?? "", StringComparison.OrdinalIgnoreCase);
                AssertWrites(app, 1);
            }
            finally
            {
                Sql(app.DatabasePath, "ALTER TABLE events RENAME COLUMN unavailable TO fertilizer;");
            }

            Assert.Equal([before[0], Updated(target)], app.OpenStore().ListAll());
            await app.ReloadHistoryAsync();
            Assert.Equal(history, app.TimelineEntries);
            await app.ReopenAsync();
            Assert.Equal([before[0], Updated(target)], app.VisibleOrchids);
            AssertWrites(app, 1);
        });

    private static void AssertWrites(CollectionAppDriver app, long expected) =>
        Assert.Equal(expected, Sql(app.DatabasePath, "SELECT count(*) FROM writes;"));
}

internal static class ProfileEditData
{
    internal static ProfileDraft Original => new("Vanda", Classification.Species, "Garden East", "4.25",
        "2021", "White pot");

    internal static ProfileDraft Changed => new("Vanda Blue", Classification.Hybrid, "Léa & Co.", "12,50",
        "2023-02", "Blue pot\nFirst bud!");

    internal static Orchid Updated(Orchid plant) => plant with
    {
        Name = Changed.Name,
        Classification = Changed.Classification,
        Seller = Changed.Seller,
        PurchasePriceCents = 1250,
        AcquisitionDate = Changed.Date,
        Notes = Changed.Notes
    };

    internal static void SeedDuplicates(string path, bool archived = false)
    {
        var store = new OrchidStore(path);
        var target = store.Add(Original.Name);
        var other = store.Add(Original.Name);
        Assert.True(store.SaveClassification(target.Id, Original.Classification));
        Assert.Equal(Original.Seller, store.SaveSeller(target.Id, Original.Seller));
        Assert.True(store.SavePurchasePrice(target.Id, 425));
        Assert.True(store.SaveAcquisitionDate(target.Id, Original.Date));
        Assert.True(store.SaveNotes(target.Id, Original.Notes));
        Assert.True(store.SaveNotes(other.Id, "Glass pot"));
        Assert.NotNull(store.SaveEvent(target.Id, new(null, "Bloom", "2024", "First spike")));
        Assert.NotNull(store.SaveEvent(other.Id, new(null, "Repotting", "2022", "Bark")));
        if (archived)
        {
            Assert.True(store.Archive(target.Id, "Sold", "2025-03", "Fair\nSaturday"));
            Assert.True(store.Archive(other.Id, "Given away", "2025", "Gift"));
        }

        Sql(path, """
            CREATE TABLE writes (orchid_id INTEGER);
            CREATE TRIGGER count_writes AFTER UPDATE ON orchids
            BEGIN INSERT INTO writes VALUES (NEW.id); END;
            """);
    }
}
