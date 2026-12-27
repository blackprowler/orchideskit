namespace Orchideskit;

internal static class SmokeCheck
{
    internal static int Run()
    {
        try
        {
            var directory = ValidateFreshDirectory();
            using var lease = VerifyExclusiveLock(out var databasePath);
            VerifyStoreAndBackupRoundTrip(databasePath, directory);
            VerifyPlacementJsonRoundTrip();
            Console.WriteLine("Orchideskit smoke check passed.");
            return 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            Console.Error.WriteLine($"Smoke check failed: {ex.Message}");
            return 1;
        }
    }

    private static string ValidateFreshDirectory()
    {
        var directory = Environment.GetEnvironmentVariable("ORCHIDESKIT_DATA_DIR");
        if (string.IsNullOrWhiteSpace(directory) || !Path.IsPathFullyQualified(directory))
            throw new IOException("ORCHIDESKIT_DATA_DIR must be set to an absolute temporary directory.");

        var databasePath = Path.Combine(directory, "collection.db");
        if (File.Exists(databasePath))
            throw new IOException($"Refusing to run smoke check: {databasePath} already exists.");

        return directory;
    }

    private static FileStream VerifyExclusiveLock(out string databasePath)
    {
        var (path, lease) = App.LockCollection();
        databasePath = path;
        try
        {
            using var duplicate = App.LockCollection().Lease;
            throw new InvalidOperationException("Collection lock allowed a second concurrent lease.");
        }
        catch (IOException)
        {
            return lease;
        }
    }

    private static void VerifyStoreAndBackupRoundTrip(string databasePath, string directory)
    {
        var store = new OrchidStore(databasePath);
        var first = store.Add("Phalaenopsis 'Léa'");
        var second = store.Add("Phalaenopsis 'Léa'");
        if (first.Id == second.Id)
            throw new InvalidOperationException("Duplicate plant names did not receive distinct IDs.");

        store.SaveNotes(first.Id, "Smoke note");
        store.SaveSeller(first.Id, "Orchinest Nursery");
        store.SavePurchasePrice(first.Id, 1250);
        store.SaveAcquisitionDate(first.Id, "2024-02-29");
        store.SaveClassification(first.Id, Classification.Hybrid);
        var divisionId = store.SaveEvent(first.Id, new(null, "Division", "2024-03", "Smoke split"), "Phalaenopsis 'Léa'");
        if (divisionId is null || !store.Archive(first.Id, "Sold", "2024-04", "Smoke") || !store.Restore(first.Id))
            throw new InvalidOperationException("Failed to persist event, archive, or restore during smoke check.");

        var expectedPlants = new OrchidStore(databasePath).ListAll();
        var expectedHistory = new OrchidStore(databasePath).History(first.Id);
        if (expectedPlants.Count != 3 || expectedHistory.Count != 3)
            throw new InvalidOperationException("Unexpected plant or history count after reopen.");

        var backupPath = Path.Combine(directory, "smoke-backup.db");
        store.Backup(backupPath);
        store.Rename(first.Id, "Mutated");
        var (recoveredPlants, safetyPath) = store.Recover(backupPath, replace: true);
        if (string.IsNullOrEmpty(safetyPath) || !File.Exists(safetyPath))
            throw new InvalidOperationException("Recovery did not produce a safety backup.");
        if (!recoveredPlants.SequenceEqual(expectedPlants)
            || !new OrchidStore(databasePath).History(first.Id).SequenceEqual(expectedHistory))
            throw new InvalidOperationException("Recovered collection did not match pre-backup snapshot.");
    }

    private static void VerifyPlacementJsonRoundTrip()
    {
        var expected = new WindowPlacement(40, 50, 1280, 800, false, 0.3);
        App.SavePlacement(expected);
        var loaded = App.LoadPlacement();
        if (loaded != expected)
            throw new InvalidOperationException("Window placement JSON round-trip mismatch.");
    }
}
