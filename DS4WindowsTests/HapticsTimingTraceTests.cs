using System;
using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NAudio.Wave;

namespace DS4Windows.Tests;

[TestClass]
public sealed class HapticsTimingTraceTests
{
    [TestMethod]
    [DataRow("PBZ", true)]
    [DataRow("Returnal-Win64-Shipping", true)]
    [DataRow("Deathloop", true)]
    [DataRow("DEATHLOOP", true)]
    [DataRow("DeathloopLauncher", false)]
    [DataRow("explorer", false)]
    public void GameSamplingRecognisesOnlySupportedGameNames(string name, bool expected) =>
        Assert.AreEqual(expected, HapticsSystemTelemetry.IsKnownGame(name));

    [TestMethod]
    [DataRow(0x36, 142, 0x93)]
    [DataRow(0x36, 142, 0x96)]
    [DataRow(0x35, 11, 0x93)]
    [DataRow(0x35, 76, 0x96)]
    public void SpeakerIdentityExcludesControlAndGripData(int reportId, int offset, int target)
    {
        byte[] report = new byte[398];
        report[0] = (byte)reportId;
        report[3] = (byte)(offset == 76 ? 6 : 7);
        if (offset == 76) { report[10] = 0x92; report[11] = 64; }
        report[offset] = (byte)target;
        report[offset + 1] = 200;
        report[offset + 201] = 42;
        Assert.IsTrue(HapticsTimingTrace.TrySpeakerPacket(report, out int id, out int dest));
        Assert.AreEqual(target, dest);
        Assert.AreEqual(unchecked((int)HapticsTimingTrace.RearFingerprint(report.AsSpan(offset + 2, 200))), id);
        report[1]++;
        Assert.IsTrue(HapticsTimingTrace.TrySpeakerPacket(report, out int same, out _));
        Assert.AreEqual(id, same);
        report[offset + 201]++;
        Assert.IsTrue(HapticsTimingTrace.TrySpeakerPacket(report, out int changed, out _));
        Assert.AreNotEqual(id, changed);
        Assert.IsFalse(HapticsTimingTrace.TrySpeakerPacket(report.AsSpan(0, offset + 201), out _, out _));
        report[offset + 1]--;
        Assert.IsFalse(HapticsTimingTrace.TrySpeakerPacket(report, out _, out _));
    }

    [TestMethod]
    public void SpeakerLevelsAndStickActivityAreBounded()
    {
        Assert.AreEqual(0, HapticsTimingTrace.SpeakerPeak([0, 0]));
        Assert.AreEqual(32767, HapticsTimingTrace.SpeakerPeak([0.4f, -1.7f]));
        Assert.AreEqual(16384, HapticsTimingTrace.SpeakerPeak([-0.5f, 0.24f]));
        Assert.AreEqual(-1, HapticsTimingTrace.SpeakerPeak([float.NaN]));
        long tick = Stopwatch.Frequency / 1000;
        var trace = new HapticsTimingTrace(tick, 10);
        trace.ObserveStick(2 * tick, 0, 128, 127);
        trace.ObserveStick(3 * tick, 0, 255, 128);
        trace.ObserveStick(23 * tick, 0, 210, 150);
        trace.Stop(30 * tick);
        using var rows = new StringWriter();
        trace.Write(rows);
        StringAssert.Contains(rows.ToString(), ",LeftStick,1,128,127,");
        StringAssert.Contains(rows.ToString(), ",LeftStick,1,210,150,");
        Assert.IsFalse(rows.ToString().Contains(",LeftStick,1,255,128,"));
    }

    [TestMethod]
    public void ReturnalCircleEdgesHaveIndependentPhysicalAndVirtualTimestamps()
    {
        var trace = new HapticsTimingTrace(100, capacity: 8);
        trace.ObserveButton(false, 0, true, 101);
        trace.ObserveButton(false, 0, true, 102, bluetooth: 1, circle: true);
        trace.ObserveButton(false, 0, true, 103, bluetooth: 1, circle: true);
        trace.ObserveButton(true, 0, true, 104, sequence: 9, relatedTimestamp: 103, circle: true);
        trace.ObserveButton(false, 0, false, 105, bluetooth: 1, circle: true);
        trace.Stop(106);
        string[] lines = ToLines(trace);
        StringAssert.Contains(lines[0], "rows=4, dropped=0");
        Assert.AreEqual("PhysicalCircle,1,1,1,0,0,0,", WithoutTimestamp(lines[^3]));
        StringAssert.StartsWith(WithoutTimestamp(lines[^2]), "VirtualCircleWritten,1,1,0,0,0,9,");
        Assert.AreEqual("PhysicalCircle,1,0,1,0,0,0,", WithoutTimestamp(lines[^1]));
    }

    [TestMethod]
    public void ObservesCrossEdgesIndependentlyAndBoundsCapture()
    {
        var trace = new HapticsTimingTrace(100, capacity: 3);
        trace.ObserveButton(false, 0, false, 100);
        trace.ObserveButton(false, 0, true, 101);
        trace.ObserveButton(false, 0, true, 102);
        trace.ObserveButton(true, 0, true, 103, sequence: 42, relatedTimestamp: 101);
        trace.ObserveButton(false, 0, false, 104);
        trace.ObserveButton(true, 0, false, 105);
        long expiresAt = 100 + Stopwatch.Frequency * HapticsTimingTrace.DurationSeconds;
        trace.ObserveButton(false, 0, true, expiresAt);
        trace.Stop(expiresAt + 1000);
        trace.Record(106, HapticsTimingTrace.Stage.UsbBuffered, 0);

        string[] lines = ToLines(trace);
        StringAssert.Contains(lines[0], "duration_ms=60000.000, rows=3, dropped=1");
        Assert.AreEqual("PhysicalCross,1,1,0,0,0,0,", WithoutTimestamp(lines[^3]));
        StringAssert.StartsWith(WithoutTimestamp(lines[^2]), "VirtualCrossWritten,1,1,0,0,0,42,");
        Assert.AreEqual("PhysicalCross,1,0,0,0,0,0,", WithoutTimestamp(lines[^1]));
    }

    [TestMethod]
    [DataRow(16)]
    [DataRow(24)]
    [DataRow(32)]
    [DataRow(0)]
    public void UsbObservesOnlyRearPeaksAndTheirFirstFrame(int pcmBits)
    {
        WaveFormat format = pcmBits == 0
            ? WaveFormat.CreateIeeeFloatWaveFormat(48000, 4)
            : new WaveFormat(48000, pcmBits, 4);
        int sampleBytes = format.BitsPerSample / 8;
        var frames = new byte[format.BlockAlign * 2];
        SetSample(frames.AsSpan(0, sampleBytes), pcmBits, .875f);
        SetSample(frames.AsSpan(sampleBytes, sampleBytes), pcmBits, -.75f);
        SetSample(frames.AsSpan(format.BlockAlign + sampleBytes * 2, sampleBytes), pcmBits, -.25f);
        SetSample(frames.AsSpan(format.BlockAlign + sampleBytes * 3, sampleBytes), pcmBits, .5f);

        var trace = new HapticsTimingTrace(100);
        trace.ObserveUsb(HapticsTimingTrace.Stage.UsbLoopback, 1, 105, frames, format, 960, 512);
        trace.Stop(106);

        string[] lines = ToLines(trace);
        Assert.AreEqual("UsbLoopback,2,250,500,2,960,512,", WithoutTimestamp(lines[^2]));
        Assert.AreEqual("UsbLoopbackOnset,2,1,48000,0,0,512,", WithoutTimestamp(lines[^1]));
    }

    [TestMethod]
    public void AtomicFeedbackReportsIndependentRearAndFrontPeaksAndFrameCount()
    {
        var packet = new byte[476 + 480 * 4];
        BinaryPrimitives.WriteUInt16LittleEndian(packet, 474);
        packet[2 + 76] = 0x36;
        packet[2 + 152] = 0x92;
        packet[2 + 153] = 64;
        packet[2 + 154] = 0x80;
        packet.AsSpan(476).Fill(0xff);

        var trace = new HapticsTimingTrace(100);
        trace.ObserveViiper(0, 0x83, packet, 105, 21, true);
        trace.ObserveViiper(0, 0x84, packet.AsSpan(2, 474), 106, 22, false);
        trace.Stop(107);

        string[] lines = ToLines(trace);
        // 0xffff in the stereo tail is signed PCM -1, independent of the rear peak.
        Assert.AreEqual("ViiperAtomicMedia,1,128,1,480,1,21,", WithoutTimestamp(lines[^2]));
        int fingerprint = unchecked((int)HapticsTimingTrace.RearFingerprint(packet.AsSpan(156, 64)));
        Assert.AreEqual($"ViiperRear,1,128,{fingerprint},64,0,22,", WithoutTimestamp(lines[^1]));
    }

    [TestMethod]
    public void SaveCanBeRetriedAndReleasesTheCapture()
    {
        string path = Path.Combine(Path.GetTempPath(), $"haptics-test-{Guid.NewGuid():N}.csv");
        HapticsTimingTrace trace = HapticsTimingTrace.Start();
        try
        {
            File.WriteAllText(path, "existing");
            Assert.ThrowsExactly<IOException>(() => trace.Save(path));
            Assert.AreEqual("existing", File.ReadAllText(path));
            Assert.ThrowsExactly<InvalidOperationException>(() => HapticsTimingTrace.Start());

            File.Delete(path);
            trace.Save(path);
            StringAssert.StartsWith(File.ReadAllText(path), "# DS4Windows haptics timing, format 3,");
            Assert.IsNull(HapticsTimingTrace.Active);
        }
        finally
        {
            File.Delete(path);
            trace.Save(path);
            File.Delete(path);
        }
    }

    private static string[] ToLines(HapticsTimingTrace trace)
    {
        using var writer = new StringWriter(CultureInfo.GetCultureInfo("pl-PL"));
        trace.Write(writer);
        return writer.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
    }

    [TestMethod]
    public void WriterTimestampsSurviveTheSharedCaptureAndPreserveAnInjectedDelay()
    {
        string path = Path.Combine(Path.GetTempPath(), $"haptics-io-test-{Guid.NewGuid():N}.csv");
        HapticsTimingTrace trace = HapticsTimingTrace.Start();
        try
        {
            long at = Stopwatch.GetTimestamp();
            long window = HapticsTimingBridge.ActiveAt(at);
            Assert.IsTrue(window > 0);
            long completed = at + Stopwatch.Frequency / 2;
            HapticsTimingBridge.Record(window, at, HapticsTimingTrace.Stage.HidSubmit, 17, 0x36, 2, 1, 1);
            HapticsTimingBridge.Record(window, completed, HapticsTimingTrace.Stage.HidComplete, 17, 1, 141, related: at);
            trace.Stop(completed);
            Assert.AreEqual(0, HapticsTimingBridge.ActiveAt(completed));
            trace.Save(path);

            string[] lines = File.ReadAllLines(path);
            string submit = Array.Find(lines, line => line.Contains(",HidSubmit,"));
            string complete = Array.Find(lines, line => line.Contains(",HidComplete,"));
            Assert.IsNotNull(submit);
            Assert.IsNotNull(complete);
            var fields = complete.Split(',');
            Assert.AreEqual("17", fields[7]);
            Assert.AreEqual(submit.Split(',')[0], fields[8]);
            Assert.AreEqual(Environment.ProcessId.ToString(CultureInfo.InvariantCulture), fields[9]);
            Assert.AreEqual(500, double.Parse(fields[0], CultureInfo.InvariantCulture) -
                double.Parse(fields[8], CultureInfo.InvariantCulture), 0.002);
        }
        finally
        {
            if (HapticsTimingTrace.Active != null) trace.Save(path);
            File.Delete(path);
        }
    }

    [TestMethod]
    public void ProbeProducesThreeRearOnlyBurstsAndAQuietTail()
    {
        const int rate = 48000;
        var trace = new HapticsTimingTrace(Stopwatch.GetTimestamp());
        var source = new HapticsDiagnosticRun.PulseSource(WaveFormat.CreateIeeeFloatWaveFormat(rate, 4), trace, 0);
        var samples = new float[rate * 8 * 4];
        Assert.AreEqual(samples.Length, source.Read(samples, 0, samples.Length));
        Assert.AreEqual(0, source.Read(samples, 0, samples.Length));
        int bursts = 0;
        bool wasActive = false;
        for (int frame = 0; frame < samples.Length / 4; frame++)
        {
            int i = frame * 4;
            if (samples[i] != 0 || samples[i + 1] != 0 || samples[i + 2] != samples[i + 3])
                Assert.Fail("The synthetic probe must play only on the rear channels.");
            bool active = frame is >= rate and < rate * 2 || frame is >= rate * 3 and < rate * 4 ||
                frame is >= rate * 5 and < rate * 6;
            if (!active && samples[i + 2] != 0)
                Assert.Fail("The synthetic probe must stay silent between bursts.");
            if (active && !wasActive) bursts++;
            wasActive = active;
        }
        Assert.AreEqual(3, bursts);
        Assert.IsTrue(Array.Exists(samples, value => value > .2f));
        trace.Stop(Stopwatch.GetTimestamp());
        Assert.AreEqual(3, Array.FindAll(ToLines(trace), line => line.Contains(",ProbeSource,")).Length);
    }

    [TestMethod]
    public void ExportIncludesOnlyNumericCapturesAndRunMetadata()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"haptics-export-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            foreach (string name in new[] { "run-01-BT-game.csv", "run-01-BT-game.txt", "run-01-BT-game.etl", "settings.xml" })
                File.WriteAllText(Path.Combine(directory, name), "test");
            using var zip = ZipFile.OpenRead(HapticsDiagnosticRun.Export(directory));
            Assert.AreEqual(2, zip.Entries.Count);
            Assert.IsNotNull(zip.GetEntry("run-01-BT-game.csv"));
            Assert.IsNotNull(zip.GetEntry("run-01-BT-game.txt"));
        }
        finally
        {
            File.Delete(directory + ".zip");
            foreach (string file in Directory.EnumerateFiles(directory)) File.Delete(file);
            Directory.Delete(directory);
        }
    }

    private static string WithoutTimestamp(string line)
    {
        string[] fields = line.Split(',');
        return string.Join(",", fields[1..^2]);
    }

    private static void SetSample(Span<byte> sample, int pcmBits, float value)
    {
        switch (pcmBits)
        {
            case 0:
                BinaryPrimitives.WriteSingleLittleEndian(sample, value);
                break;
            case 16:
                BinaryPrimitives.WriteInt16LittleEndian(sample, (short)(value * 32768));
                break;
            case 24:
                int signed = (int)(value * 8388608);
                sample[0] = (byte)signed;
                sample[1] = (byte)(signed >> 8);
                sample[2] = (byte)(signed >> 16);
                break;
            default:
                BinaryPrimitives.WriteInt32LittleEndian(sample, (int)(value * 2147483648));
                break;
        }
    }
}
