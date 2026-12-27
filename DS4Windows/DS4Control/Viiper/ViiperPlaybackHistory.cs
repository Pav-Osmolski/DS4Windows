using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace DS4Windows;

internal sealed class ViiperPlaybackHistory
{
    internal readonly record struct Entry(long Timestamp, int Kind, int GapUs, long Generation);
    internal readonly List<Entry> Events = new();
    internal string Summary { get; private set; } = "Playback history unavailable or device changed.";

    internal static ViiperPlaybackHistory Read(JsonElement snapshot, long start, long end)
    {
        var result = new ViiperPlaybackHistory();
        if (snapshot.ValueKind != JsonValueKind.Object ||
            !snapshot.TryGetProperty("speakerEvents", out var events)) return result;
        if (events.ValueKind != JsonValueKind.Array || events.GetArrayLength() > 64)
            throw new InvalidDataException();

        foreach (var row in events.EnumerateArray())
        {
            if (row.ValueKind != JsonValueKind.Array || row.GetArrayLength() != 4 ||
                !row[0].TryGetInt64(out long us) || us <= 0 ||
                !row[1].TryGetInt32(out int kind) || kind is < 1 or > 5 ||
                !row[2].TryGetInt64(out long generation) || generation <= 0 ||
                !row[3].TryGetInt64(out long gap) || gap < 0)
                throw new InvalidDataException();
            // Convert whole seconds separately to avoid multiplying uptime by frequency.
            long at = checked(us / 1_000_000 * Stopwatch.Frequency +
                us % 1_000_000 * Stopwatch.Frequency / 1_000_000);
            if (at >= start && at <= end)
                result.Events.Add(new(at, kind, (int)Math.Min(gap, int.MaxValue), generation));
        }
        var totals = new List<string>();
        foreach (var key in new[] { "EventCount", "MediaGeneration", "InterfaceStarts", "InterfaceStops",
            "PipeResets", "Transfers", "WriterStalls", "MaxWriteUS", "ExpiredMedia", "RecoveryRetired",
            "ResetTimeouts", "ControlHighWater", "ControlRejected", "PayloadsDropped", "WriteFailures",
            "ShortCycles", "RestartBursts", "RestartPeak", "RestartStreak", "RestartThreshold" })
            if (snapshot.TryGetProperty("speaker" + key, out var value) &&
                value.ValueKind == JsonValueKind.Number && value.TryGetUInt64(out var number))
                totals.Add($"{key}={number}");
        result.Summary = $"VIIPER playback events in capture={result.Events.Count} (last {events.GetArrayLength()} available). " +
            "Cumulative device and writer counters at save: " + string.Join(" ", totals);
        return result;
    }
}
