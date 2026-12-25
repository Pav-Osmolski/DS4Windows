using System;

namespace DS4Windows;

// A profile edit replaces the snapshot. Feedback must never inherit another
// profile's pending motor releases.
internal sealed record RumbleResponseSettings
{
    internal static readonly RumbleResponseSettings Off = new(0, 0, 0);
    internal int Lift { get; init; }
    internal int MinimumMs { get; init; }
    internal int FadeMs { get; init; }
    internal bool Enabled => Lift != 0 || MinimumMs != 0 || FadeMs != 0;

    internal RumbleResponseSettings(int lift, int minimumMs, int fadeMs)
    {
        Lift = Math.Clamp(lift, 0, 100);
        MinimumMs = Math.Clamp(minimumMs, 0, 250);
        FadeMs = Math.Clamp(fadeMs, 0, 250);
    }

    internal byte Shape(byte value) => Lift == 0 || value is 0 or 255 ? value :
        (byte)Math.Round(value + (Math.Sqrt(value * 255.0) - value) * Lift / 100);
}

internal struct RumbleMotor
{
    private long onset;
    private long fadeStart;
    private byte peak;
    internal bool Releasing { get; private set; }

    internal void Set(byte value, long now, RumbleResponseSettings settings)
    {
        if (value != 0)
        {
            if (peak == 0 || Releasing)
                onset = now;
            peak = settings.Shape(value);
            Releasing = false;
        }
        else if (peak != 0 && !Releasing)
        {
            fadeStart = Math.Max(now, onset + settings.MinimumMs);
            Releasing = true;
        }
    }

    internal byte Read(long now, int fadeMs, int safetyMs)
    {
        if (safetyMs > 0 && now - onset >= safetyMs)
        {
            // Do not resurrect a motor that the device watchdog stopped.
            this = default;
            return 0;
        }
        if (!Releasing || now < fadeStart)
            return peak;
        long elapsed = now - fadeStart;
        if (elapsed >= fadeMs)
        {
            this = default;
            return 0;
        }
        return (byte)(peak * (fadeMs - elapsed) / fadeMs);
    }
}
