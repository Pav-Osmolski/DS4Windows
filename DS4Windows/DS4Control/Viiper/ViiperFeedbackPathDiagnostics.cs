using System;
using System.Diagnostics;
using System.Text.Json;
using System.Threading;

namespace DS4Windows;

// Observations only: never gates delivery or labels an idle game as unhealthy.
internal sealed class ViiperFeedbackPathDiagnostics
{
    private long controls, speaker, atomic, rear, microphone, other;
    private long nonzeroMotorRequests, nonzeroRearRequests, nonzeroSpeakerPackets;
    private long nonzeroMotorSubmissions;
    private long lastGame, lastMedia, lastLog;
    internal bool Observe(bool verbose, byte type, long now, ReadOnlySpan<byte> payload = default,
        ViiperVirtualDeviceType? output = null)
    {
        if (!verbose) return false;
        // Inspect known source formats only; these are requests, not proof of
        // physical delivery. Never scan encoded Opus bytes as actuator samples.
        if (type == 0x82 && ContainsNonzero(payload)) Interlocked.Increment(ref nonzeroSpeakerPackets);
        bool dualSense = output is ViiperVirtualDeviceType.DualSense or ViiperVirtualDeviceType.DualSenseEdge;
        if (dualSense && type == 0x83 && payload.Length == 476 + 480 * 4 &&
            payload[0] == 0xda && payload[1] == 1 && ContainsNonzero(payload.Slice(476)))
            Interlocked.Increment(ref nonzeroSpeakerPackets);
        if (type == 0x81 && HasMotorRequest(output, payload))
            Interlocked.Increment(ref nonzeroMotorRequests);
        if (dualSense && type == 0x84 && payload.Length == 474 && payload[76] == 0x36 &&
            payload[152] == 0x92 && payload[153] == 64 && ContainsNonzero(payload.Slice(154, 64)))
            Interlocked.Increment(ref nonzeroRearRequests);
        switch (type)
        {
            case 0x81: Interlocked.Increment(ref controls); Interlocked.Exchange(ref lastGame, now); break;
            case 0x82: Interlocked.Increment(ref speaker); Interlocked.Exchange(ref lastMedia, now); break;
            case 0x83: Interlocked.Increment(ref atomic); Interlocked.Exchange(ref lastMedia, now); break;
            case 0x84: Interlocked.Increment(ref rear); Interlocked.Exchange(ref lastMedia, now); break;
            case 0x85: Interlocked.Increment(ref microphone); break;
            default: Interlocked.Increment(ref other); break;
        }
        return TrySchedule(now);
    }

    private static bool HasMotorRequest(ViiperVirtualDeviceType? output, ReadOnlySpan<byte> data) =>
        output switch
        {
            ViiperVirtualDeviceType.Xbox360 or ViiperVirtualDeviceType.DualShock3 =>
                data.Length == 2 && (data[0] | data[1]) != 0,
            ViiperVirtualDeviceType.DualShock4 => data.Length == 7 && (data[0] | data[1]) != 0,
            ViiperVirtualDeviceType.GameCube => data.Length == 34 && data[32] == 4 && data[0] != 0,
            ViiperVirtualDeviceType.XboxOne => ControllerFeedbackFrame.TryReadFrom(data, out var frame) &&
                frame.Command == ControllerFeedbackCommand.Apply && (frame.BodyLow | frame.BodyHigh) != 0,
            // The compact formats lack an embedded native report. In
            // extended frames those bytes may be cached alongside a new LED
            // or audio command, so use the native report's motor flags.
            ViiperVirtualDeviceType.DualSense or ViiperVirtualDeviceType.DualSenseEdge =>
                data.Length is 6 or 28 ? (data[0] | data[1]) != 0 :
                data.Length >= 76 && data[28] == 2 && (data[29] & 3) != 0 && (data[31] | data[32]) != 0,
            _ => false
        };

    internal static bool HasDs4Counters(JsonElement details) =>
        details.ValueKind == JsonValueKind.Object && details.TryGetProperty("ds4Output", out var counters) &&
        counters.ValueKind == JsonValueKind.Object;

    internal static string FormatDs4Counters(JsonElement details)
    {
        const string unavailable = " ds4Usb=unavailable";
        if (!HasDs4Counters(details)) return unavailable;
        var counters = details.GetProperty("ds4Output");
        bool Read(string name, out ulong value)
        {
            value = 0;
            return counters.TryGetProperty(name, out var property) &&
                property.ValueKind == JsonValueKind.Number && property.TryGetUInt64(out value);
        }
        if (!Read("motorOn", out ulong on) || !Read("motorOff", out ulong off) ||
            !Read("other", out ulong other) || !Read("unflagged", out ulong ignored) ||
            !Read("invalid", out ulong invalid) || !Read("rejected", out ulong rejected) ||
            !Read("admittedOn", out ulong accepted) || accepted > on || ignored > other)
            return unavailable;

        return FormattableString.Invariant(
            $" ds4Usb(deviceLifetime): motorOn={on} admittedOn={accepted} motorOff={off} other={other} unflagged={ignored} invalid={invalid} rejected={rejected}");
    }

    internal void ObserveMotorSubmission() => Interlocked.Increment(ref nonzeroMotorSubmissions);
    internal bool TrySchedule(long now)
    {
        long previous = Interlocked.Read(ref lastLog);
        return (previous == 0 || now - previous >= Stopwatch.Frequency * 30L) &&
            Interlocked.CompareExchange(ref lastLog, now, previous) == previous;
    }
    internal string Format(long now) => FormattableString.Invariant(
        $"verboseObservations: controlFrames={Interlocked.Read(ref controls)} speakerFrames={Interlocked.Read(ref speaker)} atomicFrames={Interlocked.Read(ref atomic)} rearHapticsFrames={Interlocked.Read(ref rear)} microphoneStateFrames={Interlocked.Read(ref microphone)} otherFrames={Interlocked.Read(ref other)} nonzeroMotorRequests={Interlocked.Read(ref nonzeroMotorRequests)} nonzeroMotorSubmissions={Interlocked.Read(ref nonzeroMotorSubmissions)} nonzeroRearRequests={Interlocked.Read(ref nonzeroRearRequests)} nonzeroSpeakerPackets={Interlocked.Read(ref nonzeroSpeakerPackets)} lastControlAgeMs={Age(now, Interlocked.Read(ref lastGame)):F0} lastMediaAgeMs={Age(now, Interlocked.Read(ref lastMedia)):F0}");
    private static bool ContainsNonzero(ReadOnlySpan<byte> bytes)
    {
        foreach (byte value in bytes) if (value != 0) return true;
        return false;
    }
    private static double Age(long now, long tick) => tick == 0 ? -1 : (now - tick) * 1000.0 / Stopwatch.Frequency;
}
