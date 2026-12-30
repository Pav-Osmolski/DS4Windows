using System;
using System.Diagnostics;

namespace DS4Windows.InputDevices;

// Measure the initial reserve once per physical Bluetooth session. Byte 65 is a noisy level,
// not milliseconds. Only a sustained low baseline before gameplay is useful.
internal sealed class DualSenseStartupReserve
{
    internal enum State { Waiting, Measuring, Filling, Recovered, Limit, Cancelled, Normal }

    private readonly long frequency;
    private readonly int[] histogram = new int[121];
    private long session, started, previous, bucketStart, fillStart, fillEnd;
    private int samples, lowBuckets;

    internal State Status { get; private set; }
    internal int Median { get; private set; } = -1;
    internal int TriggerLevel { get; private set; } = -1;
    internal int FillMilliseconds => fillStart == 0 ? 0 :
        (int)((fillEnd - fillStart) * 1000 / frequency);

    internal DualSenseStartupReserve(long frequency)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(frequency);
        this.frequency = frequency;
    }

    // The producer and helper use the same QPC expiry. If observations or
    // IPC stop, neither side may keep running fast on stale feedback.
    internal static double Rate(double clock, long now, long until) =>
        until > now && now > 0 && until - now <= Stopwatch.Frequency / 5
            ? Math.Min(clock * 1.001, DualSenseV5NativePresentationScheduler.MaximumRateRatio)
            : clock;

    internal long Observe(long now, long loopbackSession, bool eligible, byte level)
    {
        if (Status > State.Filling) return 0;
        if (Status == State.Waiting)
        {
            if (loopbackSession <= 0 || now <= 0) return 0;
            // Once the first loopback frames arrive, a manual selection or
            // active game consumes this opportunity, even if Auto resumes later.
            if (!eligible)
            {
                Status = State.Cancelled;
                return 0;
            }
            session = loopbackSession;
            started = previous = now;
            bucketStart = now + frequency / 2; // Exclude initial silence and the eight-report prime.
            Status = State.Measuring;
            return 0;
        }

        if (!eligible || loopbackSession != session || now <= previous ||
            now - previous > frequency / 8)
        {
            Status = State.Cancelled;
            return 0;
        }
        previous = now;
        if (Status == State.Measuring && now - started >= 5 * frequency)
        {
            Status = State.Normal;
            return 0;
        }
        if (now < bucketStart) return 0;

        if (now - bucketStart >= frequency / 2)
        {
            Median = GetMedian();
            Array.Clear(histogram);
            samples = 0;
            bucketStart = now;
            if (Status == State.Measuring)
            {
                // Two independent half-seconds. Never respond to an isolated
                // zero, a sparse bucket or a dip in an established session.
                lowBuckets = Median is >= 32 and <= 52 ? lowBuckets + 1 : 0;
                if (lowBuckets == 2)
                {
                    TriggerLevel = Median;
                    fillStart = now;
                    Status = State.Filling;
                }
            }
            else if (Median < 0 || Median >= 60)
            {
                fillEnd = Math.Min(now, fillStart + 8 * frequency);
                Status = Median < 0 ? State.Cancelled : State.Recovered;
                return 0;
            }
        }

        if (level > 0 && level < histogram.Length)
        {
            histogram[level]++;
            samples++;
        }
        if (Status == State.Measuring) return 0;

        // At most 8 ms of phase advance, with the usual 15:16 cadence,
        // source resampling and command ordering. Never add a burst.
        fillEnd = Math.Min(now, fillStart + 8 * frequency);
        if (fillEnd == fillStart + 8 * frequency)
        {
            Status = State.Limit;
            return 0;
        }
        return Math.Min(now + frequency / 5, fillStart + 8 * frequency);
    }

    private int GetMedian()
    {
        if (samples < 50) return -1;
        int remaining = samples / 2;
        for (int i = 1; i < histogram.Length; i++)
            if ((remaining -= histogram[i]) < 0) return i;
        return -1;
    }
}
