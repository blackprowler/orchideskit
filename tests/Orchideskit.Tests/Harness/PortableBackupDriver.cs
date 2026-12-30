using System.Reflection;
using Xunit;

namespace Orchideskit.Tests.Harness;

// D145 keeps the normal picker and safety copies on the existing path until recovery is ready.
// Bind the proposed operations at run time, as in PhotoFileDriver. Never emulate a missing operation.
internal static class PortableBackupDriver
{
    // The first observation is between the online snapshot and reading originals. The second
    // receives the closed sibling ZIP before it is verified and atomically published.
    private delegate void Create(string path, bool includePhotos, bool overwrite,
        Action? snapshotTaken, Action<string>? staged);

    internal static void SavePortable(this OrchidStore store, string destination, bool includePhotos = true,
        bool overwrite = false, Action<string>? staged = null) =>
        Bind<Create>(store, "CreatePortableBackup")(destination, includePhotos, overwrite, null, staged);

    internal static void ObserveSnapshot(this OrchidStore store, string destination, Action snapshotTaken) =>
        Bind<Create>(store, "CreatePortableBackup")(destination, true, false, snapshotTaken, null);

    internal static void VerifyPortable(this OrchidStore store, string path, bool includePhotos) =>
        Bind<Action<string, bool>>(store, "ValidatePortableBackup")(path, includePhotos);

    internal static void UsePortableBackups(this MainWindow window, Action<string>? staged = null) =>
        Bind<Action<Action<string>?>>(window, "EnablePortableBackup")(staged);

    private static T Bind<T>(object target, string name) where T : Delegate
    {
        var type = target.GetType();
        var operation = type.GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.True(operation is { IsPublic: true } or { IsAssembly: true },
            $"Missing portable backup operation {type.Name}.{name}.");
        return operation.CreateDelegate<T>(target);
    }
}
