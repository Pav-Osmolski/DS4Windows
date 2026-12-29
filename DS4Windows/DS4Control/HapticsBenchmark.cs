using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using DS4Windows.InputDevices;

namespace DS4Windows;

internal static class HapticsPlayout
{
    private const byte Safe = DualSenseBluetoothPlayout.Safe;
    // Repeat the baseline last to expose warmup, drift or a latched setting.
    internal static byte[] Sweep(bool bluetooth) =>
        bluetooth ? [Safe, 96, 80, 64, 48, 32, Safe] : [Safe];

    internal static void WriteReport(string folder, IEnumerable<HapticsResult> runs)
    {
        var text = new StringBuilder("Capture,Transport,Requested depth,Observed depth,Pulses,Valid,Median ms,Worst ms,Spread ms,Median output ms,Median after output ms,Max media gap ms,Media gaps over 20.5 ms,Counter breaks,Write failures,Backpressure,Rejected grip blocks,Silent bypasses,Input rejects,Speaker drops,Microphone frames,Microphone drops,Trace losses,Median VIIPER rear ms,Median queue age ms,Max queue age ms,Median buffer indicator,Zero buffer samples,Assessment\n");
        foreach (var r in runs) text.AppendLine(r.Csv);
        string destination = Path.Combine(folder, "comparison.csv");
        File.WriteAllText(destination + ".tmp", text.ToString(), Encoding.UTF8);
        File.Move(destination + ".tmp", destination, true);
    }
}

internal readonly record struct HapticsCounters(long Rejected, long Speaker, long Mic, long MicDrops, long Retired = 0)
{
    internal static HapticsCounters Read(DualSenseDevice device, bool bt) => bt
        ? new(device.BluetoothRejectedInputFrames, device.BluetoothSpeakerFramesDropped,
            device.BluetoothMicrophoneFramesReceived, device.BluetoothMicrophoneFrameDrops,
            device.BluetoothAudioPacerRealtimeHapticsRetiredBlocks)
        : new(device.UsbRejectedInputFrames, 0, 0, 0);

    internal HapticsCounters Since(HapticsCounters start) => new(Rejected - start.Rejected,
        Speaker - start.Speaker, Mic - start.Mic, MicDrops - start.MicDrops, Retired - start.Retired);
}

internal sealed record HapticsResult(string Csv, string Details, string Summary, bool StopSweep);

internal sealed partial class HapticsTimingTrace
{
    private List<Row> sealedEvents;
    private long lostEvents;

    private static double Delta(long a, long b) => (a - b) * 1000.0 / Stopwatch.Frequency;
    private static string Number(double value) => double.IsFinite(value)
        ? value.ToString("0.0", CultureInfo.InvariantCulture) : "";
    private static double Median(IEnumerable<double> samples)
    {
        double[] a = samples.Order().ToArray();
        return a.Length == 0 ? double.NaN : (a[(a.Length - 1) / 2] + a[a.Length / 2]) / 2;
    }

    // Probe starts are two seconds apart. Shader compilation can delay the
    // first active VIIPER block by more than half a second. Keep a margin
    // before the following pulse, including when Windows batches callbacks.
    private const int MatchLimitMs = 1500;

    // Align each local sensor window against the earliest available host
    // arrivals. The clock has 3 ticks/us and wraps at 32 bits. It provides
    // sample spacing, not an absolute radio delay measurement.
    private static (double Time, string Reason) Onset(Row[] motion, Row audio, double limit)
    {
        if (audio.Timestamp == 0) return (double.NaN, "no matching rear audio");
        var data = motion.Where(x => x.Controller == audio.Controller &&
            Delta(x.Timestamp, audio.Timestamp) is >= -500 and < MatchLimitMs + 120).ToArray();
        if (data.Length < 24) return (double.NaN, "insufficient motion samples");
        double[] times = data.Select(r => Delta(r.Timestamp, audio.Timestamp)).ToArray();
        if (data.Any(r => r.Sequence != 0))
        {
            double[] clock = data.Select(r => unchecked((uint)(r.Sequence - data[0].Sequence)) / 3000d).ToArray();
            if (clock[^1] < 200 || clock[^1] > MatchLimitMs + 700 || clock.Zip(clock.Skip(1)).Any(p => p.Second < p.First))
                return (double.NaN, "controller clock discontinuity");
            double offset = times.Zip(clock, (t, c) => t - c).Order().ElementAt(clock.Length / 100);
            for (int j = 0; j < times.Length; j++) times[j] = offset + clock[j];
        }
        var energy = new List<(double Time, double Level)>();
        for (int j = 1; j < data.Length - 1; j++)
        {
            if (times[j] - times[j - 1] is <= 0 or > 12 || times[j + 1] - times[j] is <= 0 or > 12) continue;
            var (p, q, r) = (data[j - 1], data[j], data[j + 1]);
            double x = p.A - 2.0 * q.A + r.A, y = p.B - 2.0 * q.B + r.B, z = p.C - 2.0 * q.C + r.C;
            energy.Add((times[j], Math.Sqrt(x * x + y * y + z * z)));
        }
        var baseline = energy.Where(e => e.Time is >= -240 and < 0).ToArray();
        if (baseline.Length < 16 || baseline[^1].Time - baseline[0].Time < 150)
            return (double.NaN, "insufficient baseline motion samples");
        double noise = Median(baseline.Select(e => e.Level));
        if (noise > 250) return (double.NaN, "controller moving before pulse");
        double threshold = Math.Max(500, noise * 5);
        // Four hits out of five exclude a single knock (three second
        // differences). Do not turn an input drought into a delayed onset.
        double previous = baseline[^1].Time;
        for (int j = 0; j + 4 < energy.Count; j++)
        {
            var start = energy[j];
            if (start.Time < 0) continue;
            if (energy[j + 4].Time >= limit) break;
            if (start.Time - previous > 32) return (double.NaN, "motion sampling gap");
            previous = start.Time;
            if (start.Level <= threshold) continue;
            int hits = 1;
            for (int k = j + 1; k <= j + 4 && energy[k].Time - energy[k - 1].Time <= 12; k++)
                if (energy[k].Level > threshold) hits++;
            if (hits >= 4) return (start.Time, null);
        }
        return (double.NaN, "no sustained motion detected");
    }

    // Compare adjacent speaker submissions from the same helper only. A
    // completion is observed when the writer polls, potentially long after
    // Windows signalled its event. Do not attribute a gap to the driver.
    private void DescribeWriterGap(StringBuilder details, List<Row> events)
    {
        Row previous = default, left = default, right = default;
        foreach (Row row in events)
        {
            if (row.Stage != Stage.SpeakerOutput) continue;
            if (previous.Pid == row.Pid && row.Pid != 0 &&
                row.Timestamp - previous.Timestamp > right.Timestamp - left.Timestamp)
                (left, right) = (previous, row);
            previous = row;
        }
        if (Delta(right.Timestamp, left.Timestamp) <= 20.5) return;

        int submissions = 0, arrivals = 0, discarded = 0, witnesses = 0, signalled = 0;
        long longest = 0;
        Row span = default;
        foreach (Row row in events)
        {
            if (row.Pid != right.Pid) continue;
            if (row.Stage == Stage.PacerSpan)
            {
                long overlap = Math.Min(row.Timestamp, right.Timestamp) -
                    Math.Max(row.RelatedTimestamp, left.Timestamp);
                if (overlap > longest) (longest, span) = (overlap, row);
            }
            if (row.Timestamp <= left.Timestamp || row.Timestamp >= right.Timestamp) continue;
            if (row.Stage == Stage.HidSubmit) submissions++;
            if (row.Stage == Stage.PacerWitness)
            {
                witnesses++;
                if (row.C == 1) signalled++;
            }
        }
        // These counters belong to the main process. Captures can include
        // several controllers, so report their scope explicitly.
        foreach (Row row in events)
        {
            if (row.Timestamp <= left.Timestamp || row.Timestamp >= right.Timestamp) continue;
            if (row.Stage == Stage.ViiperAtomicMedia) arrivals++;
            if (row.Stage == Stage.LoopbackArrival) discarded += row.D;
        }
        details.AppendLine($"Longest Bluetooth speaker interval began at {Number(Delta(left.Timestamp, startedAt))} ms and lasted {Number(Delta(right.Timestamp, left.Timestamp))} ms. " +
            $"Other HID submissions from this helper {submissions}. Command samples {witnesses}, including {signalled} with a signalled media write.");
        if (longest > 0)
            details.AppendLine($"Largest overlapping helper phase {(DualSensePacerTiming.Phase)span.A} covered {Number(Delta(longest, 0))} ms. " +
                $"Helper GC pause time during the full phase {span.D} us.");
        details.AppendLine($"Across the capture during this interval, VIIPER supplied {arrivals} combined packets and the loopback input queue discarded {discarded} frames.");
    }

    internal string ProbeSummary() => Analyze("test", false, 128, default, false).Details;

    internal HapticsResult Analyze(string name, bool bt, byte depth, HapticsCounters counters, bool failed)
    {
        var events = sealedEvents ?? rows.Take(count).OrderBy(r => r.Timestamp).ToList();
        Row[] Get(Stage stage) => events.Where(r => r.Stage == stage).ToArray();
        var headers = Get(Stage.MediaHeader);
        var probes = Get(Stage.ProbeSource);
        var audio = Get(Stage.VirtualEndpoint);
        var motion = Get(Stage.ControllerMotion);
        var output = Get(bt ? Stage.GripOutput : Stage.UsbRenderPull);
        var details = new StringBuilder();
        var times = new List<double>();
        var handoffs = new List<double>();
        var residuals = new List<double>();
        var rearArrival = new List<double>();
        var rear = Get(Stage.ViiperRear);
        var queueAge = Get(Stage.RearQueue).Where(r => r.C != 0 && r.RelatedTimestamp != 0 &&
            r.Timestamp >= r.RelatedTimestamp).Select(r => Delta(r.Timestamp, r.RelatedTimestamp)).ToArray();
        var buffer = Get(Stage.BluetoothControllerBuffer);
        double bufferMedian = Median(buffer.Select(r => (double)r.A));
        int emptySamples = buffer.Count(r => r.A == 0);
        var media = headers.Where(h => h.A == 0x36).ToArray();
        string observed = !bt ? "" : media.Length == 0 ? "none" : string.Join("/", headers.Select(h => h.B).Distinct());
        bool mismatch = bt && (media.Length == 0 || headers.Any(h => depth == DualSenseBluetoothPlayout.Auto
            ? h.B is not (48 or 64 or 80 or 96 or 128) : h.B != depth));
        string requested = DualSenseBluetoothPlayout.Format(depth);
        if (probes.Length > 0)
            details.AppendLine("Estimates from the first active virtual audio callback to sustained acceleration. Keep the controller still.");
        for (int i = 0; i < probes.Length; i++)
        {
            Row probe = probes[i];
            long next = i + 1 < probes.Length ? probes[i + 1].Timestamp : long.MaxValue;
            Row active = audio.FirstOrDefault(r => r.Controller == probe.Controller && r.Timestamp < next &&
                Delta(r.Timestamp, probe.Timestamp) is >= 0 and < 500 && r.D >= 0 && Math.Max(r.A, r.B) >= 10);
            double limit = Math.Min(MatchLimitMs, Delta(next, active.Timestamp));
            var (time, reason) = Onset(motion, active, limit);
            bool Matches(Row r) => r.Timestamp >= probe.Timestamp && r.Timestamp < next &&
                Delta(r.Timestamp, active.Timestamp) is >= -25 and < MatchLimitMs;
            Row first = output.FirstOrDefault(r => (bt || r.Controller == probe.Controller) &&
                Matches(r) && (bt ? r.A > 3 : Math.Max(r.A, r.B) >= 10));
            if (bt && active.Timestamp != 0)
            {
                Row arrival = rear.FirstOrDefault(r => r.Controller == probe.Controller && r.A > 3 && Matches(r));
                if (arrival.Timestamp != 0) rearArrival.Add(Delta(arrival.Timestamp, active.Timestamp));
            }
            double handoff = Delta(first.Timestamp, active.Timestamp);
            if (reason == null && (first.Timestamp == 0 || handoff < -25 || handoff > time + 5))
                reason = "unmatched output";
            if (reason == null && (failed || lostEvents != 0 || mismatch)) reason = "incomplete or mismatched capture";
            details.Append($"Pulse {probe.A}: ");
            if (reason != null) { details.AppendLine(reason); continue; }
            times.Add(time);
            handoffs.Add(handoff);
            residuals.Add(time - handoff);
            int window = (int)(time / 24) * 24;
            details.AppendLine($"estimated onset {Number(time)} ms ({window}-{window + 24} ms), output {Number(handoff)} ms, remaining {Number(time - handoff)} ms");
        }

        int gaps = 0, breaks = 0;
        double maxGap = 0;
        for (int i = 1; i < headers.Length; i++)
        {
            double gap = Delta(headers[i].Timestamp, headers[i-1].Timestamp);
            if (gap > 20.5) gaps++;
            maxGap = Math.Max(maxGap, gap);
            if (((headers[i-1].D + 1) & 255) != headers[i].D) breaks++;
        }
        int errors = events.Count(r => (r.Stage == Stage.HidSubmit && r.C == 0) ||
            (r.Stage == Stage.HidComplete && r.A != 1));
        int pressure = Get(Stage.BluetoothBackpressure).Length;
        int rejects = Get(Stage.BluetoothRearPublished).Count(x => x.D == 0);
        int bypassed = Get(Stage.RearQueue).Sum(x => x.B);
        var ages = Get(Stage.ViiperMediaAge);
        var waits = Get(Stage.ViiperCommandWait);
        bool recoveryAborted = ages.Any(r => r.D == 3);
        bool stop = failed || mismatch || errors > 0 || lostEvents > 0 || counters.MicDrops != 0 ||
            counters.Speaker != 0 || rejects != 0;
        bool review = ages.Any(r => r.D != 0) || counters.Retired != 0 || gaps + breaks + pressure > 0 || counters.Rejected != 0 || emptySamples != 0 ||
            queueAge.Any(ms => ms > DualSenseRealtimeHapticsSharedRing.RecoveryTargetMilliseconds) ||
            handoffs.Any(ms => ms > DualSenseRealtimeHapticsSharedRing.RecoveryTargetMilliseconds);
        string assessment = failed ? "playback failed" : mismatch ? "unverified depth" :
            lostEvents != 0 ? "trace loss" : stop ? "transport error" :
            probes.Length != 0 && times.Count != 3 ? "incomplete pulses" :
            review ? "review timing" : probes.Length == 0 ? "manual capture" : "measured";
        double worst = times.Count == 0 ? double.NaN : times.Max();
        string median = Number(Median(times));
        string csv = string.Join(",", name, bt ? "Bluetooth" : "USB", bt ? requested : "",
            observed, probes.Length, times.Count, median, Number(worst), Number(worst - times.DefaultIfEmpty().Min()),
            Number(Median(handoffs)), Number(Median(residuals)), bt ? Number(maxGap) : "", gaps, breaks,
            errors, pressure, rejects, bypassed, counters.Rejected, counters.Speaker, counters.Mic, counters.MicDrops, lostEvents,
            Number(Median(rearArrival)), Number(Median(queueAge)), queueAge.Length > 0 ? Number(queueAge.Max()) : "",
            Number(bufferMedian), buffer.Length > 0 ? emptySamples.ToString(CultureInfo.InvariantCulture) : "", assessment);
        details.AppendLine($"Transport checks: {assessment}. HID failures {errors}, rejected grip blocks {rejects}, dropped trace rows {lostEvents}.");
        if (waits.Length > 0)
            details.AppendLine($"The reader waited for native command space {waits.Length} times. Longest wait {Number(waits.Max(r => Delta(r.Timestamp, r.RelatedTimestamp)))} ms.");
        if (bt)
        {
            if (ages.Length == 0)
                details.AppendLine("No VIIPER media timestamps received. Backlog recovery was inactive.");
            else
            {
                details.AppendLine(viiperRecoverySlot >= 0 ? "VIIPER backlog recovery test enabled." :
                    "VIIPER timing recorded without changing playback.");
                foreach (int kind in new[] { 0x84, 0x83 })
                {
                    var lane = ages.Where(r => r.A == kind).ToArray();
                    if (lane.Length == 0) continue;
                    string label = kind == 0x84 ? "grip" : "speaker";
                    details.AppendLine($"VIIPER {label} blocks {lane.Length}. Median queue wait {Median(lane.Select(r => (double)r.B)):F0} us, " +
                        $"median preparation start to validated read {Median(lane.Select(r => (double)r.C)):F0} us. " +
                        $"Oldest block {Number(lane.Max(r => ((double)r.B + r.C) / 1000))} ms. " +
                        $"Would skip {lane.Count(r => r.D == 1)}, skipped {lane.Count(r => r.D == 2)}, " +
                        $"kept after suspension {lane.Count(r => r.D == 3)}.");
                }
                if (recoveryAborted)
                    details.AppendLine("Recovery suspended for the rest of the capture to avoid prolonged silence.");
            }
            details.AppendLine($"Requested byte 9: {requested}. Observed: {observed}. Media gaps over 20.5 ms: {gaps}. Counter breaks: {breaks}.");
            var reserve = Get(Stage.StartupReserve);
            if (reserve.Length > 0)
            {
                var last = reserve[^1];
                details.AppendLine($"Initial Bluetooth reserve: {(DualSenseStartupReserve.State)last.A}. " +
                    $"Trigger reading {(last.C < 0 ? "none" : last.C.ToString(CultureInfo.InvariantCulture))}.");
                if (last.D > 0)
                    details.AppendLine($"Requested +0.1% for {last.D} ms (up to {last.D / 1000.0:F1} ms of extra reserve).");
            }
            DescribeWriterGap(details, events);
            if (rearArrival.Count > 0)
                details.AppendLine($"Virtual endpoint to first active VIIPER grip block, median {Number(Median(rearArrival))} ms.");
            if (queueAge.Length > 0)
                details.AppendLine($"Grip queue age at presentation, median {Number(Median(queueAge))} ms, max {Number(queueAge.Max())} ms.");
            if (buffer.Length > 0)
                details.AppendLine($"Controller buffer indicator, median {Number(bufferMedian)}, zero samples {emptySamples}. Its units are unconfirmed.");
            details.AppendLine(counters.Retired >= 0
                ? $"Grip blocks retired before playback: {counters.Retired}."
                : "Grip queue counters reset during capture.");
            details.AppendLine($"Speaker drops: {counters.Speaker}. Microphone frames: {counters.Mic}. Microphone drops: {counters.MicDrops}.");
        }
        details.AppendLine("Transport counters cannot prove radio delivery or audible quality. Check speaker, microphone, triggers, rumble and LEDs separately.");
        string summary = probes.Length == 0 ? assessment :
            $"{times.Count}/{probes.Length} measured" + (median == "" ? "" : $", median {median} ms") + $" ({assessment})";
        return new(csv, details.ToString(), summary, stop);
    }
}
