using System;
using System.Diagnostics;
using System.Text.Json;

namespace DS4Windows;

// One policy per external process on a single, live USB/IP output. Times use
// the VIIPER mixed stream's local QPC microseconds, never wall clock time.
internal sealed class PlaybackRestartPolicy
{
    internal const int MinimumCycles = 8;
    internal const long QuietUs = 3_000_000;
    internal const long MaximumHoldUs = 90_000_000;
    private const long MaxPeriodUs = 150_000;
    private const long MaxAgeUs = 250_000;

    private long started;
    private int activeSession;
    internal long LastCycle { get; private set; }
    internal int Cycles { get; private set; }

    internal static long Microseconds(long ticks) =>
        ticks / Stopwatch.Frequency * 1_000_000 +
        ticks % Stopwatch.Frequency * 1_000_000 / Stopwatch.Frequency;

    internal static bool Eligible(bool mixed, bool sidecar, bool gamepadOnly,
        OutContType type, int port, int slot) =>
        mixed && !sidecar && !gamepadOnly && port > 0 &&
        slot is >= 0 and < ControlService.MAX_DS4_CONTROLLER_COUNT &&
        type is OutContType.ViiperDualSense or OutContType.ViiperDualSenseEdge;

    internal void OnState(int session, bool active, long now)
    {
        if (active)
        {
            if (started != 0 || now <= LastCycle || now - LastCycle > MaxPeriodUs)
                Cycles = 0;
            started = now;
            activeSession = session;
            return;
        }
        if (started == 0 || session != activeSession) return;
        if (now > started && now - started <= MaxPeriodUs)
        {
            Cycles = now - LastCycle <= MaxPeriodUs ? Cycles + 1 : 1;
            LastCycle = now;
        }
        else Cycles = 0;
        started = 0;
    }

    internal bool Candidate(long now) => Cycles >= MinimumCycles &&
        now >= LastCycle && now - LastCycle <= MaxAgeUs;

    internal bool Confirmed(JsonElement snapshot, long now, out int streak)
    {
        streak = 0;
        if (!Candidate(now) || snapshot.ValueKind != JsonValueKind.Object ||
            !Number(snapshot, "speakerRestartThreshold", out long threshold) ||
            threshold is < MinimumCycles or > 100 ||
            !Number(snapshot, "speakerRestartStreak", out long count) ||
            count < threshold || count > int.MaxValue ||
            !Number(snapshot, "speakerRestartLastUs", out long last) ||
            last <= 0 || last > now || now - last > MaxAgeUs ||
            Math.Abs(last - LastCycle) > MaxPeriodUs) return false;
        streak = (int)count;
        return true;
    }

    private static bool Number(JsonElement value, string key, out long result)
    {
        result = 0;
        return value.TryGetProperty(key, out var field) &&
            field.ValueKind == JsonValueKind.Number && field.TryGetInt64(out result);
    }

    internal bool ShouldRelease(long since, long now) => now < since ||
        now - since >= MaximumHoldUs || now - LastCycle >= QuietUs;
}
