using System;
using System.Diagnostics;
using System.Threading;

namespace DS4Windows.InputDevices;

// One presenter and one command receiver per helper. No extra polling thread.
// Use the receiver as an independent observer if the presenter stops advancing.
internal sealed class DualSensePacerTiming
{
    internal enum Phase
    {
        Loop = 1, CompletionProbe, StateLock, Select, ReservoirWait, ParentCheck,
        ControlDeadline, RearDeadline, MediaDeadline, WriteCredit, Prepare,
        Submit, FinalizeWrite, Acknowledge
    }

    private long window, entered, deadline, gcTicks;
    private Phase phase;
    private long lastObservation; // command receiver only

    internal void BeginIteration()
    {
        long now = Stopwatch.GetTimestamp();
        long active = HapticsTimingBridge.ActiveAt(now);
        if (active != window)
        {
            window = active;
            Volatile.Write(ref entered, 0);
        }
        if (active != 0) Advance(Phase.Loop, now, 0);
    }

    internal void Mark(Phase next, long due = 0)
    {
        if (window != 0) Advance(next, Stopwatch.GetTimestamp(), due);
    }

    private static int Microseconds(long ticks) =>
        (int)Math.Clamp(ticks * (1_000_000.0 / Stopwatch.Frequency), int.MinValue, int.MaxValue);

    private void Advance(Phase next, long now, long due)
    {
        long previous = entered;
        long paused = GC.GetTotalPauseDuration().Ticks;
        if (previous != 0 && now - previous >= Stopwatch.Frequency / 250)
        {
            HapticsTimingBridge.Record(window, now, HapticsTimingTrace.Stage.PacerSpan, 0,
                (int)phase, Microseconds(now - previous),
                deadline == 0 ? -1 : Microseconds(deadline - previous),
                (int)Math.Clamp((paused - gcTicks) / 10, 0, int.MaxValue), previous);
        }
        phase = next;
        deadline = due;
        gcTicks = paused;
        Volatile.Write(ref entered, now);
    }

    internal void ObserveCommand(DualSenseBluetoothRealtimeWriter writer, int kind)
    {
        long start = Volatile.Read(ref entered);
        if (start == 0) return;
        long now = Stopwatch.GetTimestamp();
        if (now - start < Stopwatch.Frequency / 200 ||
            now - lastObservation < Stopwatch.Frequency / 250) return;
        long active = HapticsTimingBridge.ActiveAt(now);
        if (active == 0 || start < active) return;

        var status = writer.SamplePendingMedia(active);
        long sampled = Stopwatch.GetTimestamp();
        if (Volatile.Read(ref entered) != start) return;
        lastObservation = sampled;
        HapticsTimingBridge.Record(active, sampled, HapticsTimingTrace.Stage.PacerWitness,
            status.Operation, kind, Microseconds(sampled - start), status.Signal, status.Pending, start);
    }
}
