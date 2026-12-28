using Avalonia;
using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Specs.Persistence.EventSessionData;

namespace Orchideskit.Tests.Specs.AccessibilityAndLayout;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class ActivityNavigationSpecs
{
    [Theory]
    [InlineData(720, 600)]
    [InlineData(930, 650)]
    [InlineData(1280, 800)]
    public Task ReturningFromActivityKeepsTheHeaderAndTheKeyboardRouteFromTheLastOrchid(int width, int height) =>
        CollectionAppDriver.RunWithSetupAsync(path => SeedActivity(path, 2), async app =>
        {
            var last = app.VisibleOrchids[^1];
            await app.GoToLastOrchidByKeyboardAsync();
            var before = app.CollectionHeaderAndPathToActivity();
            await app.OpenActivityAsync(byKeyboard: true);
            app.GoToLastActivityGroupByKeyboard();
            app.ToggleFocusedActivityGroup();
            app.ToggleFocusedActivityGroup();
            await app.ReturnToOrchidByKeyboardAsync(last);
            Assert.Equal(before, app.CollectionHeaderAndPathToActivity());
        }, new(width, height));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task AccessibleActivityFollowsKeyboardFocusAcrossPagesAndExposesExpandedMembers(bool startAtEnd) =>
        CollectionAppDriver.RunWithSetupAsync(path => SeedActivity(path, 2), async app =>
        {
            var plants = app.VisibleOrchids;
            await app.OpenActivityAsync();
            if (startAtEnd)
                app.GoToLastActivityGroupByKeyboard();
            var accessible = app.ObserveAccessibleActivity();
            app.AssertAccessibleActivityFocus(accessible(), startAtEnd ? app.ActivityCount - 1 : 0);
            if (startAtEnd)
            {
                app.GoToFirstActivityByKeyboard();
                app.AssertAccessibleActivityFocus(accessible(), 0);
            }
            else
            {
                app.GoToLastActivityGroupByKeyboard();
                app.AssertAccessibleActivityFocus(accessible(), app.ActivityCount - 1);
                app.ToggleFocusedActivityGroup();
                app.AssertAccessibleActivityFocus(accessible(), app.ActivityCount - 1, plants[0], plants[1]);
            }
        }, new(720, 600));

    [Fact]
    public Task ExpandingALongLastGroupStartsAtItsHeadingAndPagesToTheFinalMember() =>
        CollectionAppDriver.RunWithSetupAsync(path => SeedActivity(path, 41), async app =>
        {
            await app.OpenActivityAsync();
            app.GoToLastActivityGroupByKeyboard();
            app.ToggleFocusedActivityGroup();
            app.AssertCanReadWholeActivityGroupByKeyboard(41);
        }, new(720, 600));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task PagingBothWaysShowsEveryMemberNameAndIdInFullAtLeastOnce(bool largeText) =>
        CollectionAppDriver.RunWithSetupAsync(path => SeedActivity(path, 41), async app =>
        {
            if (largeText)
                CollectionAppDriver.Require(Application.Current).Resources["ControlContentThemeFontSize"] = 24d;
            var members = app.VisibleOrchids.Take(41).Select(plant => $"{plant.Name} #{plant.Id}").ToArray();
            await app.OpenActivityAsync(byKeyboard: true);
            app.GoToLastActivityGroupByKeyboard();
            app.ToggleFocusedActivityGroup();

            var down = app.ReadFullLabelsWhilePagingGroup(down: true);
            var up = app.ReadFullLabelsWhilePagingGroup(down: false);
            Assert.Empty(members.Except(down).Select(name => $"Page Down missed {name}")
                .Concat(members.Except(up).Select(name => $"Page Up missed {name}")));
        }, new(720, 607));

    [Theory]
    [InlineData(720, 600, false)]
    [InlineData(980, 650, false)]
    [InlineData(720, 600, true)]
    [InlineData(980, 650, true)]
    public Task PagingActivityMovesVisibleFocusAndArrowsContinueFromThere(int width, int height, bool backwards) =>
        CollectionAppDriver.RunWithSetupAsync(path => SeedActivity(path, 2), async app =>
        {
            await app.OpenActivityAsync();
            if (backwards)
                app.GoToLastActivityGroupByKeyboard();
            else
                app.GoToFirstActivityByKeyboard();
            app.PageActivityAndContinueByArrow(backwards);
            app.GoToLastActivityGroupByKeyboard();
        }, new(width, height));

    private static void SeedActivity(string path, int recipients)
    {
        var store = new OrchidStore(path);
        Sql(path, """
            WITH RECURSIVE plants(id) AS (SELECT 1 UNION ALL SELECT id + 1 FROM plants WHERE id < 130)
            INSERT INTO orchids (id, name) SELECT id, 'Vanda' FROM plants;
            WITH RECURSIVE entries(id) AS (SELECT 1 UNION ALL SELECT id + 1 FROM entries WHERE id < 2500)
            INSERT INTO events (orchid_id, kind, event_date, note, fertilizer, recorded_at)
            SELECT 1 + id % 130, 'Bloom', '2024', 'Spike ' || id, '', '2025-03-16T23:59:49.0000000Z' FROM entries;
            """);
        SeedSession(path, new DateTime(2024, 3, 10, 8, 0, 0, DateTimeKind.Utc),
            new(null, "Division", "2023", "Split"), store.List().Take(recipients).ToArray());
    }
}
