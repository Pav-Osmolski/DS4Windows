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
    [DataRow(true, true, "96-120 ms")]
    [DataRow(false, true, "no sustained motion")]
    [DataRow(true, false, "no matching rear audio")]
    public void ApproximateOnsetRequiresAudioAndSustainedMotion(bool motion, bool sound, string expected)
    {
        long At(int ms) => Stopwatch.Frequency * ms / 1000;
        var trace = new HapticsTimingTrace(0, 500);
        trace.Record(At(950), HapticsTimingTrace.Stage.ProbeSource, 0, 1);
        if (sound) trace.Record(At(1000), HapticsTimingTrace.Stage.VirtualEndpoint, 0, 123, 123);
        for (int ms = 600; ms < 1500; ms += 4)
        {
            int signal = motion && ms >= 1096 ? (ms % 8 == 0 ? 500 : -500) : 0;
            trace.Record(At(ms), HapticsTimingTrace.Stage.ControllerMotion, 0, ms == 1032 ? 900 : signal);
        }
        trace.Stop(At(1500));
        StringAssert.Contains(trace.ProbeSummary(), expected);
    }
}
