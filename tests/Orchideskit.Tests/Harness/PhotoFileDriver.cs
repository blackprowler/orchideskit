using System.Reflection;
using Xunit;

namespace Orchideskit.Tests.Harness;

public sealed partial class CollectionAppDriver
{
    internal bool HoldsCollectionLease => CollectionLocked();
}

// The v13 store has no file actions yet. Bind only the proposed public/internal entry points
// so the specs can run against it. Invoke production delegates directly, including their errors.
internal static class PhotoFileDriver
{
    private delegate (string Path, string? CaptureDate, bool Duplicate, string? Problem)[] InspectFiles(
        long orchidId, long? eventId, string[] paths);

    private delegate long[] SaveFiles(long orchidId, long? eventId,
        (string Path, string? ProfileDate, string Caption)[] files, CancellationToken cancellationToken);

    private delegate Task<long[]> SaveInBackground(long orchidId, long? eventId,
        (string Path, string? ProfileDate, string Caption)[] files, CancellationToken cancellationToken);

    internal static (string Path, string? CaptureDate, bool Duplicate, string? Problem)[] Inspect(
        this OrchidStore store, long orchidId, long? eventId, params string[] paths) =>
        Bind<InspectFiles>(store, "InspectPhotos")(orchidId, eventId, paths);

    // The returned IDs acknowledge a committed selection. Preview failures can be retried separately.
    internal static long[] Import(this OrchidStore store, long orchidId, long? eventId,
        (string Path, string? ProfileDate, string Caption)[] files, CancellationToken cancellationToken = default) =>
        Bind<SaveFiles>(store, "ImportPhotos")(orchidId, eventId, files, cancellationToken);

    internal static Task<long[]> ImportAsync(this MainWindow window, long orchidId, long? eventId,
        (string Path, string? ProfileDate, string Caption)[] files, CancellationToken cancellationToken = default) =>
        Bind<SaveInBackground>(window, "ImportPhotosAsync")(orchidId, eventId, files, cancellationToken);

    internal static string Original(this OrchidStore store, long id) =>
        Bind<Func<long, string>>(store, "PhotoOriginal")(id);

    // Capture the current key and framing. Running the work later returns null if either changed.
    internal static Func<string?> PreparePreview(this OrchidStore store, long id) =>
        Bind<Func<long, Func<string?>>>(store, "PreparePhotoPreview")(id);

    internal static string Preview(this OrchidStore store, long id) =>
        Assert.IsType<string>(store.PreparePreview(id)());

    private static T Bind<T>(object target, string name) where T : Delegate
    {
        var type = target.GetType();
        var operation = type.GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.True(operation is { IsPublic: true } or { IsAssembly: true },
            $"Missing photo operation {type.Name}.{name}.");
        return operation.CreateDelegate<T>(target);
    }
}
