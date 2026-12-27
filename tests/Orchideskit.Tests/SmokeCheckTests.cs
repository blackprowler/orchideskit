using System.Diagnostics;
using Xunit;

namespace Orchideskit.Tests;

public sealed class SmokeCheckTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("orchideskit-smoke-");

    [Fact]
    public void SmokeCheckVerifiesPersistenceBackupAndPlacementInFreshDirectory()
    {
        var result = RunSmokeCheck(_directory.FullName);
        Assert.Equal(0, result.ExitCode);
        Assert.True(File.Exists(Path.Combine(_directory.FullName, "collection.db")));
        Assert.True(File.Exists(Path.Combine(_directory.FullName, "collection.db-window.json")));
        var store = new OrchidStore(Path.Combine(_directory.FullName, "collection.db"));
        Assert.Equal(3, store.ListAll().Count);
    }

    [Fact]
    public void SmokeCheckRefusesMissingOrRelativeDataDirectory()
    {
        var missing = RunSmokeCheck(null);
        Assert.NotEqual(0, missing.ExitCode);
        Assert.Contains("ORCHIDESKIT_DATA_DIR", missing.Output);

        var relative = RunSmokeCheck("relative-orchideskit-smoke");
        Assert.NotEqual(0, relative.ExitCode);
        Assert.Contains("ORCHIDESKIT_DATA_DIR", relative.Output);
    }

    [Fact]
    public void SmokeCheckRefusesNonEmptyCollectionDirectoryWithoutModifyingExistingDatabase()
    {
        var dbPath = Path.Combine(_directory.FullName, "collection.db");
        var store = new OrchidStore(dbPath);
        store.Add("Existing Orchid");
        var before = File.ReadAllBytes(dbPath);

        var result = RunSmokeCheck(_directory.FullName);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("already exists", result.Output);
        Assert.Equal(before, File.ReadAllBytes(dbPath));
    }

    private static (int ExitCode, string Output) RunSmokeCheck(string? dataDir)
    {
        var appDll = typeof(App).Assembly.Location;
        var dotnet = FindDotnetExecutable();
        var startInfo = new ProcessStartInfo(dotnet)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        startInfo.ArgumentList.Add(appDll);
        startInfo.ArgumentList.Add("--smoke-check");
        if (dataDir is null)
            startInfo.Environment.Remove("ORCHIDESKIT_DATA_DIR");
        else
            startInfo.Environment["ORCHIDESKIT_DATA_DIR"] = dataDir;
        // Ensure headless environments never inherit an ambient display session during CLI smoke checks.
        startInfo.Environment.Remove("DISPLAY");
        startInfo.Environment.Remove("WAYLAND_DISPLAY");

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Failed to start Orchideskit smoke check process.");
        var stdout = process.StandardOutput.ReadToEnd();
        var stderr = process.StandardError.ReadToEnd();
        Assert.True(process.WaitForExit(15_000), "Smoke check process timed out.");
        return (process.ExitCode, stdout + stderr);
    }

    private static string FindDotnetExecutable()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        var exeName = OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet";
        while (dir is not null)
        {
            var local = Path.Combine(dir.FullName, ".dotnet", exeName);
            if (File.Exists(local))
                return local;
            dir = dir.Parent;
        }
        return "dotnet";
    }

    public void Dispose() => _directory.Delete(recursive: true);
}
