using Avalonia.Controls;
using Avalonia.Headless;
using Orchideskit.Tests.Harness;
using Xunit;
using static Orchideskit.Tests.Harness.HeadlessCollectionHarness;

namespace Orchideskit.Tests.Specs.Persistence;

[Collection(IsolatedCollectionDefinition.Name)]
public sealed class FilesystemAndPlacementBoundarySpecs : IDisposable
{
    private const string DataDirVariable = "ORCHIDESKIT_DATA_DIR";
    private readonly string? _previousDataDir = Environment.GetEnvironmentVariable(DataDirVariable);
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("orchideskit-fs-");

    [Fact]
    public async Task RelativeDataDirectoryBlocksStartupSafelyWithoutCreatingDatabase()
    {
        Environment.SetEnvironmentVariable(DataDirVariable, "relative/orchideskit-dir");
        await using var session = HeadlessUnitTestSession.StartNew(typeof(App));
        await session.Dispatch(async () =>
        {
            var window = new MainWindow();
            try
            {
                await WaitForFeedback(window, window.Show);
                window.UpdateLayout();
                Assert.False(CollectionAppDriver.Require(window.FindControl<Border>("Entry")).IsEnabled);
                Assert.Contains("restart", CollectionAppDriver.Require(window.FindControl<TextBlock>("Message")).Text);
                Assert.False(Directory.Exists("relative/orchideskit-dir"));
            }
            finally
            {
                await CloseCollection(window);
            }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task UnicodeDataDirectoryCreatesLockLeaseAndPersistsOrchids()
    {
        var unicodeDir = Path.Combine(_directory.FullName, "Léa’s Collection — #1");
        Environment.SetEnvironmentVariable(DataDirVariable, unicodeDir);

        await using var session = HeadlessUnitTestSession.StartNew(typeof(App));
        await session.Dispatch(async () =>
        {
            var first = new MainWindow();
            try
            {
                await WaitForFeedback(first, first.Show);
                first.UpdateLayout();
                Assert.True(CollectionAppDriver.Require(first.FindControl<Border>("Entry")).IsEnabled);
                Assert.True(File.Exists(Path.Combine(unicodeDir, "collection.db-lock")));

                var second = new MainWindow();
                try
                {
                    await WaitForFeedback(second, second.Show);
                    second.UpdateLayout();
                    Assert.Contains("already open", CollectionAppDriver.Require(second.FindControl<TextBlock>("Message")).Text);
                }
                finally
                {
                    await CloseCollection(second);
                }
            }
            finally
            {
                await CloseCollection(first);
            }
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public void SaveAndLoadPlacementRoundTripValidPreferencesAtomically()
    {
        Environment.SetEnvironmentVariable(DataDirVariable, _directory.FullName);
        var expected = new WindowPlacement(-120, 48, 1340, 820, Maximized: true, ListShare: 0.31);

        App.SavePlacement(expected);

        Assert.Equal(expected, App.LoadPlacement());
        Assert.Single(_directory.GetFiles("collection.db-window.json*"));
    }

    [Fact]
    public void SavePlacementIgnoresNullAndUnwritableDestinationWithoutThrowing()
    {
        Environment.SetEnvironmentVariable(DataDirVariable, _directory.FullName);

        App.SavePlacement(null);
        Assert.Null(App.LoadPlacement());
        Assert.Empty(_directory.GetFiles());

        // Blocking the target filename with a directory portably simulates an unwritable path on Linux and Windows.
        var blockedPath = Path.Combine(_directory.FullName, "collection.db-window.json");
        Directory.CreateDirectory(blockedPath);
        App.SavePlacement(new WindowPlacement(10, 10, 1000, 700, false, 0.3));
        Assert.Null(App.LoadPlacement());
    }

    [Theory]
    [InlineData("{not valid json")]
    [InlineData("null")]
    [InlineData("")]
    public void LoadPlacementReturnsNullSafelyOnCorruptOrEmptyJson(string content)
    {
        Environment.SetEnvironmentVariable(DataDirVariable, _directory.FullName);
        var path = Path.Combine(_directory.FullName, "collection.db-window.json");
        File.WriteAllText(path, content);

        Assert.Null(App.LoadPlacement());
    }

    [Fact]
    public void LoadPlacementRejectsOversizedPreferenceFiles()
    {
        Environment.SetEnvironmentVariable(DataDirVariable, _directory.FullName);
        var path = Path.Combine(_directory.FullName, "collection.db-window.json");
        var padding = new string(' ', 5000);
        File.WriteAllText(path, $"{padding}{{\"X\":1,\"Y\":2,\"Width\":900,\"Height\":700,\"Maximized\":false,\"ListShare\":null}}");

        Assert.Null(App.LoadPlacement());
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(DataDirVariable, _previousDataDir);
        _directory.Delete(recursive: true);
    }
}
