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

    internal sealed record Target(long EventId, long Id, string Key, string Caption);

    internal static Target[] EventPictures(this OrchidStore store, long orchidId)
    {
        var read = Operation("EventPhotos").CreateDelegate<Func<long, IEnumerable<object>>>(store);
        return read(orchidId).Select(photo => new Target(Property<long>(photo, "EventId"), Property<long>(photo, "Id"),
            Property<string>(photo, "Key"), Property<string>(photo, "Caption"))).ToArray();
    }

    // Keep the actual ReviewedPhoto, including its digest, across changes to the chosen download.
    internal static object ReviewReplacement(this OrchidStore store, long orchidId, long eventId, string path)
    {
        var review = Operation("ReviewPhotos").CreateDelegate<Func<long, long?, string[], bool, object[]>>(store);
        var file = Assert.Single(review(orchidId, eventId, [path], true));
        Assert.Equal(64, Property<string>(file, "Digest").Length);
        return file;
    }

    internal static bool MovePicture(this OrchidStore store, long orchidId, Target photo, long destination) =>
        Assert.IsType<bool>(Correct(store, "MoveEventPhoto", orchidId, photo, destination));

    internal static (bool Saved, bool CleanupPending) ChangePicture(this OrchidStore store, long orchidId,
        Target photo, object? replacement) =>
        Assert.IsType<(bool, bool)>(Correct(store, "ChangeEventPicture", orchidId, photo, replacement));

    private static object? Correct(OrchidStore store, string name, long orchidId, Target photo, object? change)
    {
        var operation = Operation(name);
        // Recreate the EventPhoto selected earlier, never refresh a stale key or caption before saving.
        var type = operation.GetParameters()[1].ParameterType;
        var constructor = type.GetConstructor([typeof(long), typeof(long), typeof(string), typeof(string)]);
        Assert.NotNull(constructor);
        var target = constructor.Invoke([photo.EventId, photo.Id, photo.Key, photo.Caption]);
        return operation.Invoke(store, BindingFlags.DoNotWrapExceptions, null,
            [orchidId, target, change], CultureInfo.InvariantCulture);
    }

    internal static void ChangeActivityRemoval(this OrchidStore store, long eventId, bool restore)
    {
        var entries = restore
            ? Operation("RecentlyRemoved").CreateDelegate<Func<object[]>>(store)()
            : Operation("Activity").CreateDelegate<Func<object[]>>(store)()
                .SelectMany(group => Property<IEnumerable<object>>(group, "Entries"));
        var selected = Assert.Single(entries, item => Property<HistoryEntry>(item, "Event").EventId == eventId);
        var targets = Array.CreateInstance(selected.GetType(), 1);
        targets.SetValue(selected, 0);
        var result = Operation("ChangeRemoval").Invoke(store, BindingFlags.DoNotWrapExceptions, null,
            [targets], CultureInfo.InvariantCulture);
        Assert.True(Assert.IsType<(bool Saved, IReadOnlyList<(long, string)> Children)>(result).Saved);
    }

    private static T Property<T>(object instance, string name)
    {
        var property = instance.GetType().GetProperty(name);
        Assert.NotNull(property);
        return Assert.IsAssignableFrom<T>(property.GetValue(instance));
    }

    private static MethodInfo Operation(string name)
    {
        var operation = typeof(OrchidStore).GetMethod(name,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.True(operation is { IsPublic: true } or { IsAssembly: true },
            $"Missing event photo operation OrchidStore.{name}.");
        return operation;
    }
}
