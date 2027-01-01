using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;

namespace DS4Windows;

// Admission, ownership changes and retirement are serialized per input slot.
// Never hold this lock while waiting for a report, a timer or another action.
internal sealed class MacroPlaybackSlot
{
    internal readonly object Gate = new();
    private readonly Dictionary<string, Task> queues = new();
    private readonly Dictionary<SpecialAction, int> active = new();
    private readonly int[] mappedOwners = new int[26];
    private readonly int[] timedOwners = new int[26];
    private int retainedMask, timedMask;
    private int generation;
    private long lastLog;
    private int ignored, overlaps, completed, timeouts;

    internal Task Schedule(SpecialAction action, Action<MacroTiming> execute, Action repeat,
        int device, bool verbose)
    {
        lock (Gate)
        {
            int epoch = generation;
            bool serial = action?.synchronized == true;
            if (action != null)
            {
                active.TryGetValue(action, out int count);
                if (count != 0 && action.ignoreWhileRunning && !serial)
                {
                    if (verbose) ignored++;
                    return Task.CompletedTask;
                }

                if (verbose && count != 0 && !serial) overlaps++;
                active[action] = count + 1;
            }

            long submitted = Stopwatch.GetTimestamp();
            string queue = serial ? action.controls ?? string.Empty : null;
            Task scheduled = null;
            void Run()
            {
                lock (Gate)
                    if (epoch != generation) return;

                MacroTiming timing = verbose ? new MacroTiming(submitted) : null;
                try { execute(timing); }
                finally
                {
                    string log = null;
                    lock (Gate)
                    {
                        if (epoch == generation)
                        {
                            if (serial && queues[queue] == scheduled) queues.Remove(queue);
                            if (action != null && --active[action] == 0) active.Remove(action);
                            repeat?.Invoke();
                            if (timing != null) log = Summarize(device, timing);
                        }
                    }
                    if (log != null) AppLogger.LogToGui(log, false);
                }
            }

            if (!serial) return Task.Run(Run);
            scheduled = queues.TryGetValue(queue, out Task previous)
                ? previous.ContinueWith(_ => Run(), TaskScheduler.Default)
                : Task.Run(Run);
            queues[queue] = scheduled;
            return scheduled;
        }
    }

    // One record at most per second per slot. Totals include short repeats
    // between samples. No action names, key codes or input sequences.
    private string Summarize(int device, MacroTiming sample)
    {
        completed++;
        timeouts += sample.Timeouts;
        if (lastLog != 0 && Stopwatch.GetElapsedTime(lastLog).TotalSeconds < 1) return null;
        lastLog = Stopwatch.GetTimestamp();
        string result = $"Macro timing (controller {device + 1}): {sample} " +
            $"completed={completed} overlaps={overlaps} ignored={ignored} reportTimeouts={timeouts}";
        completed = overlaps = ignored = timeouts = 0;
        return result;
    }

    // The caller owns Gate. A release follows the same path as its press,
    // even when a virtual device has since been detached or replaced.
    internal MacroControllerReportProgress Button(int device, int button, bool down,
        bool independent, ref int runMask, bool[] mapped, MacroControllerReportProgress progress)
    {
        int bit = 1 << button;
        if (down && independent && (retainedMask & bit) == 0)
        {
            int mask = timedMask | bit;
            MacroControllerReportProgress pending = null;
            if (timedOwners[button] != 0 || MacroButtonOutput.TrySetMask(device, mask, out pending))
            {
                timedOwners[button]++;
                timedMask = mask;
                runMask |= bit;
                return pending;
            }
        }
        else if (!down && (runMask & bit) != 0)
        {
            runMask &= ~bit;
            if (--timedOwners[button] != 0) return null;
            timedMask &= ~bit;
            MacroButtonOutput.TrySetMask(device, timedMask, out var pending);
            return pending;
        }

        if (down && (retainedMask & bit) != 0)
            retainedMask &= ~bit; // Transfer an intentionally retained hold.
        else
            mappedOwners[button] += down ? 1 : -1;

        mapped[button] = mappedOwners[button] > 0;
        progress.Request();
        return progress;
    }

    internal void Retain(int button)
    {
        int bit = 1 << button;
        if ((retainedMask & bit) != 0) mappedOwners[button]--;
        retainedMask |= bit;
    }

    internal void Retire(int device)
    {
        generation++;
        queues.Clear();
        active.Clear();
        Array.Clear(mappedOwners);
        Array.Clear(timedOwners);
        retainedMask = timedMask = 0;
        lastLog = completed = overlaps = ignored = timeouts = 0;
        MacroButtonOutput.Reset(device);
    }
}

internal sealed class MacroTiming(long submitted)
{
    private readonly long started = Stopwatch.GetTimestamp();
    internal long RequestedMs;
    internal int TimedSteps, MappedSteps, Timeouts;
    internal double ReportWaitMs;

    public override string ToString() => FormattableString.Invariant(
        $"requestedWaitMs={RequestedMs} elapsedMs={Stopwatch.GetElapsedTime(started).TotalMilliseconds:F2} queueMs={Stopwatch.GetElapsedTime(submitted, started).TotalMilliseconds:F2} reportWaitMs={ReportWaitMs:F2} independentSteps={TimedSteps} mappedSteps={MappedSteps}");
}
