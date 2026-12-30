using System;
using System.Diagnostics;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace DS4Windows;

// The pacer can predate the capture. Its process-scoped map carries a QPC
// window and a bounded sequence of numeric events while capture is active.
internal sealed unsafe class HapticsTimingBridge
{
    private const string MapVariable = "DS4W_HAPTICS_TIMING_MAP";
    private const int Capacity = 1 << 18; // Include heavy native writes and the post-override tail.
    private const int HeaderBytes = 32;
    private static readonly int RowBytes = sizeof(Entry);
    private static readonly int MapBytes = HeaderBytes + Capacity * RowBytes;
    private static readonly Lazy<HapticsTimingBridge> Shared = new(OpenOrCreate);
    private readonly string name;
    private readonly MemoryMappedFile map;
    private readonly MemoryMappedViewAccessor view;
    private readonly SafeMemoryMappedViewHandle handle;
    private readonly byte* memory;
    private const int BeginOffset = 0, EndOffset = 8, CountOffset = 16;

    private HapticsTimingBridge(string name, MemoryMappedFile map)
    {
        this.name = name;
        this.map = map;
        view = map.CreateViewAccessor();
        handle = view.SafeMemoryMappedViewHandle;
        byte* pointer = null;
        handle.AcquirePointer(ref pointer);
        memory = pointer + view.PointerOffset;
        // Owned for the lifetime of this main or pacer process.
    }

    private static HapticsTimingBridge OpenOrCreate()
    {
        try
        {
            string inherited = Environment.GetEnvironmentVariable(MapVariable);
            if (!string.IsNullOrEmpty(inherited))
                return new(inherited, MemoryMappedFile.OpenExisting(inherited));
            string name = "Local\\DS4Windows-HapticsTiming-" + Guid.NewGuid().ToString("N");
            return new(name, MemoryMappedFile.CreateNew(name, MapBytes));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return null; }
    }

    internal static void AttachTo(ProcessStartInfo child)
    {
        if (Shared.Value is { } bridge)
            child.Environment[MapVariable] = bridge.name;
    }

    internal static long Begin(long start, long end)
    {
        if (Shared.Value is not { } bridge) return -1;
        long cursor = Volatile.Read(ref bridge.At(CountOffset));
        Volatile.Write(ref bridge.At(EndOffset), end);
        Volatile.Write(ref bridge.At(BeginOffset), start);
        return cursor;
    }

    internal static void End(long start)
    {
        if (Shared.Value is { } bridge)
            Interlocked.CompareExchange(ref bridge.At(BeginOffset), 0, start);
    }

    internal static long ActiveAt(long timestamp)
    {
        if (Shared.Value is not { } bridge) return 0;
        long start = Volatile.Read(ref bridge.At(BeginOffset));
        return start != 0 && timestamp >= start &&
            timestamp < Volatile.Read(ref bridge.At(EndOffset)) ? start : 0;
    }

    internal static void Record(long window, long timestamp, HapticsTimingTrace.Stage stage,
        long sequence, int a = 0, int b = 0, int c = 0, int d = 0, long related = 0)
    {
        if (window == 0 || Shared.Value is not { } bridge ||
            window != Volatile.Read(ref bridge.At(BeginOffset)) || timestamp < window ||
            timestamp >= Volatile.Read(ref bridge.At(EndOffset))) return;

        long index = Interlocked.Increment(ref bridge.At(CountOffset));
        ref Entry item = ref bridge.GetEntry(index);
        Volatile.Write(ref item.Index, 0);
        item.Window = window;
        item.Timestamp = timestamp;
        item.Sequence = sequence;
        item.Pid = Environment.ProcessId;
        item.Thread = (int)GetCurrentThreadId();
        item.Stage = stage;
        item.A = a;
        item.B = b;
        item.C = c;
        item.D = d;
        item.Related = related;
        Volatile.Write(ref item.Index, index);
    }

    internal static (long Lost, bool Available) Read(long cursor, long begin, long end,
        Action<long, HapticsTimingTrace.Stage, long, int, int, int, int, long, int, int> append)
    {
        if (cursor < 0 || Shared.Value is not { } bridge) return (0, false);
        long tail = Volatile.Read(ref bridge.At(CountOffset));
        long first = Math.Max(cursor + 1, tail - Capacity + 1);
        long lost = Math.Max(first - cursor - 1, 0);
        for (long index = first; index <= tail; index++)
        {
            ref Entry item = ref bridge.GetEntry(index);
            long committed = Volatile.Read(ref item.Index);
            Entry entry = item;
            if (committed != index || Volatile.Read(ref item.Index) != index)
            {
                lost++;
                continue;
            }
            if (entry.Window == begin && entry.Timestamp >= begin && entry.Timestamp <= end)
                append(entry.Timestamp, entry.Stage, entry.Sequence, entry.A, entry.B, entry.C, entry.D,
                    entry.Related, entry.Pid, entry.Thread);
        }
        return (lost, true);
    }

    private ref long At(int offset) => ref *(long*)(memory + offset);
    private ref Entry GetEntry(long index) => ref *(Entry*)(memory + HeaderBytes + (index & (Capacity - 1)) * RowBytes);

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct Entry
    {
        internal long Index, Window, Timestamp, Sequence, Related;
        internal int Pid, Thread, A, B, C, D;
        internal HapticsTimingTrace.Stage Stage;
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();
}
