using System;
using System.Globalization;

namespace DS4Windows.InputDevices;

// Buffer requests are controller values, not milliseconds. Auto is a local
// policy and is never written to a controller. One observer per connection.
internal sealed class DualSenseBluetoothPlayout
{
    internal const byte Auto = 0;
    internal const byte Balanced = 64;
    internal const byte Safe = 128;
    internal static bool Valid(byte value) => value is Safe or 96 or 80 or Balanced or 48 or 32;
    internal static byte Normalize(byte value) => Valid(value) ? value : Auto;
    internal static byte Parse(string value) => byte.TryParse(value, NumberStyles.Integer,
        CultureInfo.InvariantCulture, out byte parsed) ? Normalize(parsed) : Auto;
    internal static string Format(byte value) => Valid(value) ? value.ToString(CultureInfo.InvariantCulture) : "Auto";
    internal static byte Initial(byte value) => Valid(value) ? value : Balanced;

    private readonly long frequency;
    private long start, last, lowStart;
    private int samples, lowSamples, consecutiveLow, stableSeconds, pressureHistory, holdSeconds;
    private bool sustainedLow, wasStreaming;
    private byte selection = Auto;
    internal byte Effective { get; private set; } = Balanced;

    internal DualSenseBluetoothPlayout(long frequency)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(frequency);
        this.frequency = frequency;
    }

    // A smaller request can briefly empty the pad's buffer. Wait for a
    // half-second gap in both real speaker and grip activity. A paused stream
    // can be quiet for much longer, so its minimum follows the configured route.
    internal bool ReductionDeferred { get; private set; }
    internal byte Activity(long now, long speaker, long grips)
    {
        bool Recent(long at) => at > 0 && (at >= now || now - at < frequency / 2);
        return (byte)((Recent(speaker) ? 1 : 0) | (Recent(grips) ? 2 : 0));
    }

    private void ClearBucket(long now)
    {
        start = now;
        samples = lowSamples = consecutiveLow = 0;
        lowStart = 0;
        sustainedLow = false;
    }

    // Use the existing observation worker, never the input callback. Ignore
    // idle control reports, discontinuities and isolated zero readings.
    internal static byte Minimum(bool streamingAudio) => streamingAudio ? Balanced : (byte)48;

    internal byte Observe(byte requested, bool playing, long now, byte level, byte activity = 0,
        bool streamingAudio = false)
    {
        requested = Normalize(requested);
        if (streamingAudio != wasStreaming)
        {
            // Keep pressure history and any extra protection. Do not bank
            // quiet streaming time towards a later haptics-only reduction.
            wasStreaming = streamingAudio;
            stableSeconds = 0;
            ReductionDeferred = false;
            ClearBucket(now);
            if (requested == Auto) Effective = Math.Max(Effective, Minimum(streamingAudio));
        }
        if (selection != requested || !playing || now <= 0 ||
            last == 0 || now <= last || now - last > frequency / 4)
        {
            if (selection != requested || last == 0 || !playing)
                Effective = Initial(requested);
            ReductionDeferred = false;
            selection = requested;
            stableSeconds = pressureHistory = holdSeconds = 0;
            ClearBucket(now);
        }
        last = playing ? now : 0;
        if (requested != Auto || !playing || now <= 0) return Effective;

        if (now - start < frequency)
        {
            Sample(level, now);
            return Effective;
        }

        // Two troubled seconds in a four-second window warrant one step up.
        // Require thirty clean seconds to step down and a longer hold after
        // increasing protection. Do not infer absolute latency from byte 65.
        bool enough = samples >= 50;
        bool pressure = enough && (sustainedLow || lowSamples >= 8);
        pressureHistory = ((pressureHistory << 1) | (pressure ? 1 : 0)) & 15;
        if (holdSeconds > 0) holdSeconds--;
        stableSeconds = enough && lowSamples <= 1 && !pressure && holdSeconds == 0
            ? Math.Min(stableSeconds + 1, 30) : 0;
        ReductionDeferred = false;
        if (pressure && pressureHistory > 1)
        {
            Effective = Effective switch { 48 => Balanced, Balanced => 80, 80 => 96, _ => Safe };
            pressureHistory = stableSeconds = 0;
            holdSeconds = 60;
        }
        else if (stableSeconds == 30 && Effective > Minimum(streamingAudio))
        {
            ReductionDeferred = activity != 0;
            if (!ReductionDeferred)
            {
                Effective = Effective switch { Safe => 96, 96 => 80, 80 => Balanced, _ => 48 };
                stableSeconds = pressureHistory = 0;
            }
        }
        ClearBucket(now);
        Sample(level, now);
        return Effective;
    }

    private void Sample(byte level, long now)
    {
        samples++;
        if (level <= 12)
        {
            lowSamples++;
            if (consecutiveLow++ == 0) lowStart = now;
            if (consecutiveLow >= 3 && now - lowStart >= frequency / 100) sustainedLow = true;
        }
        else consecutiveLow = 0;
    }
}
