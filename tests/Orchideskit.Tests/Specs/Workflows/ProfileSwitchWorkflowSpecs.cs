using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;
using static Orchideskit.Tests.Specs.Persistence.ProfileEditData;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class ProfileSwitchWorkflowSpecs
{
    [Theory]
    [InlineData(720, 600)]
    [InlineData(1280, 800)]
    public Task AllSixFieldsAndEditorActionsStayBesideTheSearchableSavedRows(int width, int height) =>
        CollectionAppDriver.RunWithSetupAsync(SeedSidebar, async app =>
        {
            var source = app.VisibleOrchids[^1];
            var destination = app.VisibleOrchids[1];
            await app.EditProfileAsync(source);
            Assert.Equal(Original, app.ReadProfileDraft());
            app.FillProfile(Changed);
            app.AssertEditorBesideSidebar(source);

            app.SearchDuringEdit("and");
            Assert.Equal([destination, source], app.VisibleOrchids);
            Assert.Equal(Changed, app.ReadProfileDraft());
            await app.RequestProfileSwitchAsync(destination);
            await app.AnswerDraftPromptAsync("Discard");
            await app.AssertSwitchedAsync(destination);
            Assert.Equal("and", app.SearchText);
            AssertWrites(app, 0);
        }, new(width, height));

    [Fact]
    public Task KeyboardSaveCommitsOnceBeforeSwitchingDespiteRepeatedSaveAnotherRowAndClose() =>
        CollectionAppDriver.RunWithSetupAsync(SeedSidebar, async app =>
        {
            var other = app.VisibleOrchids[0];
            var destination = app.VisibleOrchids[1];
            var source = app.VisibleOrchids[2];
            var history = app.OpenStore().History(source.Id);
            await app.EditProfileAsync(source, byKeyboard: true);
            app.FillProfile(Changed);

            await app.SaveBeforeSwitchUnderLockAsync(destination, other);
            Assert.Equal(app.OpenStore().History(destination.Id), app.TimelineEntries);
            Assert.Equal([other, destination, Updated(source)], app.VisibleOrchids);
            await app.ReopenAsync();
            Assert.Equal([other, destination, Updated(source)], app.VisibleOrchids);
            Assert.Equal(history, app.OpenStore().History(source.Id));
            AssertWrites(app, 1);
        }, new(720, 600));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task DiscardOpensTheOtherDuplicateWithoutWritingEvenAnInvalidDraft(bool archived) =>
        WithDraft(async (app, source, destination) =>
        {
            app.ChangeProfileField("price", "-1");
            await app.RequestProfileSwitchAsync(destination);
            await app.AnswerDraftPromptAsync("Discard");
            await app.AssertSwitchedAsync(destination);
            Assert.Equal(app.OpenStore().History(destination.Id), app.TimelineEntries);
            await app.ReopenAsync();
            Assert.Equal([destination, source], app.OpenStore().ListAll());
            AssertWrites(app, 0);
        }, archived);

    [Theory]
    [InlineData("Cancel", true)]
    [InlineData("Escape", false)]
    public Task CancellingTheSwitchRefocusesAllSixEditsUntilTheEditorItselfIsCancelled(
        string choice, bool escapeEditor) =>
        WithDraft(async (app, source, destination) =>
        {
            await app.RequestProfileSwitchAsync(destination);
            await app.AnswerDraftPromptAsync(choice);
            app.AssertDraftFocused();
            Assert.Equal(Changed, app.ReadProfileDraft());
            app.AssertSavedRow(source);
            await app.CancelProfileAsync(escapeEditor);
            app.AssertSelectedProfile(source);
            Assert.Equal([destination, source], app.OpenStore().ListAll());
            AssertWrites(app, 0);
        });

    [Fact]
    public Task EscapeClearsOnlySearchAndEscapeInEmptySearchStillLeavesTheDraftUsable() =>
        WithDraft(async (app, source, destination) =>
        {
            app.SearchDuringEdit("and");
            app.AssertSearchSummary("2 of 2");
            app.ClearSearchWithEscape();
            app.EscapeInEmptySearch();
            Assert.Equal(Changed, app.ReadProfileDraft());
            app.AssertSavedRow(source);
            await app.SaveProfileAsync();
            Assert.Equal([destination, Updated(source)], app.OpenStore().ListAll());
            AssertWrites(app, 1);
        });

    [Fact]
    public Task ChoosingTheSameIdKeepsTheDraftAndRevertingEveryFieldAllowsADirectSwitch() =>
        WithDraft(async (app, source, destination) =>
        {
            await app.ChooseWithoutPromptAsync(source);
            Assert.Equal(Changed, app.ReadProfileDraft());
            app.AssertSavedRow(source);
            app.FillProfile(Original);
            await app.ChooseWithoutPromptAsync(destination);
            await app.AssertSwitchedAsync(destination);
            AssertWrites(app, 0);
        });

    [Fact]
    public Task InvalidPriceKeepsTheDraftAndACorrectedSwitchAsksAgainBeforeSaving() =>
        WithDraft(async (app, source, destination) =>
        {
            var invalid = Changed with { Price = "12,501" };
            app.ChangeProfileField("price", invalid.Price);
            await app.RequestProfileSwitchAsync(destination);
            await app.ExpectRejectedPromptSaveAsync("decimal");
            Assert.Equal(invalid, app.ReadProfileDraft());
            app.AssertSavedRow(source);
            AssertWrites(app, 0);

            app.ChangeProfileField("price", Changed.Price);
            await app.RequestProfileSwitchAsync(destination);
            AssertWrites(app, 0);
            await app.AnswerDraftPromptAsync("Save");
            await app.AssertSwitchedAsync(destination);
            Assert.Equal([destination, Updated(source)], app.OpenStore().ListAll());
            AssertWrites(app, 1);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task AfterRollbackSavingTheDraftDirectlyDoesNotReplayTheFailedSwitchOrAppClose(bool closeApp) =>
        WithDraft(async (app, source, destination) =>
        {
            Sql(app.DatabasePath, """
                CREATE TRIGGER interrupt AFTER UPDATE ON orchids
                BEGIN SELECT RAISE(ABORT, 'Interrupted profile update'); END;
                """);
            if (closeApp)
                await app.RequestProfileCloseAsync(closeApp: true);
            else
                await app.RequestProfileSwitchAsync(destination);
            await app.ExpectRejectedPromptSaveAsync("try again");
            Assert.Equal(Changed, app.ReadProfileDraft());
            app.AssertSavedRow(source);
            Assert.Equal([destination, source], app.OpenStore().ListAll());
            AssertWrites(app, 0);

            Sql(app.DatabasePath, "DROP TRIGGER interrupt;");
            await app.SaveProfileAsync();
            app.AssertSelectedProfile(Updated(source));
            await app.ReopenAsync();
            Assert.Equal([destination, Updated(source)], app.VisibleOrchids);
            AssertWrites(app, 1);
        });

    [Fact]
    public Task AnArchivedSwitchSurvivesFailedHistoryAndReloadReadsOnlyTheDestination() =>
        WithDraft(async (app, source, destination) =>
        {
            var history = app.OpenStore().History(destination.Id);
            await app.RequestProfileSwitchAsync(destination);
            Sql(app.DatabasePath, "ALTER TABLE events RENAME COLUMN fertilizer TO unavailable;");
            try
            {
                await app.AnswerDraftPromptAsync("Save");
                await app.AssertSwitchedAsync(destination);
                Assert.Contains("Reload History", app.TimelineMessage ?? "", StringComparison.OrdinalIgnoreCase);
                AssertWrites(app, 1);
            }
            finally
            {
                Sql(app.DatabasePath, "ALTER TABLE events RENAME COLUMN unavailable TO fertilizer;");
            }
            await app.ReloadHistoryAsync();
            Assert.Equal(history, app.TimelineEntries);
            await app.ReopenAsync();
            app.SwitchToArchive();
            Assert.Equal([destination, Updated(source)], app.VisibleOrchids);
            AssertWrites(app, 1);
        }, archived: true);

    [Theory]
    [InlineData(false, "Cancel")]
    [InlineData(true, "Escape")]
    public Task CancellingCloseEditorOrAppCloseReturnsToTheSameEditableDraft(bool closeApp, string choice) =>
        WithDraft(async (app, source, _) =>
        {
            await app.RequestProfileCloseAsync(closeApp);
            await app.AnswerDraftPromptAsync(choice);
            app.AssertDraftFocused();
            app.AssertSavedRow(source);
            Assert.Equal(Changed, app.ReadProfileDraft());
            await app.CancelProfileAsync(escape: false);
            AssertWrites(app, 0);
        });

    [Theory]
    [InlineData(false, "Save")]
    [InlineData(false, "Discard")]
    [InlineData(true, "Save")]
    [InlineData(true, "Discard")]
    public Task SaveOrDiscardCompletesOnlyTheRequestedEditorOrAppClose(bool closeApp, string choice) =>
        WithDraft(async (app, source, destination) =>
        {
            await app.RequestProfileCloseAsync(closeApp);
            AssertWrites(app, 0);
            if (choice == "Save")
                await app.SaveWithWriterHeldAsync(source);
            else
                await app.AnswerDraftPromptAsync(choice);
            var expected = choice == "Save" ? Updated(source) : source;
            await app.AssertProfileCloseCompletedAsync(closeApp, expected);
            await app.ReopenAsync();
            Assert.Equal([destination, expected], app.VisibleOrchids);
            AssertWrites(app, choice == "Save" ? 1 : 0);
        });

    [Fact]
    public Task ClosingImmediatelyAfterDiscardKeepsTheCollectionLockedUntilDestinationHistoryFinishes() =>
        WithDraft(async (app, source, destination) =>
        {
            await app.RequestProfileSwitchAsync(destination);
            await app.CloseDuringDestinationHistoryAsync(destination);
            await app.ReopenAsync();
            Assert.Equal([destination, source], app.VisibleOrchids);
            AssertWrites(app, 0);
        });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task BackReopensTheUncountedMotherWhileHeadingEnterReturnsToTheMatchingChildOrSearch(bool useBack) =>
        CollectionAppDriver.RunWithSetupAsync(path =>
        {
            var store = new OrchidStore(path);
            var mother = store.Add("Vanda");
            Assert.NotNull(store.SaveEvent(mother.Id, new(null, "Division", "2022", ""), "Vanda", "Vanda"));
        }, async app =>
        {
            var sibling = app.VisibleOrchids[0];
            var child = app.VisibleOrchids[1];
            var mother = app.VisibleOrchids[2];
            var renamed = mother with { Name = "Blue" };
            app.Search("and");
            await app.SelectOrchidAsync(mother.Id);
            app.EnterSelectedProfile();
            await app.RenameSelectedAsync(renamed.Name);
            app.AssertSelectedProfile(renamed);
            await app.FollowProfileLinkAsync($"Child: {child.Name} #{child.Id}", "2022");
            app.AssertSelectedProfile(child);
            Assert.Equal("and", app.SearchText);
            Assert.Equal([sibling, child], app.VisibleOrchids);
            if (useBack)
            {
                await app.BackToRelativeAsync(renamed);
                Assert.Equal("and", app.SearchText);
                Assert.Equal([sibling, child, renamed], app.VisibleOrchids);
                app.AssertSearchSummary("2 of 3");
            }
            app.ReturnFromHeading(useBack ? null : child);
            Assert.Equal("and", app.SearchText);
            Assert.Equal([sibling, child], app.VisibleOrchids);
            app.AssertSearchSummary("2 of 3");
            Assert.Equal([sibling, child, renamed], app.OpenStore().ListAll());
        });

    private static void SeedSidebar(string path)
    {
        SeedDuplicates(path);
        new OrchidStore(path).Add("Cattleya");
    }

    private static Task WithDraft(Func<CollectionAppDriver, Orchid, Orchid, Task> check, bool archived = false) =>
        CollectionAppDriver.RunWithSetupAsync(path => SeedDuplicates(path, archived), async app =>
        {
            if (archived)
                app.SwitchToArchive();
            var source = app.VisibleOrchids[^1];
            var destination = app.VisibleOrchids[0];
            await app.EditProfileAsync(source);
            app.FillProfile(Changed);
            await check(app, source, destination);
        });

    private static void AssertWrites(CollectionAppDriver app, long expected) =>
        Assert.Equal(expected, Sql(app.DatabasePath, "SELECT count(*) FROM writes;"));
}
