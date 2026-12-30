using System.Reflection;
using Xunit;

namespace Orchideskit.Tests.Harness;

internal static class PortableRecoveryDriver
{
    // As in the portable backup specs, bind only the proposed observation points. The first
    // receives the closed safety archive before verification. The second runs after the
    // originals have been flushed, while the replacement can still roll back.
    private delegate (IReadOnlyList<Orchid> Plants, string? SafetyPath) Recover(
        string path, bool replace, Action<string>? safetyStaged, Action? originalsStaged);

    internal static string RecoverObserved(this OrchidStore store, string path,
        Action<string>? safetyStaged = null, Action? originalsStaged = null)
    {
        var method = typeof(OrchidStore).GetMethod(nameof(OrchidStore.Recover),
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
            [typeof(string), typeof(bool), typeof(Action<string>), typeof(Action)]);
        Assert.True(method is { IsPublic: true } or { IsAssembly: true },
            "Missing OrchidStore.Recover observations before safety verification and replacement commit.");
        var outcome = method.CreateDelegate<Recover>(store)(path, true, safetyStaged, originalsStaged);
        return Assert.IsType<string>(outcome.SafetyPath);
    }
}
