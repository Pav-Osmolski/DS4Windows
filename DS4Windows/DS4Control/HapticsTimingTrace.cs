using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using NAudio.Wave;

namespace DS4Windows;

// Temporary diagnostics for issue #164. Only numeric observations and one
// explicitly identified controller button are retained. Audio never leaves the callbacks.
internal sealed class HapticsTimingTrace
{
    internal const int DurationSeconds = 60;
    private const int MaximumRows = 131072;
    private static HapticsTimingTrace current;
    private readonly object gate = new();
    private readonly Row[] rows;
    private readonly sbyte[,] buttonStates = new sbyte[4, ControlService.MAX_DS4_CONTROLLER_COUNT];
    private readonly long startedAt;
    private readonly long expiresAt;
    private long endedAt;
    private bool stopped;
    private int count;
    private int dropped;
    private long bridgeCursor = -1;

    internal enum Stage
    {
        PhysicalCross, VirtualCrossWritten, ViiperMotorRequest, ViiperRear,
        ViiperAtomicMedia, UsbLoopback, UsbBuffered, UsbRenderPull, UsbBufferReset,
        UsbHidMotorWrite, BluetoothRearPublished, UsbLoopbackOnset, UsbRenderOnset,
        ControllerMotion, BluetoothControllerBuffer, BluetoothPresented, BluetoothBackpressure,
        HidSubmit, HidComplete, ProbeSource, VirtualEndpoint, SystemPressure, GameCpu, BrokerCpu,
        ControllerMode, SystemCpu, GamePages, PhysicalCircle, VirtualCircleWritten, RearQueue, ProbeFailure,
    }

    private readonly record struct Row(long Timestamp, Stage Stage, int Controller,
        int A, int B, int C, int D, long Sequence, long RelatedTimestamp, int Pid = 0, int Thread = 0);

    internal HapticsTimingTrace(long startedAt, int capacity = MaximumRows)
    {
        this.startedAt = startedAt;
        expiresAt = startedAt + Stopwatch.Frequency * DurationSeconds;
        rows = new Row[capacity];
    }

    internal static HapticsTimingTrace Active
    {
        get
        {
            HapticsTimingTrace trace = Volatile.Read(ref current);
            return trace != null && !Volatile.Read(ref trace.stopped) &&
                Stopwatch.GetTimestamp() < trace.expiresAt ? trace : null;
        }
    }

    private int experimentalSlot = -1;
    internal long ExperimentWindow(int slot) => slot == experimentalSlot && slot >= 0 ? startedAt : 0;
    internal bool ExperimentEnabled => experimentalSlot >= 0;

    internal static HapticsTimingTrace Start(int experimentalSlot = -1)
    {
        var trace = new HapticsTimingTrace(Stopwatch.GetTimestamp());
        if (Interlocked.CompareExchange(ref current, trace, null) != null)
            throw new InvalidOperationException("Save the previous capture first.");
        trace.bridgeCursor = HapticsTimingBridge.Begin(trace.startedAt, trace.expiresAt);
        if (trace.bridgeCursor >= 0) trace.experimentalSlot = experimentalSlot;
        return trace;
    }

    internal void Record(long timestamp, Stage stage, int slot, int a = 0, int b = 0,
        int c = 0, int d = 0, long sequence = 0, long relatedTimestamp = 0)
    {
        lock (gate)
        {
            if (IsInWindow(timestamp))
                Append(new Row(timestamp, stage, slot + 1, a, b, c, d, sequence, relatedTimestamp));
        }
    }

    internal void ObserveButton(bool virt, int slot, bool pressed, long timestamp, int bluetooth = 0,
        long sequence = 0, long relatedTimestamp = 0, bool circle = false)
    {
        if ((uint)slot >= ControlService.MAX_DS4_CONTROLLER_COUNT) return;
        lock (gate)
        {
            if (!IsInWindow(timestamp)) return;
            int stage = (circle ? 2 : 0) + (virt ? 1 : 0);
            sbyte previous = buttonStates[stage, slot];
            sbyte state = pressed ? (sbyte)1 : (sbyte)-1;
            buttonStates[stage, slot] = state;
            // An initial released sample establishes a baseline, but the first
            // press still matters for change-only virtual input streams.
            if (previous != state && (previous != 0 || pressed))
            {
                Stage edge = circle
                    ? (virt ? Stage.VirtualCircleWritten : Stage.PhysicalCircle)
                    : (virt ? Stage.VirtualCrossWritten : Stage.PhysicalCross);
                Append(new Row(timestamp, edge,
                    slot + 1, pressed ? 1 : 0, bluetooth, 0, 0, sequence, relatedTimestamp));
            }
        }
    }

    internal void ObserveViiper(int slot, byte type, ReadOnlySpan<byte> payload, long timestamp,
        long sequence, bool sidecar)
    {
        int source = sidecar ? 1 : 0;
        if (type == 0x81 && payload.Length >= 76 && payload[28] == 0x02 &&
            (payload[29] & 0x03) != 0)
        {
            Record(timestamp, Stage.ViiperMotorRequest, slot, payload[31], payload[32],
                payload[29] & 0x03, source, sequence);
        }
        else if (type == 0x84 && IsRearFrame(payload))
        {
            ReadOnlySpan<byte> rear = payload.Slice(154, 64);
            Record(timestamp, Stage.ViiperRear, slot, RearBytePeak(rear),
                unchecked((int)RearFingerprint(rear)), 64, source, sequence);
        }
        else if (type == 0x83 && payload.Length > 476 &&
                 BinaryPrimitives.ReadUInt16LittleEndian(payload) == 474)
        {
            // This lane has speaker PCM after the feedback template. Only the
            // packet boundary and optional rear block in the template are read.
            ReadOnlySpan<byte> feedback = payload.Slice(2, 474);
            int rear = IsRearFrame(feedback) ? RearBytePeak(feedback.Slice(154, 64)) : -1;
            Record(timestamp, Stage.ViiperAtomicMedia, slot, rear, 0,
                (payload.Length - 476) / 4, source, sequence);
        }
    }

    private static bool IsRearFrame(ReadOnlySpan<byte> feedback) =>
        feedback.Length == 474 && feedback[76] == 0x36 &&
        feedback[152] == 0x92 && feedback[153] == 64;

    internal static int RearBytePeak(ReadOnlySpan<byte> samples)
    {
        int peak = 0;
        foreach (byte sample in samples) peak = Math.Max(peak, Math.Abs((int)(sbyte)sample));
        return peak;
    }

    internal static uint RearFingerprint(ReadOnlySpan<byte> samples)
    {
        if (samples.IsEmpty) return 0;
        uint hash = 2166136261u;
        foreach (byte sample in samples) hash = unchecked((hash ^ sample) * 16777619u);
        return hash;
    }

    internal void ObserveUsb(Stage stage, int slot, long timestamp, ReadOnlySpan<byte> block,
        WaveFormat format, int bufferedFrames, long frameOffset = 0)
    {
        if (format.Channels != 4 || format.BlockAlign <= 0) return;
        format = DualSenseUsbHapticsPlayback.Standard(format);
        int length = block.Length / format.BlockAlign;
        int sampleSize = format.BitsPerSample / 8;
        int first = -1;
        float left = 0;
        float right = 0;
        for (int frame = 0; frame < length; frame++)
        {
            ReadOnlySpan<byte> rear = block.Slice(frame * format.BlockAlign + sampleSize * 2);
            float a = Math.Abs(DualSenseUsbHapticsPlayback.ReadSample(rear, format));
            float b = Math.Abs(DualSenseUsbHapticsPlayback.ReadSample(rear.Slice(sampleSize), format));
            if (first == -1 && (a >= .001f || b >= .001f)) first = frame;
            left = Math.Max(left, a);
            right = Math.Max(right, b);
        }
        Record(timestamp, stage, slot, (int)Math.Round(left * 1000),
            (int)Math.Round(right * 1000), length, stage == Stage.VirtualEndpoint ? first : bufferedFrames, frameOffset);
        if (stage == Stage.VirtualEndpoint) return;
        if (first >= 0)
        {
            // A frame index distinguishes signal position within a callback
            // from the callback's wall-clock arrival, including silent padding.
            Record(timestamp, stage == Stage.UsbLoopback ? Stage.UsbLoopbackOnset : Stage.UsbRenderOnset,
                slot, first, format.SampleRate, 0, 0, frameOffset);
        }
    }

    internal void Stop(long timestamp)
    {
        lock (gate)
        {
            if (stopped) return;
            endedAt = Math.Min(timestamp, expiresAt);
            Volatile.Write(ref stopped, true);
            if (bridgeCursor >= 0) HapticsTimingBridge.End(startedAt);
        }
    }

    internal void Save(string path)
    {
        Stop(Stopwatch.GetTimestamp());
        string temporaryPath = path + ".tmp";
        var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write);
        try
        {
            using (stream)
            using (var file = new StreamWriter(stream))
                Write(file);
            File.Move(temporaryPath, path);
        }
        finally { File.Delete(temporaryPath); }
        Interlocked.CompareExchange(ref current, null, this);
    }

    // Called with the capture sealed, so disk I/O never holds the callback lock.
    internal void Write(TextWriter file)
    {
        var combined = new List<Row>(count);
        for (int i = 0; i < count; i++) combined.Add(rows[i]);
        var bridge = HapticsTimingBridge.Read(bridgeCursor, startedAt, endedAt,
            (ts, stage, sequence, a, b, c, d, related, pid, tid) =>
                combined.Add(new(ts, stage, 0, a, b, c, d, sequence, related, pid, tid)));
        combined.Sort((first, second) => first.Timestamp.CompareTo(second.Timestamp));
        file.WriteLine(FormattableString.Invariant(
            $"# DS4Windows haptics timing, issue 164, format 3, duration_ms={Ms(endedAt):F3}, rows={combined.Count}, dropped={dropped}, bridge_available={bridge.Available}, bridge_lost={bridge.Lost}, origin_qpc={startedAt}, qpc_hz={Stopwatch.Frequency}, app_pid={Environment.ProcessId}"));
        file.WriteLine("# Cross and Circle: A=pressed; physical B=Bluetooth. Virtual related_ms=queued time.");
        file.WriteLine("# VIIPER: A/B=motor bytes or A=signed rear peak (0-128, -1=missing), B=rear fingerprint for ViiperRear; C=flags or frames; D=sidecar.");
        file.WriteLine("# USB audio: A/B=rear peaks (0-1000); C=frames; D=buffered frames; sequence=source frame offset for loopback.");
        file.WriteLine("# USB onset: A=first signal frame in block; B=sample rate. USB reset: C=discarded frames.");
        file.WriteLine("# USB buffered: A/B=capture/render sample rates; D=buffered frames; related_ms=callback start.");
        file.WriteLine("# USB HID: A/B=motor bytes; C=flags; D=Windows accepted; related_ms=write start.");
        file.WriteLine("# Bluetooth publication: A=rear peak (0-128), B=rear fingerprint, D=accepted by parent ring; related_ms=publish start.");
        file.WriteLine("# Motion: A/B/C=raw acceleration XYZ, D=Bluetooth, sequence=controller timestamp. Buffer: A=indicator, B=battery %, sequence=controller timestamp.");
        file.WriteLine("# BT presentation/backpressure: A=report ID, B=wire sequence, C=reservoir depth, D=fault, sequence=rear fingerprint when recognizable. HID submit: A=report ID, B=wire sequence, C=accepted, D=pending, related_ms=WriteFile return. HID complete: A=status (0=failed/short, 1=completed), B=bytes. Join HID events by PID and sequence.");
        file.WriteLine("# SystemPressure: A=RAM used %, B=available MiB, C=commit used MiB, D=commit limit MiB. SystemCpu: A=CPU busy, B=DPC, C=interrupt percent x100, D=pages read/sec.");
        file.WriteLine("# GameCpu/BrokerCpu: A=cores busy x100, B=working set MiB, C=private MiB, D=threads, sequence=PID. GamePages: A=process page faults total, B/C=read/write MiB.");
        file.WriteLine("# ProbeSource: A=burst index, B=sample rate, C=frames, sequence=sample offset. VirtualEndpoint: A/B=rear peaks, C=frames, D=first active sample frame.");
        file.WriteLine("# RearQueue: A=rear depth before selection, B=duplicate silent blocks bypassed, C=real block, D=experiment active, related_ms=enqueue time. BluetoothPresented C is speaker depth.");
        file.WriteLine("# ProbeFailure: A=playback step, B=HRESULT. ProbeSource marks generation, not physical onset.");
        file.WriteLine("# ControllerMode: A=initial battery %, B=virtual USB/IP endpoint assigned.");
        file.WriteLine("ms,stage,controller,a,b,c,d,sequence,related_ms,pid,tid");
        foreach (Row row in combined)
        {
            string related = row.RelatedTimestamp == 0 ? "" : FormattableString.Invariant($"{Ms(row.RelatedTimestamp):F3}");
            file.WriteLine(FormattableString.Invariant(
                $"{Ms(row.Timestamp):F3},{row.Stage},{row.Controller},{row.A},{row.B},{row.C},{row.D},{row.Sequence},{related},{row.Pid},{row.Thread}"));
        }
    }

    // Offline only. Compare sustained high-frequency acceleration with the
    // quiet interval before each burst, not a button press or HID completion.
    internal string ProbeSummary()
    {
        var probes = rows.Take(count).Where(r => r.Stage == Stage.ProbeSource).ToArray();
        if (probes.Length == 0) return "";
        var summary = new StringBuilder("Motion estimates are relative to the first active virtual endpoint callback. Movement can contaminate them.\n");
        var events = rows.Take(count).Where(r => r.Stage is Stage.ControllerMotion or Stage.VirtualEndpoint)
            .OrderBy(r => r.Timestamp).ToArray();
        foreach (var probe in probes)
        {
            summary.Append($"Pulse {probe.A}: ");
            var onset = events.FirstOrDefault(r => r.Stage == Stage.VirtualEndpoint &&
                r.Controller == probe.Controller && r.Timestamp >= probe.Timestamp &&
                r.Timestamp - probe.Timestamp < Stopwatch.Frequency / 2 && r.D >= 0 &&
                Math.Max(r.A, r.B) >= 10);
            if (onset.Timestamp == 0)
            {
                summary.AppendLine("no matching rear audio");
                continue;
            }

            const int width = 24;
            var levels = new List<double>[30]; // ten baseline windows, twenty response windows
            for (int i = 0; i < levels.Length; i++) levels[i] = new();
            Row older = default, last = default;
            foreach (var row in events)
            {
                if (row.Stage != Stage.ControllerMotion || row.Controller != probe.Controller) continue;
                int index = 10 + (int)Math.Floor((Ms(last.Timestamp) - Ms(onset.Timestamp)) / width);
                if (index >= levels.Length) break;
                if (index >= 0 && older.Timestamp != 0 &&
                    row.Timestamp - last.Timestamp < Stopwatch.Frequency / 80 &&
                    last.Timestamp - older.Timestamp < Stopwatch.Frequency / 80)
                {
                    double x = row.A - 2.0 * last.A + older.A;
                    double y = row.B - 2.0 * last.B + older.B;
                    double z = row.C - 2.0 * last.C + older.C;
                    levels[index].Add(Math.Sqrt(x * x + y * y + z * z));
                }
                older = last;
                last = row;
            }
            // Median filters a single knock. Require consecutive active
            // windows rather than treating a solitary spike as a vibration.
            double[] energy = levels.Select(v => v.Count < 4 ? -1 : v.Order().ElementAt(v.Count / 2)).ToArray();
            var baseline = energy.Take(10).Where(x => x >= 0).Order().ToArray();
            if (baseline.Length < 6)
            {
                summary.AppendLine("insufficient baseline motion samples");
                continue;
            }
            double threshold = Math.Max(150, 4 * baseline[baseline.Length / 2]);
            int match = -1;
            for (int i = 10; i + 1 < energy.Length; i++)
            {
                if (energy[i] <= threshold || energy[i + 1] <= threshold) continue;
                match = i;
                break;
            }
            summary.AppendLine(match < 0 ? "no sustained motion detected" :
                $"estimated motion onset window {(match - 10) * width}-{(match - 9) * width} ms");
        }
        return summary.ToString();
    }

    private double Ms(long timestamp) => (timestamp - startedAt) * 1000.0 / Stopwatch.Frequency;

    private bool IsInWindow(long timestamp) => !stopped && timestamp >= startedAt && timestamp < expiresAt;

    private void Append(Row row)
    {
        if (count < rows.Length)
            rows[count++] = row;
        else
            dropped++;
    }
}
