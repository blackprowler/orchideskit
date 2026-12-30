using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Orchideskit;

// A competing SQLite writer can finish at either point during recovery preflight.
internal readonly record struct JournalCheck(Action? BeforeLookup, Action? Opened, bool AllowDisappearance = false);

internal static class CollectionFiles
{
    // Reserve the entire sibling tree, including staging, even for a different database.
    internal static string External(string path, bool directory = false)
    {
        var segments = path.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar).Split(Path.DirectorySeparatorChar);
        if (segments.Contains(".."))
            throw new IOException("Choose a file without parent directory references.");

        var full = Path.GetFullPath(path);
        CheckPath(full, directory, external: true);
        return full;
    }

    internal static bool SamePath(string first, string second) =>
        first.Equals(second, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    internal static bool HasJournal(string path) =>
        File.Exists(path + "-wal") || File.Exists(path + "-shm") || File.Exists(path + "-journal");

    internal static void CheckDatabaseFiles(string path, JournalCheck journal = default)
    {
        RequireFile(path);
        CheckPath(path + "-wal");
        CheckPath(path + "-shm");
        CheckComponents(path + "-journal", directory: false, external: false, required: false, journal);
    }

    internal static void CheckBackupDestination(string database, string path, string temporary)
    {
        // Looking up the unique staging file also catches aliases of the live directory.
        var resolved = File.ResolveLinkTarget(database, returnFinalTarget: true)?.FullName ?? database;
        if (IsLiveFile(database) || IsLiveFile(resolved) || HasJournal(path) ||
            File.Exists(path + "-lock") || Directory.Exists(path + ".files"))
            throw new IOException("Choose a destination separate from an active collection.");

        bool IsLiveFile(string source)
        {
            var name = Path.GetFileName(source);
            var target = Path.GetFileName(path);
            return (target.Equals(name, StringComparison.OrdinalIgnoreCase) ||
                    target.StartsWith(name + "-", StringComparison.OrdinalIgnoreCase)) &&
                File.Exists(Path.Combine(Path.GetDirectoryName(source)!, Path.GetFileName(temporary)));
        }
    }

    internal static void CheckPath(string path, bool directory = false, bool external = false) =>
        CheckComponents(path, directory, external, required: false);

    internal static void RequireFile(string path) =>
        CheckComponents(path, directory: false, external: false, required: true);

    private static void CheckComponents(string path, bool directory, bool external, bool required,
        JournalCheck journal = default)
    {
        for (string? part = path; part is not null; part = Path.GetDirectoryName(part))
        {
            var name = Path.GetFileName(part);
            if (external && name.EndsWith(".files", StringComparison.OrdinalIgnoreCase))
                throw new IOException("Choose a file outside the collection’s managed folders.");
            if (OperatingSystem.IsWindows() && (name.EndsWith('.') || name.EndsWith(' ') || name.Contains(':', StringComparison.Ordinal)))
                throw new IOException("Choose a regular file path.");
            CheckComponent(part, directory || part != path, required, journal);
        }
    }

    private static void CheckComponent(string path, bool directory, bool required, JournalCheck journal)
    {
        FileAttributes attributes;
        try
        {
            attributes = File.GetAttributes(path);
        }
        catch (Exception error) when (!required && error is FileNotFoundException or DirectoryNotFoundException)
        {
            // New files and their parents may not exist yet. Still check every ancestor.
            return;
        }
        if ((attributes & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Choose a path without links or redirected folders.");
        if (directory != ((attributes & FileAttributes.Directory) != 0))
            throw new IOException("Check the file and folder names and try again.");
        if (!directory)
        {
            journal.BeforeLookup?.Invoke();
            RequireIndependentFile(path, journal);
        }
    }

    private static void RequireIndependentFile(string path, JournalCheck journal)
    {
        try
        {
            if (OperatingSystem.IsLinux() && IsSafeLinuxFile(path, journal.AllowDisappearance))
                return;
            if (OperatingSystem.IsWindows() && IsSafeWindowsFile(path, journal))
                return;
        }
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException or
            IOException or UnauthorizedAccessException or NotSupportedException)
        {
            throw new FileLinkException(path, error);
        }
        throw new FileLinkException(path);
    }

    private static bool ConfirmJournalMissing(string path)
    {
        try
        {
            _ = File.GetAttributes(path);
            return false;
        }
        catch (FileNotFoundException)
        {
            return true;
        }
    }

    // Closing a separate handle to a live SQLite database can drop the process's POSIX locks.
    private static bool IsSafeLinuxFile(string path, bool allowDisappearance)
    {
        const int atCurrentDirectory = -100, atSymlinkNoFollow = 0x100;
        const uint statxType = 1, statxLinkCount = 4, required = statxType | statxLinkCount;
        const int fileType = 0xf000, regularFile = 0x8000;
        const int noEntry = 2; // ENOENT
        if (Statx(atCurrentDirectory, path, atSymlinkNoFollow, required, out var info) != 0)
            return allowDisappearance && Marshal.GetLastPInvokeError() == noEntry && ConfirmJournalMissing(path);
        return (info.Mask & required) == required && (info.Mode & fileType) == regularFile && info.Links == 1;
    }

    // linux/stat.h, struct statx. Reserve the entire native result, including unused fields.
    [StructLayout(LayoutKind.Explicit, Size = 256)]
    private readonly struct LinuxFileInfo
    {
        [FieldOffset(0)] internal readonly uint Mask;
        [FieldOffset(16)] internal readonly uint Links;
        [FieldOffset(28)] internal readonly ushort Mode;
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    [DllImport("libc.so.6", EntryPoint = "statx", ExactSpelling = true, SetLastError = true,
        BestFitMapping = false, ThrowOnUnmappableChar = true)]
    private static extern int Statx(int directory, [MarshalAs(UnmanagedType.LPUTF8Str)] string path,
        int flags, uint mask, out LinuxFileInfo info);

    private static SafeFileHandle? OpenForLinkCheck(string path, bool allowDisappearance)
    {
        try
        {
            return File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        }
        catch (FileNotFoundException) when (allowDisappearance)
        {
            return null;
        }
    }

    private static bool IsSafeWindowsFile(string path, JournalCheck journal)
    {
        uint links;
        using (var handle = OpenForLinkCheck(path, journal.AllowDisappearance))
        {
            if (handle is null)
                return ConfirmJournalMissing(path);
            journal.Opened?.Invoke();
            const FileAttributes special = FileAttributes.Directory | FileAttributes.Device | FileAttributes.ReparsePoint;
            if (GetFileInformationByHandle(handle, out var info) == 0 || (info.Attributes & special) != 0)
                return false;
            links = info.Links;
        }
        // SQLite's deletion may be pending until this handle closes.
        return links == 1 || (links == 0 && journal.AllowDisappearance && ConfirmJournalMissing(path));
    }

    // fileapi.h, BY_HANDLE_FILE_INFORMATION.
    [StructLayout(LayoutKind.Explicit, Size = 52)]
    private readonly struct WindowsFileInfo
    {
        [FieldOffset(0)] internal readonly FileAttributes Attributes;
        [FieldOffset(40)] internal readonly uint Links;
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern int GetFileInformationByHandle(SafeFileHandle handle, out WindowsFileInfo info);

    internal static void WriteNew(string path, ReadOnlySpan<byte> content)
    {
        CheckPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (output)
            {
                output.Write(content);
                output.Flush(flushToDisk: true);
            }
        }
        catch
        {
            TryDelete(path);
            throw;
        }
    }

    internal static void Publish(string temporary, string destination, bool overwrite = false)
    {
        RequireFile(temporary);
        CheckPath(destination);
        File.Move(temporary, destination, overwrite);
    }

    internal static void Delete(string path)
    {
        CheckPath(path);
        File.Delete(path);
    }

    internal static void TryDelete(string path)
    {
        try
        {
            Delete(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // A cleanup error must not mask a failed save or undo a successful one.
        }
    }

    internal static byte[] Read(string path, int maximum) =>
        ReadIfValidLength(path, maximum) ?? throw new IOException("The file is empty or too large.");

    internal static byte[]? ReadIfValidLength(string path, int maximum)
    {
        RequireFile(path);
        using var input = File.OpenRead(path);
        var length = input.Length;
        if (length <= 0 || length > maximum)
            return null;
        var bytes = new byte[(int)length];
        input.ReadExactly(bytes);
        return bytes;
    }
}

internal sealed class FileLinkException(string path, Exception? cause = null)
    : IOException($"Couldn’t rule out hard links for “{Path.GetFileName(path)}”. Use an independent file and try again.", cause)
{
    internal static string? Guidance(Exception error) => error is FileLinkException ? error.Message : null;
}
