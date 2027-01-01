using System;
using System.Diagnostics;
using System.Threading;

namespace DS4Windows;

internal sealed class MacroControllerReportProgress
{
    private readonly object gate = new();
    private int requested;
    private int mapped;
    private int published;

    internal bool HasPending => Volatile.Read(ref requested) != Volatile.Read(ref published);

    internal void Request() => Interlocked.Increment(ref requested);

    internal void Capture() => mapped = Volatile.Read(ref requested);

    internal Publication GetMappedPublication() =>
        unchecked(mapped - Volatile.Read(ref published)) > 0 ? new(this, mapped) : default;

    internal void Publish() => GetMappedPublication().Complete();

    private void Complete(int revision)
    {
        lock (gate)
        {
            if (unchecked(revision - published) <= 0) return;

            Volatile.Write(ref published, revision);
            Monitor.PulseAll(gate);
        }
    }

    internal readonly record struct Publication(MacroControllerReportProgress Progress, int Revision)
    {
        internal void Complete() => Progress?.Complete(Revision);
    }

    internal bool WaitForReport()
    {
        int revision = Volatile.Read(ref requested);
        if (unchecked(Volatile.Read(ref published) - revision) >= 0) return true;
        // A disconnected, paused or busy output must not strand a macro worker.
        long start = Stopwatch.GetTimestamp();
        lock (gate)
        {
            while (unchecked(published - revision) < 0)
            {
                int remaining = 50 - (int)Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                if (remaining <= 0) return false;
                Monitor.Wait(gate, remaining);
            }
            return true;
        }
    }
}
