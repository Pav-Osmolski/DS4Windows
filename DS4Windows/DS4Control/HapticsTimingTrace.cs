using System;
using System.Buffers.Binary;
using System.Diagnostics;
using System.IO;
using System.Threading;
using NAudio.Wave;

namespace DS4Windows;

// Temporary diagnostics for issue #164. Only numeric observations and one
// explicitly identified controller button are retained. Audio never leaves the callbacks.
internal sealed class HapticsTimingTrace
{
    internal const int DurationSeconds = 60;
    private const int MaximumRows = 32768;
    private static HapticsTimingTrace current;
    private readonly object gate = new();
    private readonly Row[] rows;
    private readonly sbyte[,] crossStates = new sbyte[2, ControlService.MAX_DS4_CONTROLLER_COUNT];
    private readonly long startedAt;
    private readonly long expiresAt;
    private long endedAt;
    private bool stopped;
    private int count;
    private int dropped;

    internal enum Stage
    {
        PhysicalCross, VirtualCrossWritten, ViiperMotorRequest, ViiperRear,
        ViiperAtomicMedia, UsbLoopback, UsbBuffered, UsbRenderPull, UsbBufferReset,
        UsbHidMotorWrite, BluetoothRearPublished, UsbLoopbackOnset, UsbRenderOnset,
    }

    private readonly record struct Row(long Timestamp, Stage Stage, int Controller,
        int A, int B, int C, int D, long Sequence, long RelatedTimestamp);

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

    internal static HapticsTimingTrace Start()
    {
        var trace = new HapticsTimingTrace(Stopwatch.GetTimestamp());
        if (Interlocked.CompareExchange(ref current, trace, null) != null)
            throw new InvalidOperationException("Save the previous capture first.");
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

    internal void ObserveCross(bool virt, int slot, bool pressed, long timestamp, int bluetooth = 0,
        long sequence = 0, long relatedTimestamp = 0)
    {
        if ((uint)slot >= ControlService.MAX_DS4_CONTROLLER_COUNT) return;
        lock (gate)
        {
            if (!IsInWindow(timestamp)) return;
            int stage = virt ? 1 : 0;
            sbyte previous = crossStates[stage, slot];
            sbyte state = pressed ? (sbyte)1 : (sbyte)-1;
            crossStates[stage, slot] = state;
            // An initial released sample establishes a baseline, but the first
            // press still matters for change-only virtual input streams.
            if (previous != state && (previous != 0 || pressed))
            {
                Append(new Row(timestamp, virt ? Stage.VirtualCrossWritten : Stage.PhysicalCross,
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
            Record(timestamp, Stage.ViiperRear, slot, RearBytePeak(payload.Slice(154, 64)),
                0, 64, source, sequence);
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

    internal void ObserveUsb(Stage stage, int slot, long timestamp, ReadOnlySpan<byte> block,
        WaveFormat format, int bufferedFrames, long frameOffset = 0)
    {
        if (format.Channels != 4 || format.BlockAlign <= 0) return;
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
            (int)Math.Round(right * 1000), length, bufferedFrames, frameOffset);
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
        }
    }

    internal void Save(string path)
    {
        Stop(Stopwatch.GetTimestamp());
        Array.Sort(rows, 0, count, System.Collections.Generic.Comparer<Row>.Create(
            (first, second) => first.Timestamp.CompareTo(second.Timestamp)));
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
        file.WriteLine(FormattableString.Invariant(
            $"# DS4Windows haptics timing, issue 164, format 1, duration_ms={Ms(endedAt):F3}, rows={count}, dropped={dropped}"));
        file.WriteLine("# Cross: A=pressed; physical B=Bluetooth. Virtual related_ms=queued time.");
        file.WriteLine("# VIIPER: A/B=motor bytes or A=signed rear peak (0-128, -1=missing); C=flags or frames; D=sidecar.");
        file.WriteLine("# USB audio: A/B=rear peaks (0-1000); C=frames; D=buffered frames; sequence=source frame offset for loopback.");
        file.WriteLine("# USB onset: A=first signal frame in block; B=sample rate. USB reset: C=discarded frames.");
        file.WriteLine("# USB buffered: A/B=capture/render sample rates; D=buffered frames; related_ms=callback start.");
        file.WriteLine("# USB HID: A/B=motor bytes; C=flags; D=Windows accepted; related_ms=write start.");
        file.WriteLine("# Bluetooth publication: A=rear peak (0-128); D=accepted by the parent ring API; related_ms=publish start.");
        file.WriteLine("ms,stage,controller,a,b,c,d,sequence,related_ms");
        for (int i = 0; i < count; i++)
        {
            Row row = rows[i];
            string related = row.RelatedTimestamp == 0 ? "" : FormattableString.Invariant($"{Ms(row.RelatedTimestamp):F3}");
            file.WriteLine(FormattableString.Invariant(
                $"{Ms(row.Timestamp):F3},{row.Stage},{row.Controller},{row.A},{row.B},{row.C},{row.D},{row.Sequence},{related}"));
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