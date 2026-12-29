using System.Diagnostics;
using DS4Windows.InputDevices;
using NAudio.Wave;

namespace DS4Windows.Tests;

[TestClass]
[DoNotParallelize]
public class HapticsExperimentTests
{
    [TestMethod]
    [DataRow(false, 0, 0)]
    [DataRow(true, 4, 37)]
    public void FourSilentBlocksBeforeHit(bool fast, int expectedSkip, int expectedSample)
    {
        using var source = DualSenseRealtimeHapticsSharedRing.CreateOwner("Issue164-" + Guid.NewGuid(), 8);
        using var writer = DualSenseRealtimeHapticsSharedRing.OpenConsumer(source.MapName,
            source.SpaceAvailableName, source.StopRequestedName, source.Capacity);
        byte[] report = Enumerable.Repeat((byte)123, 547).ToArray();
        long now = Stopwatch.GetTimestamp();
        long window = fast ? now : 0;
        void Publish(int sample)
        {
            byte[] block = new byte[64];
            block[63] = (byte)sample;
            Assert.IsTrue(source.Publish(block, 0, 1, long.MaxValue, now, window));
        }
        Publish(0);
        Assert.IsTrue(writer.PrepareForPresentation(report, now, fast));
        writer.CommitPrepared();
        foreach (int x in new[] { 0, 0, 0, 0, 37, 0, 38 }) Publish(x);
        Assert.IsFalse(writer.IsExperimentActive(0));
        Assert.IsFalse(writer.IsExperimentActive(now + 1));
        Assert.AreEqual(fast, writer.IsExperimentActive(now));
        source.DerivedAudioMode = AudioHapticsMode.Mix;
        Assert.IsFalse(writer.IsExperimentActive(now));
        source.DerivedAudioMode = null;
        Assert.IsTrue(writer.PrepareForPresentation(report, now + Stopwatch.Frequency / 25, fast));
        Assert.AreEqual(expectedSkip, writer.BypassedSilence);
        Assert.AreEqual((byte)expectedSample, report[141]);
        Assert.IsTrue(report[..76].All(x => x == 123) && report[142..].All(x => x == 123));
        long pending = writer.PreparedSequence;
        Assert.IsTrue(writer.PrepareForPresentation(report, now + Stopwatch.Frequency / 20, fast));
        Assert.AreEqual(pending, writer.PreparedSequence);
        writer.CommitPrepared();
        var remaining = new List<byte>();
        while (writer.PrepareForPresentation(report, now + Stopwatch.Frequency / 20, fast))
        {
            remaining.Add(report[141]);
            writer.CommitPrepared();
        }
        CollectionAssert.AreEqual(fast ? new byte[] { 0, 38 } : new byte[] { 0, 0, 0, 37, 0, 38 }, remaining);
        Assert.AreEqual(0L, writer.RetiredBlocks);
    }

    [TestMethod]
    public void QuietTailCannotCrossGenerationOrSkipRetry()
    {
        using var ring = DualSenseRealtimeHapticsSharedRing.CreateOwner("Issue164-" + Guid.NewGuid(), 8);
        long now = Stopwatch.GetTimestamp();
        byte[] report = new byte[547];
        void Publish(int generation) => ring.Publish(new byte[64], 0, generation, long.MaxValue, now);
        Publish(1);
        Assert.IsTrue(ring.PrepareForPresentation(report, now, true));
        ring.CommitPrepared();
        Publish(1);
        Assert.IsTrue(ring.PrepareForPresentation(report, now, true));
        Publish(1);
        Publish(2);
        Assert.IsTrue(ring.PrepareForPresentation(report, now, true));
        Assert.AreEqual(2L, ring.PreparedSequence);
        ring.CommitPrepared();
        Assert.IsTrue(ring.PrepareForPresentation(report, now, true));
        Assert.AreEqual(3L, ring.PreparedSequence);
        ring.CommitPrepared();
        Assert.IsFalse(ring.PrepareForPresentation(report, now, true));
        Assert.AreEqual(1, ring.Count);
    }

    [TestMethod]
    [DataRow(16)]
    [DataRow(24)]
    [DataRow(32)]
    [DataRow(0)]
    public void ProbeRendersNativePacketsWithSilentFrontAndThreeHits(int bits)
    {
        const int rate = 48000;
        var format = bits == 0 ? DualSenseUsbHapticsPlayback.Standard(new WaveFormatExtensible(rate, 32, 4))
            : new WaveFormat(rate, bits, 4);
        DualSenseUsbHapticsPlayback.Validate(format);
        var trace = new HapticsTimingTrace(Stopwatch.GetTimestamp(), 10);
        var source = new HapticsDiagnosticRun.PulseSource(format, trace, 0);
        const int chunk = 727;
        var samples = new float[chunk * 4];
        var bytes = new byte[chunk * format.BlockAlign];
        int total = 0;
        var hits = new HashSet<int>();
        int n;
        while ((n = source.Render(samples, bytes, format, chunk)) != 0)
        {
            for (int j = 0; j < n; j++, total++)
            {
                var frame = bytes.AsSpan(j * format.BlockAlign, format.BlockAlign);
                int stride = format.BlockAlign / 4;
                if (frame[..(stride * 2)].ContainsAnyExcept((byte)0)) Assert.Fail("Front output changed.");
                float left = DualSenseUsbHapticsPlayback.ReadSample(frame[(stride * 2)..], format);
                float right = DualSenseUsbHapticsPlayback.ReadSample(frame[(stride * 3)..], format);
                if (left != right || Math.Abs(left - samples[j * 4 + 2]) > 0.00004f) Assert.Fail("Rear format mismatch.");
                if (left > 0.2) hits.Add(total / rate);
            }
        }
        Assert.AreEqual(rate * 8, total);
        CollectionAssert.AreEquivalent(new[] { 1, 3, 5 }, hits.ToArray());
    }

    [TestMethod]
    public void ProbeRejectsStereoAndOmitsPrivateExceptionText()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() =>
            DualSenseUsbHapticsPlayback.Validate(new WaveFormat(48000, 16, 2)));
        string detail = HapticsDiagnosticRun.Failure("Initialize", new InvalidOperationException("personal path"));
        StringAssert.Contains(detail, "Initialize failed (InvalidOperationException, 0x");
        Assert.IsFalse(detail.Contains("personal"));
    }

    [TestMethod]
    public void GameOverrideReturnsToCurrentSettingsWhileTraceKeepsRecording()
    {
        using var owner = DualSenseRealtimeHapticsSharedRing.CreateOwner("Issue164-" + Guid.NewGuid(), 8);
        using var writer = DualSenseRealtimeHapticsSharedRing.OpenConsumer(owner.MapName,
            owner.SpaceAvailableName, owner.StopRequestedName, owner.Capacity);
        long start = Stopwatch.Frequency;
        long boundary = start + 60 * Stopwatch.Frequency;
        var trace = new HapticsTimingTrace(start, 16, observeReturn: true);
        Assert.AreEqual(68, trace.CaptureSeconds);
        Assert.AreEqual(60, new HapticsTimingTrace(start, 1).CaptureSeconds);
        owner.SetPlaybackPolicy(64, true);
        owner.SelectPlayout(start, 80);
        Assert.AreEqual((byte)64, writer.PlayoutDepth(start, start - 1));
        Assert.AreEqual((byte)80, writer.PlayoutDepth(start, start));
        Assert.AreEqual((byte)80, writer.PlayoutDepth(start, boundary - 1));
        Assert.AreEqual((byte)64, writer.PlayoutDepth(start, boundary));
        owner.SetPlaybackPolicy(96, false);
        Assert.AreEqual((byte)96, writer.PlayoutDepth(start, boundary + 1));
        Assert.AreEqual((byte)96, writer.PlayoutDepth(0, start + 1));
        Assert.AreEqual((byte)96, writer.PlayoutDepth(start + 1, start + 2));
        trace.Record(boundary, HapticsTimingTrace.Stage.BluetoothControllerBuffer, 0, 42);
        trace.Record(boundary + 8 * Stopwatch.Frequency, HapticsTimingTrace.Stage.BluetoothControllerBuffer, 0, 43);
        trace.Stop(boundary + 10 * Stopwatch.Frequency);
        using var text = new System.IO.StringWriter();
        trace.Write(text);
        StringAssert.Contains(text.ToString(), ",BluetoothControllerBuffer,1,42,");
        Assert.IsFalse(text.ToString().Contains(",BluetoothControllerBuffer,1,43,"));
    }

    [TestMethod]
    public void PlayoutIsLocalToOneWriterAndOneCapture()
    {
        using var sender = DualSenseRealtimeHapticsSharedRing.CreateOwner("Issue164-" + Guid.NewGuid(), 8);
        using var receiver = DualSenseRealtimeHapticsSharedRing.OpenConsumer(sender.MapName,
            sender.SpaceAvailableName, sender.StopRequestedName, sender.Capacity);
        using var other = DualSenseRealtimeHapticsSharedRing.CreateOwner("Issue164-" + Guid.NewGuid(), 8);
        const long window = 1234567890;
        CollectionAssert.AreEqual(new byte[] {128, 96, 80, 64, 48, 32, 128}, HapticsPlayout.Sweep(true));
        CollectionAssert.AreEqual(new byte[] {128}, HapticsPlayout.Sweep(false));
        foreach (byte depth in HapticsPlayout.Sweep(true))
        {
            sender.SelectPlayout(window, depth);
            Assert.AreEqual(depth, receiver.PlayoutDepth(window));
            Assert.AreEqual((byte)128, receiver.PlayoutDepth(0));
            Assert.AreEqual((byte)128, receiver.PlayoutDepth(window + 1));
            Assert.AreEqual((byte)128, other.PlayoutDepth(window));
            Assert.IsFalse(receiver.IsExperimentActive(window));
        }
        sender.SelectPlayout(window, 31);
        Assert.AreEqual((byte)128, receiver.PlayoutDepth(window));
    }

    [TestMethod]
    [DataRow(false, false, "1/1 measured")]
    [DataRow(true, false, "0/1 measured")]
    [DataRow(false, true, "0/1 measured")]
    public void MotionEstimatorHandlesClockWrapBatchingAndRejectsGaps(bool gap, bool moving, string expected)
    {
        long At(int ms) => Stopwatch.Frequency * ms / 1000;
        var trace = new HapticsTimingTrace(0, 500);
        trace.Record(At(950), HapticsTimingTrace.Stage.ProbeSource, 0, 1);
        trace.Record(At(1000), HapticsTimingTrace.Stage.VirtualEndpoint, 0, 123, 123);
        trace.Record(At(1004), HapticsTimingTrace.Stage.UsbRenderPull, 0, 123, 123);
        for (int ms = 600; ms < 1500; ms += 4)
        {
            if (gap && ms >= 1070 && ms < 1160) continue;
            int signal = moving || ms >= 1096 ? (ms % 8 == 0 ? 700 : -700) : 0;
            trace.Record(At((ms + 15) / 16 * 16), HapticsTimingTrace.Stage.ControllerMotion, 0,
                signal, sequence: unchecked((uint)((ms - 1048) * 3000)));
        }
        trace.Stop(At(1510));
        var measured = trace.Analyze("example", false, 128, default, false);
        StringAssert.Contains(measured.Summary, expected);
        if (!gap && !moving) StringAssert.Contains(measured.Summary, "92.0 ms");
    }

    [TestMethod]
    [DataRow(1050, false, "1/1 measured")]
    [DataRow(1600, false, "0/1 measured")]
    [DataRow(1050, true, "0/2 measured")]
    public void DelayedGripIsMeasuredWithoutBorrowingTheNextPulse(int onset, bool nextPulse, string expected)
    {
        long At(int ms) => Stopwatch.Frequency * ms / 1000;
        var trace = new HapticsTimingTrace(0, 800);
        trace.Record(At(950), HapticsTimingTrace.Stage.ProbeSource, 0, 1);
        trace.Record(At(1000), HapticsTimingTrace.Stage.VirtualEndpoint, 0, 100);
        trace.Record(At(1680), HapticsTimingTrace.Stage.ViiperRear, 0, 30);
        trace.Record(At(1690), HapticsTimingTrace.Stage.MediaHeader, 0, 0x36, 128, 254, 1);
        trace.Record(At(1690), HapticsTimingTrace.Stage.GripOutput, 0, 30);
        if (nextPulse) trace.Record(At(1970), HapticsTimingTrace.Stage.ProbeSource, 0, 2);
        for (int ms = 600; ms < 2800; ms += 4)
        {
            int signal = ms < 1000 + onset ? 0 : (ms % 8 == 0 ? 700 : -700);
            trace.Record(At(ms), HapticsTimingTrace.Stage.ControllerMotion, 0, signal, sequence: ms * 3000);
        }
        var result = trace.Analyze("delayed", true, 128, default, false);
        StringAssert.Contains(result.Summary, expected);
        StringAssert.Contains(result.Details, "median 680.0 ms");
        if (expected.StartsWith("1")) StringAssert.Contains(result.Details, "output 690.0 ms");
    }

    [TestMethod]
    public void BacklogIsFlaggedEvenWithSuccessfulWritesAndNoMissingPackets()
    {
        var trace = new HapticsTimingTrace(0, 10);
        long tick = Stopwatch.Frequency / 1000;
        trace.Record(200 * tick, HapticsTimingTrace.Stage.MediaHeader, 0, 0x36, 128, 254, 1);
        trace.Record(200 * tick, HapticsTimingTrace.Stage.RearQueue, 0, 13, 0, 1, relatedTimestamp: 75 * tick);
        trace.Record(201 * tick, HapticsTimingTrace.Stage.BluetoothControllerBuffer, 0, 100);
        var result = trace.Analyze("loaded", true, 128, default, false);
        Assert.IsFalse(result.StopSweep);
        StringAssert.Contains(result.Summary, "review timing");
        StringAssert.Contains(result.Details, "median 125.0 ms");
        StringAssert.Contains(result.Details, "median 100.0, zero samples 0");
    }

    [TestMethod]
    public void ComparisonRejectsWrongWireDepthAndPreservesFailureReport()
    {
        var trace = new HapticsTimingTrace(0, 10);
        trace.Record(1, HapticsTimingTrace.Stage.MediaHeader, 0, 0x36, 128, 254, 255);
        trace.Record(2, HapticsTimingTrace.Stage.MediaHeader, 0, 0x36, 128, 254, 0);
        trace.Stop(3);
        var result = trace.Analyze("run-test", true, 64, default, false);
        Assert.IsTrue(result.StopSweep);
        StringAssert.Contains(result.Csv, "unverified depth");
        var error = trace.Analyze("run-bad", true, 128, new(0,0,1,1), false);
        Assert.IsTrue(error.StopSweep);
        StringAssert.Contains(error.Details, "Counter breaks: 0");
        string folder = Directory.CreateTempSubdirectory().FullName;
        try
        {
            HapticsPlayout.WriteReport(folder, new[] { result });
            HapticsPlayout.WriteReport(folder, new[] { result, error });
            using var zip = System.IO.Compression.ZipFile.OpenRead(HapticsDiagnosticRun.Export(folder));
            using var file = new StreamReader(zip.GetEntry("comparison.csv").Open());
            var lines = file.ReadToEnd().TrimEnd().Split('\n');
            Assert.AreEqual(3, lines.Length);
            Assert.IsTrue(lines.All(l => l.Split(',').Length == lines[0].Split(',').Length));
        }
        finally { File.Delete(folder + ".zip"); Directory.Delete(folder, true); }
    }

    [TestMethod]
    [DataRow(true, true, "96-120 ms")]
    [DataRow(false, true, "no sustained motion")]
    [DataRow(true, false, "no matching rear audio")]
    public void ApproximateOnsetRequiresAudioAndSustainedMotion(bool motion, bool sound, string expected)
    {
        long At(int ms) => Stopwatch.Frequency * ms / 1000;
        var trace = new HapticsTimingTrace(0, 500);
        trace.Record(At(950), HapticsTimingTrace.Stage.ProbeSource, 0, 1);
        if (sound) trace.Record(At(1000), HapticsTimingTrace.Stage.VirtualEndpoint, 0, 123, 123);
        trace.Record(At(1004), HapticsTimingTrace.Stage.UsbRenderPull, 0, 123, 123);
        for (int ms = 600; ms < 1500; ms += 4)
        {
            int signal = motion && ms >= 1096 ? (ms % 8 == 0 ? 500 : -500) : 0;
            trace.Record(At(ms), HapticsTimingTrace.Stage.ControllerMotion, 0, ms == 1032 ? 900 : signal);
        }
        trace.Stop(At(1500));
        StringAssert.Contains(trace.ProbeSummary(), expected);
    }
}
