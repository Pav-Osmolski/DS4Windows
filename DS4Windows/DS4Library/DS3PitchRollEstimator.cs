using System;

namespace DS4Windows;

internal sealed class DS3PitchRollEstimator
{
    private const int WindowSize = 4;
    // A DS3 accelerometer count is about half a degree at level. Differencing
    // repeated SXS reads a millisecond apart turns each step into a spike.
    private const ulong MinSampleIntervalUs = 4_000;
    internal const int DefaultSmoothingMs = 100;
    internal const int MaxSmoothingMs = 250;
    internal const int FastWindowMs = 16;
    private const int FastWindowUs = FastWindowMs * 1000;
    private const ulong MaxSampleGapUs = 50_000;
    private const double MaxRotationDegreesPerSecond = 360;

    private readonly Sample[] samples = new Sample[WindowSize];
    // At most one entry every 4 ms. Keep the partial interval at the far edge.
    private readonly Interval[] history = new Interval[MaxSmoothingMs * 1000 / (int)MinSampleIntervalUs + 1];
    private int next, count, head, used;
    private ulong lastTimestamp;
    private long profileRevision;
    private int smoothingMs;
    private bool adaptive;
    private double restingGravity, previousGravity;
    private (int Pitch, int Roll) rate;

    internal void Reset()
    {
        next = count = head = used = 0;
        rate = default;
    }

    internal (int Pitch, int Roll) Update(int x, int y, int z, ulong timestamp, long revision,
        int smoothing = DefaultSmoothingMs, bool adapt = true)
    {
        smoothing = Math.Clamp(smoothing, 0, MaxSmoothingMs);
        if (count != 0 && (revision != profileRevision || timestamp <= lastTimestamp ||
            timestamp - lastTimestamp > MaxSampleGapUs || smoothing != smoothingMs || adapt != adaptive))
            Reset();

        // A DS3 can have a different resting magnitude depending on calibration
        // and orientation. Follow slow changes, never learn an abrupt shove.
        double gravity = Math.Sqrt((double)x * x + (double)y * y + (double)z * z) / SixAxis.ACC_RES_PER_G;
        if (gravity < 0.7 || gravity > 1.3 || (count != 0 &&
            (Math.Abs(gravity - previousGravity) > 0.14 || Math.Abs(gravity - restingGravity) > 0.22)))
        {
            Reset();
            return default;
        }

        if (count == 0)
            restingGravity = gravity;
        else
            restingGravity += (gravity - restingGravity) * ((timestamp - lastTimestamp) / 1_000_000.0);
        previousGravity = gravity;
        profileRevision = revision;
        smoothingMs = smoothing;
        adaptive = adapt;
        lastTimestamp = timestamp;
        if (count != 0 && timestamp - samples[(next + WindowSize - 1) % WindowSize].Time < MinSampleIntervalUs)
            return rate;

        samples[next] = new Sample(x, y, z, timestamp);
        next = (next + 1) % WindowSize;
        count = Math.Min(count + 1, WindowSize);
        if (count < WindowSize)
            return default;

        Sample first = samples[next];
        Sample second = samples[(next + 1) % WindowSize];
        Sample third = samples[(next + 2) % WindowSize];
        Sample fourth = samples[(next + 3) % WindowSize];
        double elapsedSeconds =
            ((third.Time - first.Time) + (fourth.Time - second.Time)) / 2_000_000.0;

        // The rotation between the two averaged gravity vectors provides only the
        // components observable from gravity. Measured yaw is supplied separately.
        double oldX = first.X + second.X, oldY = first.Y + second.Y, oldZ = first.Z + second.Z;
        double newX = third.X + fourth.X, newY = third.Y + fourth.Y, newZ = third.Z + fourth.Z;
        double crossX = oldY * newZ - oldZ * newY;
        double crossY = oldZ * newX - oldX * newZ;
        double crossZ = oldX * newY - oldY * newX;
        double crossLength = Math.Sqrt(crossX * crossX + crossY * crossY + crossZ * crossZ);
        double dot = oldX * newX + oldY * newY + oldZ * newZ;
        double degreesPerSecond = Math.Atan2(crossLength, dot) * (180 / Math.PI) / elapsedSeconds;

        if (degreesPerSecond > MaxRotationDegreesPerSecond)
        {
            Reset();
            return default;
        }

        double scale = crossLength == 0 ? 0 : -degreesPerSecond * SixAxis.GYRO_RES_IN_DEG_SEC / crossLength;
        double pitch = crossX * scale, roll = crossZ * scale;
        if (smoothingMs == 0) return rate = Rounded(pitch, roll);

        int windowUs = smoothingMs * 1000;
        double fast = 0;
        if (adaptive && windowUs > FastWindowUs)
        {
            // A one-count change over a few milliseconds can look like a
            // fast flick. Measure net rotation over 24 ms to reject jitter.
            const int speedWindowUs = 24_000;
            int span = Math.Min((int)(fourth.Time - third.Time), speedWindowUs);
            double netPitch = pitch * span, netRoll = roll * span;
            for (int i = 1; i <= used && span < speedWindowUs; i++)
            {
                ref readonly var previous = ref history[(head + history.Length - i) % history.Length];
                int part = Math.Min(previous.DurationUs, speedWindowUs - span);
                netPitch += previous.Pitch * part;
                netRoll += previous.Roll * part;
                span += part;
            }
            double speed = Math.Sqrt(netPitch * netPitch + netRoll * netRoll) /
                (span * SixAxis.GYRO_RES_IN_DEG_SEC);
            fast = Math.Clamp((speed - 55) / 60, 0, 1);
        }

        history[head] = new Interval((int)(fourth.Time - third.Time), pitch, roll, fast);
        head = (head + 1) % history.Length;
        used = Math.Min(used + 1, history.Length);
        return rate = Smooth(windowUs);
    }

    private (int Pitch, int Roll) Smooth(int windowUs)
    {
        // Split each incoming rotation once. Changing a single window's width
        // mid-turn would replay or drop earlier motion when the speed changes.
        // Repeated readings advance time and naturally retire the last movement.
        int elapsed = 0;
        double pitch = 0, roll = 0, fastPitch = 0, fastRoll = 0;
        for (int i = 1; i <= used && elapsed < windowUs; i++)
        {
            ref readonly var entry = ref history[(head + history.Length - i) % history.Length];
            int duration = Math.Min(entry.DurationUs, windowUs - elapsed);
            double slowWeight = duration * (1 - entry.Fast);
            double fastWeight = Math.Clamp(FastWindowUs - elapsed, 0, duration) * entry.Fast;
            pitch += entry.Pitch * slowWeight;
            roll += entry.Roll * slowWeight;
            fastPitch += entry.Pitch * fastWeight;
            fastRoll += entry.Roll * fastWeight;
            elapsed += duration;
        }
        int fastTime = Math.Min(elapsed, FastWindowUs);
        return Rounded(pitch / elapsed + fastPitch / fastTime, roll / elapsed + fastRoll / fastTime);
    }

    private static (int Pitch, int Roll) Rounded(double pitch, double roll) =>
        ((int)Math.Round(pitch), (int)Math.Round(roll));

    private readonly record struct Interval(int DurationUs, double Pitch, double Roll, double Fast);
    private readonly record struct Sample(int X, int Y, int Z, ulong Time);
}
