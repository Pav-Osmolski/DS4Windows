using System;
using System.Buffers.Binary;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text.Json;

namespace DS4Windows;

internal readonly record struct ViiperReadTiming(uint Frame, long Start, long Header, long Body, long Validated, int PauseUs)
{
    internal static int Us(long start, long end) =>
        (int)Math.Clamp(Stopwatch.GetElapsedTime(start, end).Ticks / 10, 0L, int.MaxValue);
}

internal readonly record struct ViiperWriteTiming(uint Frame, int PrepareUs, int WriteUs);
internal readonly record struct ViiperControlWindow(uint Frame, int Count, int LeadUs, int WriteUs);

// Opt-in v5 variant for two replaceable DualSense media lanes on this PC.
// Control, microphone events and the input path keep their original format.
internal readonly record struct ViiperMediaTiming(int QueueUs, int TransportUs, bool Expired, bool Measured)
{
    internal const string Option = "media-qpc-v1";
    internal const string DetailedOption = "media-qpc-io-v1";
    internal const string MixedOption = "media-qpc-mixed-v1";
    internal ViiperReadTiming Read { get; init; }
    internal ViiperWriteTiming? PreviousWrite { get; init; }
    internal ViiperControlWindow? ControlWindow { get; init; }
    internal const ulong MaximumAgeUs = 100_000;
    // After a confirmed stall keep the most recent three grip blocks.
    // This is a one-time cutoff, independent of controller playback depth.
    private const ulong RecoveryWindowUs = 32_000;
    private const int StereoPcmBytes = 480 * 2 * sizeof(short);

    internal static bool Advertised(JsonElement device, string converter) =>
        converter == ViiperHapticsConverter.SonyBluetooth &&
        device.ValueKind == JsonValueKind.Object &&
        device.TryGetProperty("localMediaTiming", out JsonElement timing) &&
        timing.ValueKind == JsonValueKind.String && timing.GetString() == Option;

    internal static bool Request(bool advertised, EndPoint remote, bool skipDelayed) =>
        advertised && skipDelayed && remote is IPEndPoint peer && IPAddress.IsLoopback(peer.Address)
        && ControllerFeedbackClock.TryGetTimestampMicroseconds(out _);

    internal static bool AdvertisesIO(JsonElement device) =>
        device.ValueKind == JsonValueKind.Object &&
        device.TryGetProperty("localMediaIO", out JsonElement io) &&
        io.ValueKind == JsonValueKind.String && io.GetString() == DetailedOption;

    internal static bool AdvertisesMixedIO(JsonElement device) =>
        AdvertisesIO(device) && device.TryGetProperty("localMixedIO", out JsonElement mixed) &&
        mixed.ValueKind == JsonValueKind.String && mixed.GetString() == MixedOption;

    // Only the negotiated mixed variant appends the slowest intervening
    // native write to a timed media packet. Control packets never change.
    internal static ViiperControlWindow? ReadControlWindow(byte[] frame, ref int length)
    {
        if (length < 28 + 16 || length > frame.Length)
            throw new IOException("Incomplete VIIPER control timing trailer.");
        length -= 16;
        ReadOnlySpan<byte> data = frame.AsSpan(length, 16);
        int count = BinaryPrimitives.ReadInt32LittleEndian(data);
        int lead = BinaryPrimitives.ReadInt32LittleEndian(data[8..]);
        int write = BinaryPrimitives.ReadInt32LittleEndian(data[12..]);
        if (count <= 0 || write < 0 || lead < write) return null;
        return new(BinaryPrimitives.ReadUInt32LittleEndian(data[4..]), count, lead, write);
    }

    // The broker can only report the preceding timed write once it has
    // completed. Native commands may come between the two media frames.
    internal static ViiperWriteTiming? ReadPreviousWrite(byte[] frame, ref int length)
    {
        if (length < 28 || length > frame.Length)
            throw new IOException("Incomplete VIIPER socket timing trailer.");
        length -= 12;
        ReadOnlySpan<byte> data = frame.AsSpan(length, 12);
        uint prepare = BinaryPrimitives.ReadUInt32LittleEndian(data[4..]);
        uint write = BinaryPrimitives.ReadUInt32LittleEndian(data[8..]);
        if (prepare == 0 || prepare - 1 > int.MaxValue || write > int.MaxValue) return null;
        return new(BinaryPrimitives.ReadUInt32LittleEndian(data), (int)(prepare - 1), (int)write);
    }

    // Call after CRC and sequence verification. A missing host clock preserves
    // the media. Never infer a frame's age from socket size or arrival bursts.
    internal static ViiperMediaTiming Decode(ref byte type, byte[] frame, ref int length, ulong now,
        ref ulong discardBeforeUs)
    {
        const int trailerLength = 16;
        if (type is not (0x86 or 0x87)) return default;
        if (length < trailerLength || length > frame.Length)
            throw new IOException("VIIPER timed media has no complete timing trailer.");
        length -= trailerLength;
        type = type == 0x86 ? (byte)0x83 : (byte)0x84;
        if (type == 0x84 ? length != ViiperOutDevice.DualSenseCombinedExtendedFeedbackLength :
            !ViiperOutDevice.TryGetAtomicAudioHapticsLayout(frame, length,
                out _, out _, out _, out int pcm) || pcm != StereoPcmBytes)
            throw new IOException("Invalid VIIPER timed DualSense media layout.");
        ulong queued = BinaryPrimitives.ReadUInt64LittleEndian(frame.AsSpan(length));
        ulong sent = BinaryPrimitives.ReadUInt64LittleEndian(frame.AsSpan(length + 8));
        if (queued == 0 || sent < queued || now < sent) return default;
        // Only blocks already old at the moment of detection can be skipped.
        // Do not require future frames to beat the recovery window.
        if (now - queued >= MaximumAgeUs)
            discardBeforeUs = now - RecoveryWindowUs;
        return new((int)Math.Min(sent - queued, int.MaxValue),
            (int)Math.Min(now - sent, int.MaxValue), queued < discardBeforeUs, true);
    }
}
