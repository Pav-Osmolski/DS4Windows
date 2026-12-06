using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.Win32.SafeHandles;

namespace DS4Windows;

internal sealed partial class UpdateStorage
{
    private const string WorkerPrefix = "portable-worker-";
    private const string TransactionPrefix = "portable-update-";
    private const string RecoveryPrefix = "portable-recovery-";
    private const string WorkerExe = "DS4Updater.exe";
    private const string WorkerRecord = "request.json";
    private const string RecoveryRecord = "transaction.json";
    private const string UpdateLock = ".portable-update.lock";
    private static readonly StringComparer PortablePaths = StringComparer.OrdinalIgnoreCase;

    private void ScanPortableFolders(string updates, List<StoredFile> files, List<string> warnings)
    {
        bool pendingRecovery = HasUnresolvedPortableTransaction(updates);
        foreach (string folder in Directory.EnumerateDirectories(updates))
        {
            try { files.AddRange(ReadPortableFolder(folder, pendingRecovery)); }
            catch (Exception error) when (IsPortableStorageError(error))
            {
                warnings.Add(folder + ": " + error.Message);
            }
        }
    }

    private static bool HasUnresolvedPortableTransaction(string updates) =>
        Directory.EnumerateFileSystemEntries(updates, TransactionPrefix + "*").Any();

    private StoredFile[] ReadPortableFolder(string folder, bool pendingRecovery)
    {
        string name = Path.GetFileName(folder);
        bool worker = name.StartsWith(WorkerPrefix, StringComparison.Ordinal) &&
            Guid.TryParseExact(name[WorkerPrefix.Length..], "N", out _);
        bool recovery = name.StartsWith(RecoveryPrefix, StringComparison.Ordinal) &&
            name.Length > RecoveryPrefix.Length + 33 &&
            name[RecoveryPrefix.Length + 32] == '-' &&
            Guid.TryParseExact(name.AsSpan(RecoveryPrefix.Length, 32), "N", out _);
        if (!worker && !recovery)
            return [];

        PortableLabContext.ValidateNoReparsePoints(folder);
        string record = Path.Combine(folder, worker ? WorkerRecord : RecoveryRecord);
        PortableLabContext.ValidateNoReparsePoints(record);
        if (!File.Exists(record))
            return [];

        string release;
        using (var stream = File.OpenRead(record))
        {
            if (stream.Length > (worker ? 8192 : 8 * 1024 * 1024))
                return [];
            using var document = JsonDocument.Parse(stream);
            var json = document.RootElement;
            if (worker)
            {
                var request = json.GetProperty("Request");
                if (json.GetProperty("Format").GetInt32() != 1 ||
                    !request.GetProperty("IsWorker").GetBoolean() ||
                    !PortablePaths.Equals(request.GetProperty("TargetDirectory").GetString(), program) ||
                    !PortablePaths.Equals(json.GetProperty("LauncherPath").GetString(), Path.Combine(program, WorkerExe)) ||
                    json.GetProperty("WorkerSha256").GetString() is not { Length: 64 } hash ||
                    !hash.All(Uri.IsHexDigit))
                    return [];
                release = request.GetProperty("ReleaseTag").GetString();
            }
            else
            {
                if (json.GetProperty("format").GetInt32() != 1 ||
                    !PortablePaths.Equals(json.GetProperty("targetRoot").GetString(), program) ||
                    json.GetProperty("state").GetString() is not
                        ("staging" or "prepared" or "committed" or "applying" or "rolled-back" or "recovery-required"))
                    return [];
                // The updater stamps only archives whose live files it verified
                // while holding the transaction lock. The state is historical.
                release = name[(RecoveryPrefix.Length + 33)..];
            }
        }
        if (!Version.TryParse(release, out var version) || version.Build < 0 ||
            version.Revision != -1 || version.ToString(3) != release)
            return [];

        var files = new List<StoredFile>();
        var pending = new Stack<string>();
        pending.Push(folder);
        int remainingEntries = 30_000;
        while (pending.TryPop(out string directory))
        {
            PortableLabContext.ValidateNoReparsePoints(directory);
            foreach (string entry in Directory.EnumerateFileSystemEntries(directory))
            {
                if (--remainingEntries == 0)
                    return [];
                var attributes = File.GetAttributes(entry);
                if ((attributes & FileAttributes.ReparsePoint) != 0)
                    return [];
                bool isDirectory = (attributes & FileAttributes.Directory) != 0;
                if (PortablePaths.Equals(directory, folder))
                {
                    string leaf = Path.GetFileName(entry);
                    bool recognized = worker
                        ? !isDirectory && leaf is WorkerRecord or WorkerExe or "package.zip"
                        : isDirectory ? leaf is "stage" or "backup"
                            : leaf == RecoveryRecord || IsTemporaryJournal(leaf);
                    if (!recognized)
                        return [];
                }
                if (isDirectory)
                    pending.Push(entry);
                else
                {
                    var info = new FileInfo(entry);
                    files.Add(new(entry, "DS4Windows", release, Normalize(version), "",
                        info.Length, info.LastWriteTimeUtc.Ticks, folder, worker && pendingRecovery));
                }
            }
        }
        return files.ToArray();
    }

    private static bool IsTemporaryJournal(string name) =>
        name.Length == 48 && name.StartsWith("transaction-", StringComparison.Ordinal) &&
        name.EndsWith(".new", StringComparison.Ordinal) && Guid.TryParseExact(name.AsSpan(12, 32), "N", out _);

    private static Result CleanPortableFolder(string folder, StoredFile[] files)
    {
        bool worker = Path.GetFileName(folder).StartsWith(WorkerPrefix, StringComparison.Ordinal);
        string record = Path.Combine(folder, worker ? WorkerRecord : RecoveryRecord);
        int deleted = 0;
        long bytes = 0;
        var pins = new List<(StoredFile File, SafeFileHandle Handle)>();
        try
        {
            PortableLabContext.ValidateNoReparsePoints(folder);
            string updates = Path.GetDirectoryName(folder);
            string lockPath = Path.Combine(updates, UpdateLock);
            PortableLabContext.ValidateNoReparsePoints(lockPath);
            using var transactionLock = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            if (transactionLock.Length != 0 || worker && HasUnresolvedPortableTransaction(updates))
                return new(0, 0, files.Length);

            IEnumerable<StoredFile> ordered = files.OrderBy(file =>
                worker && Path.GetFileName(file.Path) == WorkerExe ? 0 : PortablePaths.Equals(file.Path, record) ? 2 : 1);
            foreach (var file in ordered)
            {
                PortableLabContext.ValidateNoReparsePoints(file.Path);
                var handle = VerifiedFileDeletion.OpenExclusive(file.Path);
                pins.Add((file, handle));
                if (!MatchesStoredFile(handle, file))
                    return new(0, 0, files.Length);
            }
            foreach (var (file, handle) in pins)
            {
                // Windows refuses to mark a running worker executable for
                // deletion. Keep the request and package intact in that case.
                if (!VerifiedFileDeletion.MarkForDeletion(handle))
                    return new(deleted, bytes, files.Length - deleted);
                deleted++;
                bytes += file.Bytes;
                handle.Dispose();
            }
            PruneEmptyPortableDirectories(folder, worker);
        }
        catch (Exception error) when (IsPortableStorageError(error)) { }
        finally
        {
            foreach (var (_, handle) in pins)
                handle.Dispose();
        }
        return new(deleted, bytes, files.Length - deleted);
    }

    private static void PruneEmptyPortableDirectories(string folder, bool worker)
    {
        var directories = new List<string> { folder };
        if (!worker)
        {
            foreach (string name in new[] { "stage", "backup" })
            {
                string path = Path.Combine(folder, name);
                if (Directory.Exists(path))
                    directories.Add(path);
            }
            for (int index = 1; index < directories.Count; index++)
            {
                PortableLabContext.ValidateNoReparsePoints(directories[index]);
                directories.AddRange(Directory.EnumerateDirectories(directories[index]));
            }
        }
        foreach (string path in directories.AsEnumerable().Reverse())
        {
            PortableLabContext.ValidateNoReparsePoints(path);
            if (!Directory.EnumerateFileSystemEntries(path).Any())
                Directory.Delete(path);
        }
    }

    private static bool MatchesStoredFile(SafeFileHandle handle, StoredFile file) =>
        VerifiedFileDeletion.TryGetInfo(handle, out long size, out long written) &&
        size == file.Bytes && DateTime.FromFileTimeUtc(written).Ticks == file.LastWriteTicks;

    private static bool IsPortableStorageError(Exception error) =>
        error is IOException or UnauthorizedAccessException or InvalidDataException or JsonException or InvalidOperationException or
            KeyNotFoundException or FormatException;
}
