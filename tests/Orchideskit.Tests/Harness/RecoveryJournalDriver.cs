using System.Reflection;
using Xunit;

namespace Orchideskit.Tests.Harness;

internal static class RecoveryJournalDriver
{
    private delegate (IReadOnlyList<Orchid> Plants, string? SafetyPath) Recover(
        string path, Action? beforeJournalLookup, Action? journalOpened);

    // Let SQLite resolve the competing write inside the real file check. The observer
    // supplies neither file metadata nor a validation result.
    internal static string RecoverDuringJournalCheck(this OrchidStore store, string source,
        bool afterOpen, Action resolveWrite)
    {
        var method = typeof(OrchidStore).GetMethod(nameof(OrchidStore.Recover),
            BindingFlags.NonPublic | BindingFlags.Instance, [typeof(string), typeof(Action), typeof(Action)]);
        Assert.True(method is { IsAssembly: true }, "Missing recovery journal observations.");
        var recover = method.CreateDelegate<Recover>(store);
        var calls = 0;
        void Resolve()
        {
            calls++;
            resolveWrite();
        }

        var result = afterOpen ? recover(source, null, Resolve) : recover(source, Resolve, null);
        Assert.Equal(1, calls);
        return Assert.IsType<string>(result.SafetyPath);
    }
}
