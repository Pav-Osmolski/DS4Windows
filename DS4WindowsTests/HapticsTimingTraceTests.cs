using System;
using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NAudio.Wave;

namespace DS4Windows.Tests;

[TestClass]
public sealed class HapticsTimingTraceTests
{
    [TestMethod]
    public void ObservesCrossEdgesIndependentlyAndBoundsCapture()
    {
        var trace = new HapticsTimingTrace(100, capacity: 3);
        trace.ObserveCross(false, 0, false, 100);
        trace.ObserveCross(false, 0, true, 101);
        trace.ObserveCross(false, 0, true, 102);
        trace.ObserveCross(true, 0, true, 103, sequence: 42, relatedTimestamp: 101);
        trace.ObserveCross(false, 0, false, 104);
        trace.ObserveCross(true, 0, false, 105);
        long expiresAt = 100 + Stopwatch.Frequency * HapticsTimingTrace.DurationSeconds;
        trace.ObserveCross(false, 0, true, expiresAt);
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
    public void AtomicFeedbackReportsRearPeakAndSpeakerLengthOnly()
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
        Assert.AreEqual("ViiperAtomicMedia,1,128,0,480,1,21,", WithoutTimestamp(lines[^2]));
        Assert.AreEqual("ViiperRear,1,128,0,64,0,22,", WithoutTimestamp(lines[^1]));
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
            StringAssert.Contains(File.ReadAllText(path), "issue 164");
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

    private static string WithoutTimestamp(string line) => line[(line.IndexOf(',') + 1)..];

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