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
    internal readonly List<Entry> UsbRequests = new();
    internal readonly List<Entry> FirstBurst = new();
    internal readonly record struct Level(long At, long Start, long Id, int Front, int Rear, int Count);
    internal readonly List<Level> Levels = new();
    internal readonly record struct ControlWindow(long Start, long End, int Writes, int Ordered,
        int QueueUs, int WriteUs, long QueuePeakAt = 0, long WritePeakAt = 0,
        long BurstAt = 0, int BurstCount = 0);
    internal readonly List<ControlWindow> Controls = new();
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
        // The USB request ring outlives the smaller playback event history. It is
        // optional on older backends and separate from the PCM delivery events.
        var usb = result.ReadUsbRequests(snapshot, start, end) +
            result.ReadFirstBurst(snapshot, start, end);
        result.ReadControls(snapshot, start, end);
        result.ReadLevels(snapshot, "speakerUsbLevels", true, start, end);
        result.ReadLevels(snapshot, "speakerSentLevels", false, start, end);
        var totals = new List<string>();
        foreach (var key in new[] { "EventCount", "MediaGeneration", "InterfaceStarts", "InterfaceStops",
            "PipeResets", "Transfers", "WriterStalls", "MaxWriteUS", "ExpiredMedia", "RecoveryRetired",
            "ResetTimeouts", "ControlHighWater", "ControlRejected", "PayloadsDropped", "WriteFailures",
            "ShortCycles", "RestartBursts", "RestartPeak", "RestartStreak", "RestartThreshold",
            "CreatedUs", "CallbackUs", "CallbackBindings", "SelectedUs", "FirstPCMUs", "FirstPCMBytes", "FirstAlt", "FirstGeneration",
            "StartsWithoutCallback", "TransfersWithoutCallback", "EmptySelections", "UnalignedTransfers",
            "WireRate", "WireChannels", "WireBits", "UsbRequestCount", "UsbReselections", "UsbConfigurationResets",
            "UsbDisconnectResets", "UsbActivations", "UsbDeactivations" })
            if (snapshot.TryGetProperty("speaker" + key, out var value) &&
                value.ValueKind == JsonValueKind.Number && value.TryGetUInt64(out var number))
                totals.Add($"{key}={number}");
        result.Summary = $"VIIPER playback events in capture={result.Events.Count} (last {events.GetArrayLength()} available). " +
            usb + "Cumulative device and writer counters at save: " + string.Join(" ", totals);
        return result;
    }

    // The broker freezes the first qualifying burst for this virtual device.
    // Never add it to the rolling request counts or attribute an earlier burst
    // to the game in the current capture.
    private string ReadFirstBurst(JsonElement snapshot, long start, long end)
    {
        const string invalid = "Invalid first USB restart sequence. ";
        if (!snapshot.TryGetProperty("speakerUsbFirstBurstRequests", out var rows)) return "";
        if (rows.ValueKind != JsonValueKind.Array || rows.GetArrayLength() > 64) return invalid;
        if (rows.GetArrayLength() == 0) return "";
        const int transitions = 2 * PlaybackRestartPolicy.MinimumCycles;
        int begin = rows.GetArrayLength() - transitions;
        if (begin < 0 || !snapshot.TryGetProperty("speakerUsbFirstBurstStartUs", out var first) ||
            first.ValueKind != JsonValueKind.Number || !first.TryGetInt64(out long startUs) ||
            !snapshot.TryGetProperty("speakerUsbFirstBurstTriggerUs", out var last) ||
            last.ValueKind != JsonValueKind.Number || !last.TryGetInt64(out long triggerUs)) return invalid;

        var entries = new List<Entry>();
        long previous = 0;
        int index = 0;
        foreach (var row in rows.EnumerateArray())
        {
            if (row.ValueKind != JsonValueKind.Array || row.GetArrayLength() != 3 ||
                row[0].ValueKind != JsonValueKind.Number || !row[0].TryGetInt64(out long us) ||
                us < previous || Ticks(us) < 0 ||
                row[1].ValueKind != JsonValueKind.Number || !row[1].TryGetInt32(out int kind) || kind is < 1 or > 7 ||
                row[2].ValueKind != JsonValueKind.Number || !row[2].TryGetInt64(out long generation) || generation < 0 ||
                index == begin && us != startUs ||
                index >= begin && kind != 1 + (index - begin) % 2)
                return invalid;
            entries.Add(new(Ticks(us), kind, 0, generation));
            previous = us;
            index++;
        }
        if (previous != triggerUs || triggerUs <= startUs) return invalid;
        if (Ticks(triggerUs) < start) return "First USB restart sequence predates capture. ";
        if (Ticks(triggerUs) > end) return "";
        FirstBurst.AddRange(entries.FindAll(e => e.Timestamp >= start));
        return $"First USB restart sequence confirmed after {triggerUs - startUs} us. " +
            $"Saved {FirstBurst.Count} requests from this capture. ";
    }

    private string ReadUsbRequests(JsonElement snapshot, long start, long end)
    {
        if (!snapshot.TryGetProperty("speakerUsbRequests", out var rows))
            return "No USB request history supplied. ";
        if (rows.ValueKind != JsonValueKind.Array || rows.GetArrayLength() > 1024)
            return "Invalid USB request history. ";

        long first = -1;
        int invalid = 0;
        foreach (var row in rows.EnumerateArray())
        {
            if (row.ValueKind != JsonValueKind.Array || row.GetArrayLength() != 3 ||
                row[0].ValueKind != JsonValueKind.Number || !row[0].TryGetInt64(out long us) ||
                row[1].ValueKind != JsonValueKind.Number || !row[1].TryGetInt32(out int kind) || kind is < 1 or > 5 ||
                row[2].ValueKind != JsonValueKind.Number || !row[2].TryGetInt64(out long generation) || generation < 0 ||
                Ticks(us) < 0)
            {
                invalid++;
                continue;
            }
            long at = Ticks(us);
            if (first < 0) first = at;
            if (at >= start && at <= end)
                UsbRequests.Add(new(at, kind, 0, generation));
        }
        bool limited = rows.GetArrayLength() == 1024 && first > start;
        return $"USB requests in capture={UsbRequests.Count}, invalid={invalid}. " +
            (limited ? "Earlier USB requests may have rolled off. " : "");
    }

    private static long Ticks(long us) => us <= 0 || us / 1_000_000 >= long.MaxValue / Stopwatch.Frequency
        ? -1 : us / 1_000_000 * Stopwatch.Frequency + us % 1_000_000 * Stopwatch.Frequency / 1_000_000;

    private void ReadControls(JsonElement snapshot, long start, long end)
    {
        if (!snapshot.TryGetProperty("speakerControlWindows", out var rows) ||
            rows.ValueKind != JsonValueKind.Array || rows.GetArrayLength() > 320) return;
        // Older brokers supply only the six-field windows. Optional peak times
        // are indexed by the original (unfiltered) row number in the same snapshot.
        bool hasPeaks = snapshot.TryGetProperty("speakerControlPeaks", out var peaks) &&
            peaks.ValueKind == JsonValueKind.Array && peaks.GetArrayLength() == rows.GetArrayLength();
        bool hasBursts = snapshot.TryGetProperty("speakerControlBursts", out var bursts) &&
            bursts.ValueKind == JsonValueKind.Array && bursts.GetArrayLength() == rows.GetArrayLength();
        int index = -1;
        Span<long> v = stackalloc long[6];
        foreach (var row in rows.EnumerateArray())
        {
            index++;
            if (row.ValueKind != JsonValueKind.Array || row.GetArrayLength() != v.Length) continue;
            int i = 0;
            foreach (var value in row.EnumerateArray())
            {
                if (value.ValueKind != JsonValueKind.Number ||
                    !value.TryGetInt64(out long n) || n < 0 || (i >= 2 && n > int.MaxValue)) break;
                v[i++] = n;
            }
            if (i != v.Length || v[1] < v[0] || v[1] - v[0] >= 250_000 ||
                v[2] == 0 || v[3] > v[2]) continue;
            long first = Ticks(v[0]), last = Ticks(v[1]);
            if (first < start || first <= 0 || last < first || last > end) continue;
            long queueAt = 0, writeAt = 0;
            if (hasPeaks)
            {
                var pair = peaks[index];
                if (pair.ValueKind == JsonValueKind.Array && pair.GetArrayLength() == 2 &&
                    pair[0].ValueKind == JsonValueKind.Number && pair[1].ValueKind == JsonValueKind.Number &&
                    pair[0].TryGetInt64(out long q) && pair[1].TryGetInt64(out long w) &&
                    q >= v[0] && q <= v[1] && w >= v[0] && w <= v[1])
                {
                    queueAt = Ticks(q);
                    writeAt = Ticks(w);
                }
            }
            long burstAt = 0;
            int burstCount = 0;
            if (hasBursts && bursts[index] is { ValueKind: JsonValueKind.Array } burst &&
                burst.GetArrayLength() == 2 && burst[0].ValueKind == JsonValueKind.Number &&
                burst[1].ValueKind == JsonValueKind.Number && burst[0].TryGetInt64(out long at) &&
                at >= v[0] && at <= v[1] && burst[1].TryGetInt32(out int count) && count is >= 1 and <= 64)
            {
                // A rolling maximum may include writes from the previous bucket.
                burstAt = Ticks(at);
                burstCount = count;
            }
            Controls.Add(new(first, last, (int)v[2], (int)v[3], (int)v[4], (int)v[5], queueAt, writeAt,
                burstAt, burstCount));
        }
    }

    // Optional diagnostics from a paired broker. Reject invalid or partially
    // overlapping buckets without losing the independently recorded events.
    private void ReadLevels(JsonElement snapshot, string key, bool usb, long start, long end)
    {
        if (!snapshot.TryGetProperty(key, out var rows) || rows.ValueKind != JsonValueKind.Array ||
            rows.GetArrayLength() > (usb ? 128 : 64)) return;
        Span<long> values = stackalloc long[6];
        foreach (var row in rows.EnumerateArray())
        {
            if (row.ValueKind != JsonValueKind.Array || row.GetArrayLength() != (usb ? 6 : 3)) continue;
            int i = 0;
            foreach (var field in row.EnumerateArray())
            {
                if (field.ValueKind != JsonValueKind.Number || !field.TryGetInt64(out long n) || n < 0) break;
                values[i++] = n;
            }
            if (i != row.GetArrayLength()) continue;
            long from = Ticks(values[0]), at = usb ? Ticks(values[1]) : from;
            if (from < start || at < from || at > end) continue;
            if (usb && values[1] - values[0] < 250_000 && values[2] > 0 &&
                values[3] is > 0 and <= int.MaxValue && values[4] <= 32768 && values[5] <= 32768)
                Levels.Add(new(at, from, values[2], (int)values[4], (int)values[5], (int)values[3]));
            if (!usb && values[1] <= uint.MaxValue && values[2] <= 32768)
                Levels.Add(new(at, 0, values[1], (int)values[2], -1, 0));
        }
    }
}
