using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace DS4Windows;

internal enum BluetoothPadOpenState
{
    Unknown,
    NotObserved,
    Open
}

/// <summary>
/// One foreground diagnostic on a worker thread. A fresh HidHide access check
/// cannot tell us whether the game already had this particular HID collection
/// open. A match establishes access only. It cannot establish use or causation.
/// </summary>
internal static class BluetoothPadOpenProbe
{
    private const string BluetoothHid = @"HID\{00001124-0000-1000-8000-00805f9b34fb}_";
    private const uint ProcessQueryInformation = 0x400, ProcessDuplicateHandle = 0x40;
    private const int ProcessHandleInformation = 51;
    private const int ObjectNameInformation = 1, ObjectTypeInformation = 2;
    private const int MaxSnapshotBytes = 1024 * 1024;

    internal static BluetoothPadOpenState Observe(int foregroundProcessId, string physicalHidInstanceId, long started) =>
        Inspect(foregroundProcessId, physicalHidInstanceId, started, requireForeground: true);

    // Clicking the banner brings DS4Windows to the foreground. Only recheck
    // the previously observed game lifetime, never the newly focused app.
    internal static BluetoothPadOpenState Recheck(BluetoothPlaybackCheck.Evidence game) =>
        game is { State: BluetoothPadOpenState.Open, ProcessStart: > 0, Retained: true }
            ? Inspect(game.Pid, game.HidId, game.ProcessStart, requireForeground: false)
            : BluetoothPadOpenState.Unknown;

    internal static bool SameProcess(SafeProcessHandle process, long started) =>
        started > 0 && GetProcessTimes(process, out long created, out _, out _, out _) &&
        created == started && GetExitCodeProcess(process, out uint status) && status == 259; // STILL_ACTIVE

    private static BluetoothPadOpenState Inspect(int pid, string physicalHidInstanceId, long expectedStart,
        bool requireForeground)
    {
        if (!IsBluetoothCollection(physicalHidInstanceId) || pid <= 0 ||
            pid == Environment.ProcessId || expectedStart <= 0 || !OperatingSystem.IsWindows())
            return BluetoothPadOpenState.Unknown;

        try
        {
            if ((requireForeground && !IsForeground(pid)) ||
                ResolveDeviceName(physicalHidInstanceId) is not string name)
                return BluetoothPadOpenState.Unknown;

            // No debug privilege, process memory access or system-wide handle table.
            using var process = OpenProcess(ProcessQueryInformation | ProcessDuplicateHandle, false, pid);
            bool Current() => SameProcess(process, expectedStart) && (!requireForeground || IsForeground(pid));
            if (process.IsInvalid || !Current())
                return BluetoothPadOpenState.Unknown;

            var result = ObserveHandles(process, name);
            return Current() &&
                name.Equals(ResolveDeviceName(physicalHidInstanceId), StringComparison.OrdinalIgnoreCase)
                ? result : BluetoothPadOpenState.Unknown;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException
            or PlatformNotSupportedException or UnauthorizedAccessException)
        {
            return BluetoothPadOpenState.Unknown;
        }
    }

    internal static bool IsBluetoothCollection(string id)
    {
        if (string.IsNullOrEmpty(id) || id.Length >= 200 || id.Contains('\0') ||
            !id.StartsWith(BluetoothHid, StringComparison.OrdinalIgnoreCase))
            return false;
        int separator = id.IndexOf('\\', BluetoothHid.Length);
        return separator > BluetoothHid.Length && separator < id.Length - 1 &&
            id.IndexOf('\\', separator + 1) < 0;
    }

    private static bool IsForeground(int pid) =>
        GetWindowThreadProcessId(GetForegroundWindow(), out uint current) != 0 && current == pid;

    private static string ResolveDeviceName(string instanceId)
    {
        // Only a present device. Its PDO name changes when Windows re-enumerates it.
        const uint physicalDeviceObjectName = 0x0f, regSz = 1;
        char[] buffer = new char[256];
        uint bytes = (uint)buffer.Length * sizeof(char);
        if (CM_Locate_DevNodeW(out uint node, instanceId, 0) != 0 ||
            CM_Get_DevNode_Registry_PropertyW(node, physicalDeviceObjectName, out uint type,
                buffer, ref bytes, 0) != 0 || type != regSz || (bytes & 1) != 0 ||
            bytes < 4 || bytes > buffer.Length * sizeof(char))
            return null;
        int length = (int)bytes / sizeof(char) - 1;
        if (buffer[length] != '\0' || buffer.AsSpan(0, length).Contains('\0'))
            return null;
        var name = new string(buffer, 0, length);
        return name.StartsWith(@"\Device\", StringComparison.OrdinalIgnoreCase) ? name : null;
    }

    // Match the ordinary generic read, write and read/write opens used by HID
    // clients. Other access masks are outside the observation, so NotObserved
    // must never be used as proof of exclusive access.
    internal static bool IsCandidate(uint access) => access is 0x120089 or 0x120116 or 0x12019f;

    internal static unsafe BluetoothPadOpenState ObserveHandles(SafeProcessHandle process, string name)
    {
        if (process == null || process.IsClosed || process.IsInvalid || string.IsNullOrEmpty(name))
            return BluetoothPadOpenState.Unknown;
        // A bounded, per-process metadata snapshot. Reject unavailable or
        // incompatible native layouts rather than inferring that no pad is open.
        long start = Stopwatch.GetTimestamp();
        var snapshot = new byte[MaxSnapshotBytes];
        if (NtQueryInformationProcess(process, ProcessHandleInformation, snapshot,
                snapshot.Length, out int bytes) < 0 || bytes < 2 * IntPtr.Size || bytes > snapshot.Length)
            return BluetoothPadOpenState.Unknown;
        nuint count = MemoryMarshal.Read<nuint>(snapshot);
        var entries = MemoryMarshal.Cast<byte, HandleEntry>(
            snapshot.AsSpan(2 * IntPtr.Size, bytes - 2 * IntPtr.Size));
        if (count != (nuint)entries.Length || count == 0 ||
            bytes != 2 * IntPtr.Size + entries.Length * sizeof(HandleEntry))
            return BluetoothPadOpenState.Unknown;

        bool incomplete = false;
        int candidates = 0;
        foreach (ref readonly var entry in entries)
        {
            if (!IsCandidate(entry.GrantedAccess))
                continue;
            if (++candidates > 1024 || Stopwatch.GetElapsedTime(start).TotalMilliseconds > 200)
                return BluetoothPadOpenState.Unknown;
            // Only the local zero-access reference is closed. Never read, write,
            // query device data or issue control requests on a game's handle.
            if (!DuplicateHandle(process, entry.Handle, GetCurrentProcess(), out var metadata,
                    0, false, 0))
            {
                incomplete = true;
                continue;
            }
            using (metadata)
            {
                if (!Matches(metadata, ObjectTypeInformation, "File", ref incomplete))
                    continue;
                const uint fileTypeUnknown = 0, fileTypeChar = 2;
                uint type = GetFileType(metadata);
                if (type == fileTypeUnknown && Marshal.GetLastPInvokeError() != 0)
                {
                    incomplete = true;
                    continue;
                }
                // Never query names of pipes or disk files. Compare in place,
                // without retaining names or exposing unrelated metadata.
                if ((type == fileTypeChar || type == fileTypeUnknown) &&
                    Matches(metadata, ObjectNameInformation, name, ref incomplete))
                    return BluetoothPadOpenState.Open;
            }
        }
        return incomplete ? BluetoothPadOpenState.Unknown : BluetoothPadOpenState.NotObserved;
    }

    private static unsafe bool Matches(SafeFileHandle handle, int information, string expected, ref bool incomplete)
    {
        const int capacity = 1024;
        byte* buffer = stackalloc byte[capacity];
        if (NtQueryObject(handle, information, (nint)buffer, capacity, out int bytes) < 0 ||
            bytes < sizeof(UnicodeString) || bytes > capacity)
        {
            incomplete = true;
            return false;
        }
        var value = *(UnicodeString*)buffer;
        if (value.Length == 0)
            return false;
        if ((value.Length & 1) != 0 || value.Length > value.MaximumLength ||
            value.Buffer < (nint)(buffer + sizeof(UnicodeString)) ||
            value.Buffer > (nint)(buffer + bytes - value.Length))
        {
            incomplete = true;
            return false;
        }
        var actual = new ReadOnlySpan<char>((void*)value.Buffer, value.Length / sizeof(char));
        return actual.Equals(expected.AsSpan(), StringComparison.OrdinalIgnoreCase);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct HandleEntry
    {
        public nint Handle;
        public nuint HandleCount, PointerCount;
        public uint GrantedAccess, ObjectTypeIndex, Attributes, Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct UnicodeString
    {
        public ushort Length, MaximumLength;
        public nint Buffer;
    }

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out uint processId);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int CM_Locate_DevNodeW(out uint node, string id, uint flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int CM_Get_DevNode_Registry_PropertyW(uint node, uint property, out uint type,
        [Out] char[] data, ref uint size, uint flags);
    [DllImport("kernel32.dll")]
    private static extern SafeProcessHandle OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll")]
    private static extern bool GetProcessTimes(SafeProcessHandle process, out long creation, out long exit,
        out long kernel, out long user);
    [DllImport("kernel32.dll")]
    private static extern bool GetExitCodeProcess(SafeProcessHandle process, out uint exitCode);
    [DllImport("kernel32.dll")]
    private static extern nint GetCurrentProcess();
    [DllImport("kernel32.dll")]
    private static extern bool DuplicateHandle(SafeProcessHandle process, nint handle, nint target,
        out SafeFileHandle metadata, uint access, bool inherit, uint options);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint GetFileType(SafeFileHandle handle);
    [DllImport("ntdll.dll")]
    private static extern int NtQueryInformationProcess(SafeProcessHandle process, int information,
        [Out] byte[] buffer, int length, out int returned);
    [DllImport("ntdll.dll")]
    private static extern int NtQueryObject(SafeFileHandle handle, int information,
        nint buffer, int length, out int returned);
}
