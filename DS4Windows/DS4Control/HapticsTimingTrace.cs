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

// Temporary diagnostics for issue #164. Only numeric observations and
// selected controls are retained. No audio samples or encoded packets are saved.
internal sealed partial class HapticsTimingTrace
{
    internal const int DurationSeconds = 60;
    // Allow for both 1 kHz input traces, mixed socket events and loopback.
    private const int MaximumRows = 327680;
    internal const int ReturnSeconds = 8;
    internal int CaptureSeconds { get; }
    internal bool ObservingReturn => CaptureSeconds > DurationSeconds;
    private readonly long[] nextStickSample = new long[ControlService.MAX_DS4_CONTROLLER_COUNT];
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
        BluetoothLoopback, ViiperControlRead, ViiperControlWrite, SpeakerEncoded,
        SpeakerOutput, AudioControl, LeftStick, GameWindowThread, LoopbackWait, NativeCarrier, ViiperPlayback,
        PlaybackSession, PlaybackRecovery,
        ViiperUsbLevels, ViiperSentLevel, PlaybackMeter, PlaybackRoute, MainPlaybackSession,
        PhysicalPlaybackSession, PlaybackOpen, ViiperControlWindow, LoopbackReserve,
        LoopbackArrival, LoopbackRead, PlayoutDecision, ViiperControlPeak,
        ViiperControlBurst, MediaPressure, MediaReservation, PacerSpan, PacerWitness, StartupReserve,
        PhysicalPad, VirtualPadWritten, TouchMouse, ViiperUsbRequest, ViiperFirstBurst, BluetoothPadAccess,
    }

    private readonly record struct Row(long Timestamp, Stage Stage, int Controller,
        int A, int B, int C, int D, long Sequence, long RelatedTimestamp, int Pid = 0, int Thread = 0);

    private readonly int viiperRecoverySlot;
    private long? gripStall, speakerStall;
    private bool recoverySuspended;

    internal HapticsTimingTrace(long startedAt, int capacity = MaximumRows, int viiperRecoverySlot = -1,
        bool observeReturn = false)
    {
        this.startedAt = startedAt;
        this.viiperRecoverySlot = viiperRecoverySlot;
        CaptureSeconds = DurationSeconds + (observeReturn ? ReturnSeconds : 0);
        expiresAt = startedAt + Stopwatch.Frequency * CaptureSeconds;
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

    internal static HapticsTimingTrace Start(int experimentalSlot = -1, int viiperRecoverySlot = -1,
        bool observeReturn = false)
    {
        var trace = new HapticsTimingTrace(Stopwatch.GetTimestamp(), viiperRecoverySlot: viiperRecoverySlot,
            observeReturn: observeReturn);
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
                if (timing.ControlWindow is { } commands)
                    Append(new Row(read.Validated, Stage.ViiperControlWrite, slot + 1, unchecked((int)commands.Frame),
                        commands.Count, commands.LeadUs, commands.WriteUs, sequence, 0));
                if (read.PauseUs != 0)
                    Append(new Row(read.Validated, Stage.ViiperReadPause, slot + 1, read.PauseUs,
                        0, 0, 0, sequence, read.Start));
            }
            return action == 2;
        }
    }

    internal void ObserveControlRead(int slot, in ViiperReadTiming read, long sequence, bool media = false)
    {
        if (read.Start == 0 || (uint)slot >= ControlService.MAX_DS4_CONTROLLER_COUNT) return;
        Record(read.Validated, media ? Stage.ViiperSocketRead : Stage.ViiperControlRead, slot, unchecked((int)read.Frame),
            ViiperReadTiming.Us(read.Start, read.Header), ViiperReadTiming.Us(read.Header, read.Body),
            ViiperReadTiming.Us(read.Body, read.Validated), sequence, read.Start);
        if (read.PauseUs != 0)
            Record(read.Validated, Stage.ViiperReadPause, slot, read.PauseUs,
                sequence: sequence, relatedTimestamp: read.Start);
    }

    internal void ObserveStick(long timestamp, int slot, byte x, byte y)
    {
        if ((uint)slot >= nextStickSample.Length || timestamp < Volatile.Read(ref nextStickSample[slot])) return;
        Volatile.Write(ref nextStickSample[slot], timestamp + Stopwatch.Frequency / 50);
        Record(timestamp, Stage.LeftStick, slot, x, y);
    }

    internal static int SpeakerPeak(ReadOnlySpan<float> samples)
    {
        float peak = 0;
        foreach (float sample in samples) peak = Math.Max(peak, Math.Abs(sample));
        return float.IsFinite(peak) ? (int)Math.Round(Math.Min(peak, 1f) * 32767) : -1;
    }

    internal static bool TrySpeakerPacket(ReadOnlySpan<byte> report, out int id, out int target)
    {
        id = target = 0;
        if (report.Length < 13) return false;
        int offset;
        if (report[0] == 0x36) offset = 142;
        else if (report[0] == 0x35)
        {
            offset = report[3] == 6 ? 10 : 11;
            if (report[offset] == 0x92 && report[offset + 1] == 64) offset += 66;
        }
        else return false;
        if (report.Length < offset + 202 || report[offset] is not (0x93 or 0x96) || report[offset + 1] != 200)
            return false;
        id = unchecked((int)RearFingerprint(report.Slice(offset + 2, 200)));
        target = report[offset];
        return true;
    }

    internal static void ObserveOutput(long window, long start, long operation, ReadOnlySpan<byte> report)
    {
        if (report.IsEmpty) return;
        if (TrySpeakerPacket(report, out int id, out int target))
            HapticsTimingBridge.Record(window, start, Stage.SpeakerOutput, operation,
                id, target, report[0], report[3] == 6 ? report[9] : report[10]);
        int state = report[0] switch { 0x31 => 3, 0x36 => 13, _ => -1 };
        if (state < 0 || report.Length < state + 38) return;
        HapticsTimingBridge.Record(window, start, Stage.AudioControl, operation,
            report[0], report[state] | (report[state + 1] << 8),
            report[state + 5] | (report[state + 4] << 8),
            report[state + 7] | (report[state + 37] << 8) | (report[state + 9] << 16));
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
        else if (type == 0x83 && payload.Length >= 480 && (payload.Length - 476) % 4 == 0 &&
                 BinaryPrimitives.ReadUInt16LittleEndian(payload) == 474)
        {
            // The template can contain non-zero control data even during silence.
            ReadOnlySpan<byte> feedback = payload.Slice(2, 474);
            int rear = IsRearFrame(feedback) ? RearBytePeak(feedback.Slice(154, 64)) : -1;
            Record(timestamp, Stage.ViiperAtomicMedia, slot, rear, PcmPeak(payload.Slice(476)),
                (payload.Length - 476) / 4, source, sequence);
        }
    }

    internal static int PcmPeak(ReadOnlySpan<byte> pcm)
    {
        int peak = 0;
        for (int i = 0; i + 1 < pcm.Length; i += 2)
            peak = Math.Max(peak, Math.Abs((int)BinaryPrimitives.ReadInt16LittleEndian(pcm.Slice(i))));
        return peak;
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
            FlushInputWindows();
            Volatile.Write(ref stopped, true);
            if (bridgeCursor >= 0) HapticsTimingBridge.End(startedAt);
        }
    }

    // Called on the save worker after sealing the capture. Import only
    // numeric, bounded events from the same negotiated host clock.
    internal string ImportPlayback(int slot, Func<System.Text.Json.JsonElement> read)
    {
        if (!stopped || read == null) return "No paired playback history.";
        try
        {
            var snapshot = read();
            var playback = ViiperPlaybackHistory.Read(snapshot, startedAt, endedAt);
            foreach (var e in playback.Events)
                Append(new Row(e.Timestamp, Stage.ViiperPlayback, slot + 1, e.Kind, e.GapUs, 0, 0, e.Generation, 0));
            foreach (var req in playback.UsbRequests)
                Append(new Row(req.Timestamp, Stage.ViiperUsbRequest, slot + 1, req.Kind, 0, 0, 0, req.Generation, 0));
            foreach (var req in playback.FirstBurst)
                Append(new Row(req.Timestamp, Stage.ViiperFirstBurst, slot + 1, req.Kind, 0, 0, 0, req.Generation, 0));
            foreach (var window in playback.Controls)
            {
                Append(new Row(window.End, Stage.ViiperControlWindow, slot + 1,
                    window.Writes, window.Ordered, window.QueueUs, window.WriteUs, 0, window.Start));
                if (window.BurstAt > 0)
                    Append(new Row(window.BurstAt, Stage.ViiperControlBurst, slot + 1,
                        window.BurstCount, 0, 0, 0, 0, window.Start));
                if (window.QueuePeakAt > 0 && window.WritePeakAt > 0)
                {
                    Append(new Row(window.QueuePeakAt, Stage.ViiperControlPeak, slot + 1,
                        1, window.QueueUs, 0, 0, 0, window.Start));
                    Append(new Row(window.WritePeakAt, Stage.ViiperControlPeak, slot + 1,
                        2, window.WriteUs, 0, 0, 0, window.Start));
                }
            }
            foreach (var level in playback.Levels)
                Append(new Row(level.At, level.Count == 0 ? Stage.ViiperSentLevel : Stage.ViiperUsbLevels,
                    slot + 1, level.Front, level.Rear, level.Count, 0, level.Id, level.Start));
            return playback.Summary;
        }
        catch (Exception ex)
        {
            // An unavailable/restarting broker must never prevent saving the trace.
            return $"Playback history unavailable ({ex.GetType().Name}).";
        }
    }

    internal string PlaybackSessionSummary(int slot)
    {
        var source = sealedEvents ?? rows.Take(count).ToList();
        var captures = source.Where(row => row.Controller == slot + 1 &&
                row.Stage is Stage.PlaybackSession or Stage.PlaybackRecovery).ToList();
        if (captures.Count == 0) return "No playback session observations.";
        var gamePids = source
            .Where(row => row.Stage == Stage.GameCpu).Select(row => row.Sequence).ToHashSet();
        var clients = captures.Where(row => row.Stage == Stage.PlaybackSession && row.A > 0 &&
                row.B == (int)PlaybackSessions.Kind.Active)
            .GroupBy(row => row.A).OrderByDescending(g => g.Count()).Take(8)
            .Select(g => $"PID {g.Key}{(gamePids.Contains(g.Key) ? " (game)" : g.Key == Environment.ProcessId ? " (DS4Windows)" : "")}={g.Count()}");
        var decisions = captures.Where(row => row.Stage == Stage.PlaybackRecovery)
            .GroupBy(row => (row.A, row.B)).Take(12)
            .Select(g => $"{(VirtualPlaybackMonitor.Action)g.Key.B}" +
                (g.Key.A > 0 ? $" PID {g.Key.A}" : "") + (g.Count() > 1 ? $" x{g.Count()}" : ""));
        return $"Virtual playback session starts observed: {string.Join(", ", clients.DefaultIfEmpty("none"))}. " +
            $"Recovery ({VirtualPlaybackMonitor.Configured}): {string.Join(", ", decisions.DefaultIfEmpty("none"))}.";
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
        file.WriteLine("# GameWindowThread: A=foreground window thread ID, B=System.Diagnostics.ThreadState, C=ThreadWaitReason when waiting (-1 otherwise), sequence=PID. This may differ from the render thread.");
        file.WriteLine("# LoopbackWait: A/B=source frames before/after waiting, C=elapsed us, D=remaining us to scheduled send (0 if overdue), related_ms=wait start.");
        file.WriteLine("# ProbeSource: A=burst index, B=sample rate, C=frames, sequence=sample offset. VirtualEndpoint: A/B=rear peaks, C=frames, D=first active sample frame.");
        file.WriteLine("# RearQueue: A=rear depth before selection, B=duplicate silent blocks bypassed, C=real block, D=experiment active, related_ms=enqueue time. BluetoothPresented C is speaker depth.");
        file.WriteLine("# MediaHeader: accepted HID report id, byte 9, mode, media counter. Sequence joins HidSubmit by PID.");
        file.WriteLine("# GripOutput: A=peak at accepted native Bluetooth write. This is not a radio acknowledgment.");
        file.WriteLine("# BluetoothLoopback: A=source frames consumed (0=carrier), B=buffered frames, C=recent PCM, D=admitted, sequence=interpolated frames added for a short read, related_ms=frame preparation.");
        file.WriteLine("# SpeakerEncoded: A/B=source/processed peaks (0-32767), C=Opus fingerprint, D=admitted. Sequence is the source frame QPC. related_ms=encode start.");
        file.WriteLine("# SpeakerOutput: A=Opus fingerprint, B=destination, C=report, D=counter. Match repeated packets in order. Sequence joins HidSubmit by PID.");
        file.WriteLine("# AudioControl: A=report, B=flags 0/1, C=speaker/headphone level, D=route/gain/power (low byte first, gated by flags). Sequence joins HidSubmit by PID.");
        file.WriteLine("# LeftStick: A/B=raw X/Y sampled at most 50 times per second.");
        file.WriteLine("# ViiperControlRead: same units as ViiperSocketRead for native commands.");
        file.WriteLine("# ViiperControlWindow: A=total control writes, B=ordered writes, C=max queue us, D=max socket write us. related_ms to ms spans a completed VIIPER window under 250 ms.");
        file.WriteLine("# LoopbackArrival: A=queued before append, B=incoming, C=queued after append, D=discarded frames including input truncation. Timestamp under the ring lock.");
        file.WriteLine("# LoopbackRead: A/B=locked queue before/after read, C=consumed, D=interpolated frames, A-B-C=trimmed before read, sequence=us to next scheduled send (0 if absent or overdue).");
        file.WriteLine("# StartupReserve: A=state (0 waiting, 1 measuring, 2 filling, 3 recovered, 4 limit, 5 cancelled, 6 normal), B=last median, C=trigger level (-1 none), D=fill request duration in ms, sequence=rate request published.");
        file.WriteLine("# PlayoutDecision: A/B=previous/new depth, C=recent activity (1 speaker, 2 grips), D=Auto reduction deferred, sequence=selection (0 Auto). See MediaHeader for actual output.");
        file.WriteLine("# ViiperControlBurst: A=peak completed control writes in trailing 10667 us (64 means 64+), timestamp=first peak, related_ms=window start.");
        file.WriteLine("# MediaPressure: sequence=0x36 operation, A=pending HID writes, B=pending native carriers, C=oldest pending age us, D=media priority enabled.");
        file.WriteLine("# PacerSpan: isolated helper intervals >=4 ms. related_ms=start, ms=end. A=phase, B=elapsed us, C=planned us (-1 if unspecified), D=helper-wide GC pause delta us.");
        file.WriteLine("# Pacer phase: " + string.Join(", ", Enum.GetValues<InputDevices.DualSensePacerTiming.Phase>().Select(p => $"{(int)p}={p}")));
        file.WriteLine("# PacerWitness: command receiver during a slow presenter interval. related_ms=phase start. A=message kind, B=phase age us, C=oldest media event (1 signalled, 0 pending, -1 absent, -2 unavailable), D=pending writes. Sequence joins HidSubmit by PID. Samples bound signal time, not radio delivery.");
        file.WriteLine("# MediaReservation: A=native queue length, related_ms=reserved V5 deadline. At most one decision per deadline.");
        if (ObservingReturn)
            file.WriteLine($"# Temporary Bluetooth depth expires at {DurationSeconds * 1000} ms. Compare actual MediaHeader rows before and after this boundary.");
        file.WriteLine("# ViiperControlPeak: completion of window maximum, A=1 queue or 2 socket write, B=duration us, related_ms=window start.");
        file.WriteLine("# LoopbackReserve: A=queued source frames, B=nominal reserve, C=rate trim (ppm), D=actual WDL request. Only during protective trim.");
        file.WriteLine("# ViiperControlWrite: A=slowest control wire sequence, B=count since previous timed media, C=us from that write start to media preparation, D=write us. Sequence joins carrying ViiperMediaAge.");
        file.WriteLine("# ViiperMediaAge: A=original type, B=VIIPER queue us, C=packet preparation start to validated read us, D=0 fresh, 1 would skip, 2 skipped, 3 recovery suspended. Sequence joins VIIPER events.");
        file.WriteLine("# ViiperSocketRead: A=wire sequence, B=header wait us (includes idle), C=payload read us, D=validation us, related_ms=read start, ms=validation end.");
        file.WriteLine("# ViiperSocketWrite: preceding timed packet, join by controller and A=wire sequence, B=preparation us, C=socket write us. Timestamp and sequence belong to the carrying packet.");
        file.WriteLine("# ViiperReadPause: A=process GC pause increment us across read. A pending read can overlap normal idle time.");
        file.WriteLine("# ViiperPlayback: A=1 start/reselect, 2 stop, 3 pipe reset, 4 first transfer, 5 transfer gap >=40ms. B=gap us. Sequence=media generation.");
        file.WriteLine("# PlaybackSession: A=PID, B=0 initial, 1 active, 2 inactive, 3 expired, 4 disconnected, 5 exclusive, 6 removed, 7 observation error. C=session, D=USB/IP port.");
        file.WriteLine("# ViiperUsbLevels: A=front, B=rear absolute PCM16 peaks before gain. C=transfers, sequence=generation. related_ms to ms bounds each of the last 128 buckets (up to 250 ms).");
        file.WriteLine("# ViiperSentLevel: A=front PCM16 peak on successful send, sequence=unsigned wire frame (last 64). Match ViiperSocketRead A then its sequence to ViiperAtomicMedia B=received front peak.");
        file.WriteLine("# MainPlaybackSession and PhysicalPlaybackSession: same fields as PlaybackSession for the Windows output and physical USB pad. PlaybackMeter: A=PID, B=0 main, 1 virtual, 2 physical, C=peak per 10000 (-1 unavailable), D=active session count (-1 endpoint unavailable), sequence=port.");
        file.WriteLine("# PlaybackOpen: A=1 USB, 0 Bluetooth. B=monitor to endpoint us, C=endpoint to sessions us, D=first session lookup HRESULT (0 none), sequence=port, related=session-ready time.");
        file.WriteLine("# PlaybackRecovery: 14 rapid Windows playback cycles (observation only), 1 matching VIIPER interface cycles, 10 corroborated interruption.");
        file.WriteLine("# PlaybackRoute: A=0 unavailable, 1 default, 2 selected output. B=port, C=elapsed ms from monitor start. PlaybackRecovery: A=PID, B=0 watching, 1 confirmed, 2 holding, 3 quiet, 4 timeout, 5 exclusive, 6 process exit, 7 failure, 8 retired, 9 unavailable, 10 sustained restarts with feedback stall. C=client cycles, D=VIIPER streak, mode or error. Sequence=port.");
        file.WriteLine("# NativeCarrier: A=HID report id (49 standalone, 54 combined), B=pending writes, C=standalone threshold. Sequence joins HidSubmit.");
        file.WriteLine("# ViiperCommandWait: related_ms=when the reader started waiting for native command space.");
        file.WriteLine("# ProbeFailure: A=playback step, B=HRESULT. ProbeSource marks generation, not physical onset.");
        file.WriteLine("# ControllerMode: A=initial battery %, B=virtual USB/IP audio endpoint assigned, C=1 gamepad-only test.");
        file.WriteLine("# ViiperFirstBurst: retained first burst context only, do not add to USB request counts. Same kinds as ViiperUsbRequest plus 6=reselect active, 7=reselect inactive.");
        file.WriteLine("# BluetoothPadAccess: A=foreground playback PID, B=0 unknown, 1 not observed, 2 physical HID open. C=early protection, D=retained hiding available, sequence=virtual port.");
        file.WriteLine("# ViiperUsbRequest: A=host request (1=start, 2=stop, 3=clear halt, 4=configuration, 5=disconnect), sequence=generation.");
        file.WriteLine("# PhysicalPad/VirtualPadWritten: 20 ms windows, ms=first report, related_ms=last. A=reports, B=changed controls, C=changes excluding stick centre +/-12 and triggers below 8. Excludes sensors, clocks and touch coordinates. Virtual means written to VIIPER.");
        file.WriteLine("# D=activity flags seen (1 buttons/D-pad, 2 sticks, 4 triggers, 8 touch, 16 near-neutral offset). sequence=touch mode (-1 virtual, 0 none, 1 mouse, 2 controls, 3 mouse joystick, 4 absolute mouse, 5 passthru).");
        file.WriteLine("# TouchMouse: 20 ms windows, ms=first dispatch, related_ms=last. A=relative, B=absolute move calls to mouse handler. Does not prove game receipt.");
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
