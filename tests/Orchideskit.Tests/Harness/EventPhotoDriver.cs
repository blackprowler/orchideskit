using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using Xunit;

namespace Orchideskit.Tests.Harness;

// Like PhotoFileDriver, bind only the store boundary. The app owns the review, SQL and file work.
internal static class EventPhotoDriver
{
    internal sealed record Review(string Path, bool Duplicate, string? Problem, string? CaptureDate, string? Digest);

    internal sealed record Attachment(string Path, string Caption, string Digest);

    // Freeze the input before a save spec changes or removes a download.
    internal static Attachment Selected(string path, string caption) =>
        new(path, caption, Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))));

    internal static Review[] ReviewDraft(this OrchidStore store, long orchidId, string[] paths,
        params string[] pendingDigests)
    {
        var review = Operation("ReviewEventPhotos").CreateDelegate<Func<long, string[], string[], object[]>>(store);
        return review(orchidId, paths, pendingDigests).Select(Read).ToArray();

        static Review Read(object item)
        {
            object? Value(string name)
            {
                var property = item.GetType().GetProperty(name);
                Assert.NotNull(property);
                return property.GetValue(item);
            }

            return new Review(Assert.IsType<string>(Value("Path")), Assert.IsType<bool>(Value("Duplicate")),
                (string?)Value("Problem"), (string?)Value("CaptureDate"), (string?)Value("Digest"));
        }
    }

    internal static (long? Id, IReadOnlyList<Orchid> Children) RecordWithPhotos(this OrchidStore store,
        long orchidId, HistoryEntry draft, Attachment[] files, params string[] childNames)
    {
        var save = Operation("SaveEventWithPhotos");
        // PhotoImport is an existing internal record. Pass the original reviewed digest, never re-read the file.
        var type = save.GetParameters()[3].ParameterType.GetElementType();
        Assert.NotNull(type);
        var text = typeof(string);
        var constructor = type.GetConstructor([text, text, text, text]);
        Assert.NotNull(constructor);
        var imports = Array.CreateInstance(type, files.Length);
        for (var index = 0; index < files.Length; index++)
        {
            var file = files[index];
            imports.SetValue(constructor.Invoke([file.Path, null, file.Caption, file.Digest]), index);
        }
        var saved = save.Invoke(store, BindingFlags.DoNotWrapExceptions, null,
            [orchidId, draft, childNames, imports], CultureInfo.InvariantCulture);
        return Assert.IsType<(long?, IReadOnlyList<Orchid>)>(saved);
    }

    private delegate bool ChangeCaptions(long orchidId, long eventId, (long Id, string Key, string Caption)[] changes);

    internal static bool SaveCaptions(this OrchidStore store, long orchidId, long eventId,
        params (long Id, string Key, string Caption)[] changes) =>
        Operation("SaveEventCaptions").CreateDelegate<ChangeCaptions>(store)(orchidId, eventId, changes);

    private static MethodInfo Operation(string name)
    {
        var operation = typeof(OrchidStore).GetMethod(name,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.True(operation is { IsPublic: true } or { IsAssembly: true },
            $"Missing event photo operation OrchidStore.{name}.");
        return operation;
    }
}
