using Microsoft.Data.Sqlite;
using Orchideskit.Tests.Harness;
using Xunit;

namespace Orchideskit.Tests.Specs.Workflows;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class HistoryAndDivisionWorkflowSpecs
{
    [Fact]
    public Task TimelineRecordsEventsReordersOnDateCorrectionAndIsolatesDuplicatePlants() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var newer = app.VisibleOrchids[0];
            var older = app.VisibleOrchids[1];
            await app.SelectOrchidAsync(older.Id);

            await app.AddTimelineEventAsync("Bloom", "2024-02", "Winter spike");
            await app.AddTimelineEventAsync("Fertilizing", "2024-06", "Half dose", fertilizer: "Orchid Grow");
            await app.AddTimelineEventAsync("General note", "", "New root tip");

            Assert.Equal(["Fertilizing", "Bloom", "General note"], app.TimelineEntries.Select(e => e.Kind));
            var feedingId = CollectionAppDriver.RequireValue(app.TimelineEntries[0].EventId);
            var originalRecordedAt = ReadRecordedAt(app.DatabasePath, feedingId);

            // Backdate the Fertilizing entry before the Bloom and change type to Repotting.
            await app.EditTimelineEventAsync(0, kind: "Repotting", date: "2023-11", note: "Fresh bark");

            Assert.Equal(["Bloom", "Repotting", "General note"], app.TimelineEntries.Select(e => e.Kind));
            Assert.Equal(originalRecordedAt, ReadRecordedAt(app.DatabasePath, feedingId));
            Assert.Equal("", app.TimelineEntries[1].Fertilizer);

            // Duplicate sibling must stay untouched.
            await app.SelectOrchidAsync(newer.Id);
            Assert.Empty(app.TimelineEntries);
            Assert.Empty(app.OpenStore().History(newer.Id));
        }, "Vanda Blue", "Vanda Blue");

    [Fact]
    public Task CommittedEventSaveWithFailedTimelineRefreshConfirmsOnceWithoutDuplicateWrite() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var plant = Assert.Single(app.VisibleOrchids);
            var store = app.OpenStore();
            store.SaveEvent(plant.Id, new(null, "Bloom", "2024", "Initial flower"));
            await app.ReopenAsync();
            await app.SelectOrchidAsync(plant.Id);

            var offline = false;
            try
            {
                await app.EditTimelineEventAsync(0, note: "Updated flower", beforeSubmit: dialog =>
                {
                    dialog.Closing += (_, _) =>
                    {
                        File.Move(app.DatabasePath, app.DatabasePath + ".saved");
                        Directory.CreateDirectory(app.DatabasePath);
                        offline = true;
                    };
                });

                Assert.Empty(app.TimelineEntries);
                Assert.Contains($"#{plant.Id}", app.TimelineMessage ?? "");
                Assert.Contains("History", app.TimelineMessage ?? "");
            }
            finally
            {
                if (offline)
                {
                    Directory.Delete(app.DatabasePath);
                    File.Move(app.DatabasePath + ".saved", app.DatabasePath);
                }
            }

            var persisted = Assert.Single(app.OpenStore().History(plant.Id));
            Assert.Equal("Updated flower", persisted.Note);
        }, "Vanda Blue");

    [Fact]
    public Task AddTwoChildrenThenAnotherAfterRestartKeepsOneDivisionAndThePricedMother() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var duplicate = app.VisibleOrchids[0];
            var motherId = app.VisibleOrchids[1].Id;
            Assert.True(app.OpenStore().SavePurchasePrice(motherId, 2500));
            await app.ReopenAsync();
            await app.SelectOrchidAsync(motherId);
            var mother = CollectionAppDriver.Require(app.SelectedOrchid);
            await app.AddTimelineEventAsync("Division", "2022-05", "Spring");
            await app.AddTimelineEventAsync("Division", "2024", "Later");
            var history = app.TimelineEntries;
            var spring = Assert.Single(history, e => e.Date == "2022-05");
            var id = CollectionAppDriver.RequireValue(spring.EventId);
            var recorded = ReadRecordedAt(app.DatabasePath, id);

            app.BeginAddingChildren(spring);
            Assert.Equal(["Vanda"], app.ChildNames);
            Assert.True(app.ChildNameFocused(0));
            app.AddAnotherChild();
            Assert.Equal(["Vanda", "Vanda"], app.ChildNames);
            app.SetChildName(1, "Léa");
            await app.SaveEventDraftAsync();

            Assert.Equal(mother, app.SelectedOrchid);
            Assert.True(app.TimelineActionFocused(spring, "Add child"));
            var firstTwo = app.VisibleOrchids.Where(p => p.Origin is not null).ToArray();
            Assert.Equal(["Léa", "Vanda"], firstTwo.Select(p => p.Name).Order(StringComparer.Ordinal));
            foreach (var child in firstTwo)
                Assert.Contains($"Child: {child.Name} #{child.Id}", app.VisibleProfileText);

            await app.ReopenAsync();
            await app.SelectOrchidAsync(motherId);
            app.BeginAddingChildren(spring);
            Assert.Equal(["Vanda"], app.ChildNames);
            await app.SaveEventDraftAsync();
            Assert.Equal(history, app.TimelineEntries);
            Assert.Equal(mother, app.SelectedOrchid);
            Assert.True(app.TimelineActionFocused(spring, "Add child"));

            var reopened = app.OpenStore();
            var all = reopened.ListAll();
            Assert.Equal(5, all.Count);
            Assert.Distinct(all.Select(p => p.Id));
            Assert.Contains(mother, all);
            Assert.Contains(duplicate, all);
            Assert.Empty(reopened.History(duplicate.Id));
            Assert.Equal(history, reopened.History(motherId));
            Assert.Equal(recorded, ReadRecordedAt(app.DatabasePath, id));
            Assert.All(firstTwo, child => Assert.Contains(child, all));
            var children = all.Except([mother, duplicate]).ToArray();
            Assert.Equal("Vanda", Assert.Single(children.Except(firstTwo)).Name);
            Assert.All(children, child =>
            {
                Assert.Null(child.PurchasePriceCents);
                Assert.Equal(new DivisionOrigin(id, motherId, "2022-05"), child.Origin);
                Assert.Empty(reopened.History(child.Id));
            });
        }, "Vanda", "Vanda");

    [Fact]
    public Task BlankChildKeepsTheDraftAndEscapeLeavesTheDivisionAndItsLinksUntouched() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var mother = Assert.Single(app.VisibleOrchids);
            await app.SelectOrchidAsync(mother.Id);
            await app.AddTimelineEventAsync("Division", "2022", "Kept");
            var division = Assert.Single(app.TimelineEntries);
            app.BeginAddingChildren(division);
            app.SetChildName(0, "Léa");
            app.AddAnotherChild();
            app.SetChildName(1, "  ");

            Assert.Contains("child name", await app.AttemptRejectedSaveAsync());
            Assert.True(app.ChildNameFocused(1));
            Assert.Equal(["Léa", "  "], app.ChildNames);
            app.SetChildName(1, "Amber");
            await app.CancelEventAsync();

            Assert.True(app.TimelineActionFocused(division, "Add child"));
            Assert.Equal(mother, app.SelectedOrchid);
            Assert.Equal([mother], app.VisibleOrchids);
            Assert.DoesNotContain("Division · 2022", app.VisibleProfileText);
            var reopened = app.OpenStore();
            Assert.Equal([mother], reopened.ListAll());
            Assert.Equal([division], reopened.History(mother.Id));
        }, "Vanda");

    [Fact]
    public Task FailedSecondChildRollsBackBothNamesAndRetryAppendsExactlyOnce() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var mother = Assert.Single(app.VisibleOrchids);
            var store = app.OpenStore();
            var id = CollectionAppDriver.RequireValue(store.SaveEvent(mother.Id,
                new(null, "Division", "2022", "Kept"), "Existing"));
            var before = store.ListAll();
            await app.ReopenAsync();
            await app.SelectOrchidAsync(mother.Id);
            var division = Assert.Single(app.TimelineEntries);
            app.BeginAddingChildren(division);
            app.SetChildName(0, "Amber");
            app.AddAnotherChild();
            app.SetChildName(1, "Léa");
            ExecuteSql(app.DatabasePath, """
                CREATE TRIGGER reject_second_child BEFORE INSERT ON orchids WHEN NEW.name = 'Léa'
                BEGIN SELECT RAISE(ABORT, 'Second insert failed'); END;
                """);

            Assert.Contains("try again", await app.AttemptRejectedSaveAsync(), StringComparison.OrdinalIgnoreCase);
            Assert.Equal(["Amber", "Léa"], app.ChildNames);
            Assert.Equal(before, app.VisibleOrchids);
            Assert.Equal(before, app.OpenStore().ListAll());
            Assert.Equal([division], store.History(mother.Id));

            ExecuteSql(app.DatabasePath, "DROP TRIGGER reject_second_child;");
            await app.SaveEventDraftAsync();
            Assert.True(app.TimelineActionFocused(division, "Add child"));
            var after = app.OpenStore().ListAll();
            Assert.Equal(after, app.VisibleOrchids);
            Assert.Equal(before.Count + 2, after.Count);
            Assert.All(before, plant => Assert.Contains(plant, after));
            var added = after.Except(before).ToArray();
            Assert.Equal(["Amber", "Léa"], added.Select(p => p.Name).Order(StringComparer.Ordinal));
            Assert.All(added, p => Assert.Equal(new DivisionOrigin(id, mother.Id, "2022"), p.Origin));
            Assert.Equal([division], store.History(mother.Id));
        }, "Vanda");

    [Fact]
    public Task UnavailableTimelineCanReloadTheSelectedOrchidWithoutOpeningASeparateWindow() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var first = app.VisibleOrchids[0];
            var second = app.VisibleOrchids[1];
            var store = app.OpenStore();
            store.SaveEvent(first.Id, new(null, "Bloom", "2021", "First"));
            var id = store.SaveEvent(second.Id, new(null, "Division", null, "Second"));
            await app.SelectOrchidAsync(first.Id);
            Assert.Equal("First", Assert.Single(app.TimelineEntries).Note);

            await InterruptBeforeSelectionAsync(app.DatabasePath);
            try
            {
                await app.SelectOrchidAsync(second.Id);
                Assert.Empty(app.TimelineEntries);
                Assert.Contains("History", app.TimelineMessage);
            }
            finally
            {
                RestoreAccess(app.DatabasePath);
            }

            await app.ReloadHistoryAsync();
            Assert.Equal(second, app.SelectedOrchid);
            Assert.Equal(new HistoryEntry(id, "Division", null, "Second"), Assert.Single(app.TimelineEntries));
        }, "Vanda", "Vanda");

    private static async Task InterruptBeforeSelectionAsync(string path)
    {
        // Profile and sidebar reads can outlast History. Match the driver's WaitUntilAsync budget.
        const int sharingViolation = unchecked((int)0x80070020);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (true)
        {
            try
            {
                File.Move(path, path + ".offline");
                break;
            }
            catch (IOException error) when (OperatingSystem.IsWindows() && error.HResult == sharingViolation)
            {
                await Task.Delay(10, timeout.Token);
            }
        }
        Directory.CreateDirectory(path);
    }

    [Fact]
    public Task ReloadAfterACommittedChildSaveRecoversTheLinkWithoutCreatingAnotherChild() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var mother = Assert.Single(app.VisibleOrchids);
            await app.SelectOrchidAsync(mother.Id);
            await app.AddTimelineEventAsync("Division", "2023", "Basket");
            var division = Assert.Single(app.TimelineEntries);
            app.BeginAddingChildren(division);
            app.SetChildName(0, "Léa");

            try
            {
                // Interrupt the read only after the editor has committed the new plant.
                await app.SaveEventDraftAsync(onClosing: () => InterruptAccess(app.DatabasePath));
                Assert.Contains("saved", app.TimelineMessage, StringComparison.OrdinalIgnoreCase);
                Assert.Contains($"#{mother.Id}", app.TimelineMessage);
            }
            finally
            {
                RestoreAccess(app.DatabasePath);
            }

            var saved = app.OpenStore().ListAll();
            var child = Assert.Single(saved, p => p.Id != mother.Id);
            Assert.Equal("Léa", child.Name);
            Assert.Equal(new DivisionOrigin(CollectionAppDriver.RequireValue(division.EventId), mother.Id, "2023"), child.Origin);
            await app.ReloadHistoryAsync();
            Assert.Equal([division], app.TimelineEntries);
            Assert.Equal(saved, app.VisibleOrchids);
            await app.FollowProfileLinkAsync($"Child: Léa #{child.Id}", "2023");
            Assert.Equal(child, app.SelectedOrchid);
            Assert.Equal(saved, app.OpenStore().ListAll());
        }, "Vanda");

    [Fact]
    public Task CorrectingAnOlderDivisionUpdatesOnlyItsChildrenEvenWhenTheyAreAllArchived() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var mother = Assert.Single(app.VisibleOrchids);
            var store = app.OpenStore();
            var older = CollectionAppDriver.RequireValue(store.SaveEvent(mother.Id,
                new(null, "Division", "2021", "Two shoots"), "Vanda", "Léa"));
            var siblings = store.List().Where(p => p.Origin?.EventId == older).ToArray();
            Assert.Equal(2, siblings.Length);
            foreach (var child in siblings)
                Assert.True(store.Archive(child.Id, "Sold", "2024", "Basket"));
            var newer = CollectionAppDriver.RequireValue(store.SaveEvent(mother.Id,
                new(null, "Division", "2023", "Later"), "Vanda"));
            var other = Assert.Single(store.List(), p => p.Origin?.EventId == newer);
            var before = store.ListAll();
            var recorded = ReadRecordedAt(app.DatabasePath, older);

            await app.ReopenAsync();
            await app.SelectOrchidAsync(mother.Id);
            Assert.Equal([newer, older], app.TimelineEntries.Select(e => e.EventId));
            await app.EditTimelineEventAsync(1, date: "2022-05", note: "Two roots",
                beforeSubmit: _ => Assert.False(app.CanChangeEventType));

            var corrected = new HistoryEntry(older, "Division", "2022-05", "Two roots");
            Assert.True(app.TimelineActionFocused(corrected, "Edit"));
            Assert.Equal([new HistoryEntry(newer, "Division", "2023", "Later"), corrected], app.TimelineEntries);
            Assert.Equal(recorded, ReadRecordedAt(app.DatabasePath, older));
            Assert.Equal(before.Select(p => p.Origin?.EventId == older
                ? p with { Origin = new DivisionOrigin(older, mother.Id, "2022-05") } : p), app.OpenStore().ListAll());

            Assert.DoesNotContain("Division · 2021", app.VisibleProfileText);
            Assert.Single(app.VisibleProfileText, t => t == "Division · May 2022");
            Assert.Single(app.VisibleProfileText, t => t == "Division · 2023");
            foreach (var child in siblings)
            {
                await app.FollowProfileLinkAsync($"Child: {child.Name} #{child.Id} (archived)", "May 2022");
                Assert.Equal(child.Id, app.SelectedOrchid?.Id);
                await app.FollowProfileLinkAsync($"Mother: Vanda #{mother.Id}", "May 2022");
            }
            await app.FollowProfileLinkAsync($"Child: Vanda #{other.Id}", "2023");
            Assert.Equal(other, app.SelectedOrchid);
            Assert.Contains("Division · 2023", app.VisibleProfileText);
        }, "Vanda");

    [Fact]
    public Task DatedLinksCrossAnArchivedGenerationInBothDirectionsWithoutChangingTheFamily() =>
        CollectionAppDriver.RunAsync(async app =>
        {
            var mother = Assert.Single(app.VisibleOrchids);
            var store = app.OpenStore();
            store.SaveEvent(mother.Id, new(null, "Division", "2020-03", ""), "Vanda");
            var child = Assert.Single(store.List(), p => p.Origin?.MotherId == mother.Id);
            store.SaveEvent(child.Id, new(null, "Division", "2022-04-03", ""), "Vanda");
            var grandchild = Assert.Single(store.List(), p => p.Origin?.MotherId == child.Id);
            Assert.True(store.Archive(child.Id, "Given away", "2024", "With pot"));
            var family = store.ListAll();
            await app.ReopenAsync();
            await app.SelectOrchidAsync(mother.Id);

            await app.FollowProfileLinkAsync($"Child: Vanda #{child.Id} (archived)", "March 2020");
            Assert.Equal("Archive", app.CurrentSection);
            Assert.Equal(child.Id, app.SelectedOrchid?.Id);
            Assert.True(app.ProfileHeadingFocused);
            Assert.Contains("Division · March 2020", app.VisibleProfileText);
            Assert.Contains("Division · 3 April 2022", app.VisibleProfileText);

            await app.FollowProfileLinkAsync($"Child: Vanda #{grandchild.Id}", "3 April 2022");
            Assert.Equal("My orchids", app.CurrentSection);
            Assert.Equal(grandchild, app.SelectedOrchid);
            Assert.Contains("Division · 3 April 2022", app.VisibleProfileText);
            await app.FollowProfileLinkAsync($"Mother: Vanda #{child.Id} (archived)", "3 April 2022");
            Assert.Equal("Archive", app.CurrentSection);
            Assert.Equal(child.Id, app.SelectedOrchid?.Id);
            await app.FollowProfileLinkAsync($"Mother: Vanda #{mother.Id}", "March 2020");
            Assert.Equal("My orchids", app.CurrentSection);
            Assert.Equal(mother, app.SelectedOrchid);
            Assert.True(app.ProfileHeadingFocused);
            Assert.Equal(family, app.OpenStore().ListAll());
        }, "Vanda");

    private static void InterruptAccess(string path)
    {
        File.Move(path, path + ".offline");
        Directory.CreateDirectory(path);
    }

    private static void RestoreAccess(string path)
    {
        if (!File.Exists(path + ".offline"))
            return;
        Directory.Delete(path);
        File.Move(path + ".offline", path);
    }

    private static void ExecuteSql(string databasePath, string sql)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Pooling = false
        }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static string ReadRecordedAt(string databasePath, long eventId)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Pooling = false
        }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT recorded_at FROM events WHERE id = $id;";
        command.Parameters.AddWithValue("$id", eventId);
        return Assert.IsType<string>(command.ExecuteScalar());
    }
}
