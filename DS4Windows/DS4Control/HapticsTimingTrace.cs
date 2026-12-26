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
internal sealed partial class HapticsTimingTrace
{
    internal const int DurationSeconds = 60;
    private const int MaximumRows = 163840;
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
        ControllerMode, SystemCpu, GamePages, PhysicalCircle, VirtualCircleWritten, RearQueue, ProbeFailure, MediaHeader, GripOutput,
        ViiperMediaAge, ViiperCommandWait, ViiperSocketRead, ViiperSocketWrite, ViiperReadPause,
        BluetoothLoopback,
    }

    private readonly record struct Row(long Timestamp, Stage Stage, int Controller,
        int A, int B, int C, int D, long Sequence, long RelatedTimestamp, int Pid = 0, int Thread = 0);

    private readonly int viiperRecoverySlot;
    private long? gripStall, speakerStall;
    private bool recoverySuspended;

    internal HapticsTimingTrace(long startedAt, int capacity = MaximumRows, int viiperRecoverySlot = -1)
    {
        this.startedAt = startedAt;
        this.viiperRecoverySlot = viiperRecoverySlot;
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
    internal long Window => bridgeCursor >= 0 ? startedAt : 0;
    internal bool ExperimentEnabled => experimentalSlot >= 0;

    internal static HapticsTimingTrace Start(int experimentalSlot = -1, int viiperRecoverySlot = -1)
    {
        var trace = new HapticsTimingTrace(Stopwatch.GetTimestamp(), viiperRecoverySlot: viiperRecoverySlot);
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

    // The paired experiment may act only inside a live, explicitly selected
    // capture. A persistent delay in either lane returns both to observation.
    internal bool ObserveViiperAge(long timestamp, int slot, byte kind, in ViiperMediaTiming timing,
        long sequence, bool skipDelayed)
    {
        if (!timing.Measured || kind is not (0x83 or 0x84) ||
            (uint)slot >= ControlService.MAX_DS4_CONTROLLER_COUNT) return false;
        lock (gate)
        {
            if (!IsInWindow(timestamp)) return false;
            int action = timing.Expired ? 1 : 0;
            if (slot == viiperRecoverySlot && skipDelayed)
            {
                ref long? first = ref (kind == 0x84 ? ref gripStall : ref speakerStall);
                if (!timing.Expired) first = null;
                else
                {
                    first ??= timestamp;
                    if (timestamp - first.Value >= Stopwatch.Frequency / 10 || count >= rows.Length)
                        recoverySuspended = true;
                    action = recoverySuspended ? 3 : 2;
                }
            }
            Append(new Row(timestamp, Stage.ViiperMediaAge, slot + 1, kind, timing.QueueUs,
                timing.TransportUs, action, sequence, 0));
            var read = timing.Read;
            if (read.Start != 0 && IsInWindow(read.Validated))
            {
                // A write can complete before or after the matching read.
                // Use the wire sequence to join it, never the next row's date.
                Append(new Row(read.Validated, Stage.ViiperSocketRead, slot + 1, unchecked((int)read.Frame),
                    ViiperReadTiming.Us(read.Start, read.Header), ViiperReadTiming.Us(read.Header, read.Body),
                    ViiperReadTiming.Us(read.Body, read.Validated), sequence, read.Start));
                if (timing.PreviousWrite is { } write)
                    Append(new Row(read.Validated, Stage.ViiperSocketWrite, slot + 1, unchecked((int)write.Frame),
                        write.PrepareUs, write.WriteUs, 0, sequence, 0));
                if (read.PauseUs != 0)
                    Append(new Row(read.Validated, Stage.ViiperReadPause, slot + 1, read.PauseUs,
                        0, 0, 0, sequence, read.Start));
            }
            return action == 2;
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
        if (stopped) sealedEvents = combined;
        lostEvents = bridge.Lost + dropped;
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
        file.WriteLine("# MediaHeader: accepted HID report id, byte 9, mode, media counter. Sequence joins HidSubmit by PID.");
        file.WriteLine("# GripOutput: A=peak at accepted native Bluetooth write. This is not a radio acknowledgment.");
        file.WriteLine("# BluetoothLoopback: A=source frames consumed (0=carrier), B=buffered frames, C=recent PCM, D=admitted, related_ms=frame preparation.");
        file.WriteLine("# ViiperMediaAge: A=original type, B=VIIPER queue us, C=packet preparation start to validated read us, D=0 fresh, 1 would skip, 2 skipped, 3 recovery suspended. Sequence joins VIIPER events.");
        file.WriteLine("# ViiperSocketRead: A=wire sequence, B=header wait us (includes idle), C=payload read us, D=validation us, related_ms=read start, ms=validation end.");
        file.WriteLine("# ViiperSocketWrite: preceding timed packet, join by controller and A=wire sequence, B=preparation us, C=socket write us. Timestamp and sequence belong to the carrying packet.");
        file.WriteLine("# ViiperReadPause: A=process GC pause increment us across read. A pending read can overlap normal idle time.");
        file.WriteLine("# ViiperCommandWait: related_ms=when the reader started waiting for native command space.");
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
