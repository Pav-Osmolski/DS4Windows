using System;
using System.Threading;

namespace DS4Windows;

// Xbox One canonical feedback timestamps use the Windows performance
// counter, shared by VIIPER and DS4Windows on this PC.
internal sealed class XboxOneFeedbackTiming
{
    private const ulong SlowMicroseconds = 50_000;

    [ThreadStatic]
    internal static XboxOneFeedbackTiming Dispatching;

    private readonly ulong publishedAt;
    private readonly ulong sequence;
    private readonly ulong dispatchedAt;
    private long hidCompletedAt;

    private XboxOneFeedbackTiming(in ControllerFeedbackFrame frame, ulong dispatchedAt)
    {
        publishedAt = frame.TimestampMicroseconds;
        sequence = frame.Sequence;
        this.dispatchedAt = dispatchedAt;
    }

    internal static XboxOneFeedbackTiming Start(ReadOnlySpan<byte> wire) =>
        ViiperLatencyHistogram.Enabled &&
        ControllerFeedbackFrame.TryReadFrom(wire, out var frame) &&
        ControllerFeedbackClock.TryGetTimestampMicroseconds(out ulong now)
            ? new(frame, now) : null;

    internal void RecordAcknowledgement(ulong correlation, bool accepted, bool sent)
    {
        if (!ViiperLatencyHistogram.Enabled ||
            !ControllerFeedbackClock.TryGetTimestampMicroseconds(out ulong now) ||
            (accepted && sent && Elapsed(publishedAt, now) < SlowMicroseconds))
            return;

        long hidAt = Interlocked.Read(ref hidCompletedAt);
        Log($"Xbox One feedback timing: sequence={sequence}, correlation={correlation}, " +
            $"publishedUs={publishedAt}, dispatchedUs={dispatchedAt}, " +
            $"ackWriteEndedUs={now}, accepted={accepted}, ackSent={sent}, " +
            $"hidCompletedUs={(hidAt > 0 ? hidAt.ToString() : "unobserved")}");
    }

    internal void RecordDirectHidWrite(ulong startedAt, bool succeeded)
    {
        if (!ViiperLatencyHistogram.Enabled ||
            !ControllerFeedbackClock.TryGetTimestampMicroseconds(out ulong now))
            return;
        if (succeeded)
            Interlocked.Exchange(ref hidCompletedAt, (long)now);
        if (!succeeded || Elapsed(publishedAt, now) >= SlowMicroseconds)
        {
            Log($"Xbox One feedback HID timing: sequence={sequence}, publishedUs={publishedAt}, " +
                $"dispatchedUs={dispatchedAt}, hidStartedUs={startedAt}, hidWriteEndedUs={now}, success={succeeded}");
        }
    }

    private static void Log(string message) =>
        ThreadPool.UnsafeQueueUserWorkItem(static line => AppLogger.LogToGui(line, false),
            message, preferLocal: false);

    private static ulong Elapsed(ulong start, ulong end) => end >= start ? end - start : 0;
}
