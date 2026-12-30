using System.Buffers.Binary;
using System.Net;
using System.Text.Json;
using DS4Windows;

namespace DS4WindowsTests;

[TestClass]
public class ViiperMediaTimingTests
{
    private static readonly ViiperMediaTiming Stale = new(150, 142000, true, true);

    [TestMethod]
    public void LongRunningReaderStartsOptimizedBeforeHandlingLiveFeedback()
    {
        // Wall-clock assertions cannot distinguish a tier switch from a busy CI host.
        var reader = typeof(ViiperOutDevice).GetMethod("FeedbackReadLoop",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        Assert.IsNotNull(reader);
        Assert.IsTrue(reader.MethodImplementationFlags.HasFlag(
            System.Reflection.MethodImplAttributes.AggressiveOptimization));
    }

    [TestMethod]
    public void TimingRecordsOnlyMeasuredMediaInsideTheCaptureBoundary()
    {
        var trace = new HapticsTimingTrace(100, 16);
        trace.ObserveViiperAge(101, 0, 0x84, Stale, 1);
        trace.ObserveViiperAge(102, 0, 0x81, Stale, 2);
        trace.ObserveViiperAge(103, 0, 0x85, Stale, 3);
        trace.ObserveViiperAge(104, 0, 0x84, default, 4);
        trace.ObserveViiperAge(105, -1, 0x84, Stale, 5);
        trace.ObserveViiperAge(100 + 60 * System.Diagnostics.Stopwatch.Frequency, 0, 0x84, Stale, 6);
        trace.Stop(110);
        trace.ObserveViiperAge(111, 0, 0x83, Stale, 7);
        var details = trace.Analyze("test", true, 64, default, false).Details;
        StringAssert.Contains(details, "VIIPER grip blocks 1.");
        StringAssert.Contains(details, "Blocks over the age threshold: 1.");
        Assert.IsFalse(details.Contains("VIIPER speaker blocks"));
    }

    [TestMethod]
    public void PersistentDelayAndFullTraceOnlyReportLoss()
    {
        var trace = new HapticsTimingTrace(100, 2);
        trace.ObserveViiperAge(101, 0, 0x83, Stale, 1);
        trace.ObserveViiperAge(102, 0, 0x83, Stale, 2);
        trace.ObserveViiperAge(103, 0, 0x83, Stale, 3);
        trace.Stop(104);
        trace.Write(TextWriter.Null);
        var details = trace.Analyze("test", true, 64, default, false).Details;
        StringAssert.Contains(details, "VIIPER speaker blocks 2.");
        StringAssert.Contains(details, "dropped trace rows 1.");
    }

    [TestMethod]
    public void RequiresCompatibleLocalPeerAndUserPreference()
    {
        using var metadata = JsonDocument.Parse("""{"localMediaTiming":"media-qpc-v1"}""");
        Assert.IsTrue(ViiperMediaTiming.Advertised(metadata.RootElement, ViiperHapticsConverter.SonyBluetooth));
        Assert.IsFalse(ViiperMediaTiming.Advertised(metadata.RootElement, ViiperHapticsConverter.Legacy));
        Assert.IsFalse(ViiperMediaTiming.Advertised(default, ViiperHapticsConverter.SonyBluetooth));
        var peer = new IPEndPoint(IPAddress.Loopback, 1);
        Assert.IsTrue(ViiperMediaTiming.Request(true, peer, true));
        Assert.IsTrue(ViiperMediaTiming.Request(true, new IPEndPoint(IPAddress.IPv6Loopback, 1), true));
        Assert.IsFalse(ViiperMediaTiming.Request(true, null, true));
        Assert.IsFalse(ViiperMediaTiming.Request(true, new IPEndPoint(IPAddress.Parse("192.0.2.2"), 1), true));
        Assert.IsFalse(ViiperMediaTiming.Request(false, peer, true));
        Assert.IsFalse(ViiperMediaTiming.Request(true, peer, false));
    }

    private static byte[] MakeFrame(byte type, ulong queued, ulong write)
    {
        int size = type == 0x86 ? 2396 : 474;
        byte[] frame = new byte[size + 16];
        if (type == 0x86) BinaryPrimitives.WriteUInt16LittleEndian(frame, 474);
        BinaryPrimitives.WriteUInt64LittleEndian(frame.AsSpan(size), queued);
        BinaryPrimitives.WriteUInt64LittleEndian(frame.AsSpan(size + 8), write);
        return frame;
    }

    private static ViiperMediaTiming Decode(byte type, ulong queued, ulong write,
        ulong now, ref ulong cutoff)
    {
        byte[] frame = MakeFrame(type, queued, write);
        int length = frame.Length;
        byte original = type;
        var result = ViiperMediaTiming.Decode(ref type, frame, ref length, now, ref cutoff);
        Assert.AreEqual(original == 0x86 ? 0x83 : 0x84, (int)type);
        Assert.AreEqual(frame.Length - 16, length);
        return result;
    }

    [TestMethod]
    public void RecoversOnlyTheOldPortionOfThisStreamAcrossBothLanes()
    {
        ulong cutoff = 0;
        Assert.AreEqual(new ViiperMediaTiming(1, 99998, false, true),
            Decode(0x87, 100001, 100002, 200000, ref cutoff));
        Assert.AreEqual(0ul, cutoff);
        Assert.AreEqual(new ViiperMediaTiming(98000, 2000, true, true),
            Decode(0x86, 100000, 198000, 200000, ref cutoff));
        Assert.IsTrue(Decode(0x87, 167999, 180000, 200014, ref cutoff).Expired);
        Assert.IsFalse(Decode(0x86, 168000, 190000, 200040, ref cutoff).Expired);
        Assert.IsFalse(Decode(0x87, 200001, 230000, 264000, ref cutoff).Expired);
        ulong nextStream = 0;
        Assert.IsFalse(Decode(0x87, 167999, 180000, 200014, ref nextStream).Expired);
    }

    [TestMethod]
    public void MissingOrUnorderedTimestampsDoNotDiscardMedia()
    {
        ulong cutoff = 100000;
        Assert.AreEqual(default, Decode(0x87, 0, 1, 500000, ref cutoff));
        Assert.AreEqual(default, Decode(0x87, 30, 2, 500000, ref cutoff));
        Assert.AreEqual(default, Decode(0x86, 30, 110, 100, ref cutoff));
        Assert.AreEqual(100000ul, cutoff);
        byte type = 0x85;
        int length = 9;
        Assert.AreEqual(default, ViiperMediaTiming.Decode(ref type, new byte[9], ref length, 100, ref cutoff));
        Assert.AreEqual(9, length);
        Assert.AreEqual((byte)0x85, type);
    }

    [TestMethod]
    public void RequiresExactlyOneBlockAndTheEntireTrailer()
    {
        foreach (byte type in new byte[] {0x86, 0x87})
        {
            var frame = MakeFrame(type, 1, 2);
            foreach (int size in new[] {0, 15, frame.Length - 1, frame.Length + 1})
            {
                ulong cutoff = 0;
                byte tag = type;
                int length = size;
                Assert.ThrowsExactly<IOException>(() =>
                    ViiperMediaTiming.Decode(ref tag, frame, ref length, 200000, ref cutoff));
                Assert.AreEqual(0ul, cutoff);
            }
        }
    }

    [TestMethod]
    public void DetailedTimingRequiresExplicitAdvertisementAndValidTrailer()
    {
        using var metadata = JsonDocument.Parse("""{"localMediaIO":"media-qpc-io-v1"}""");
        using var legacy = JsonDocument.Parse("""{"localMediaTiming":"media-qpc-v1"}""");
        Assert.IsTrue(ViiperMediaTiming.AdvertisesIO(metadata.RootElement));
        Assert.IsFalse(ViiperMediaTiming.AdvertisesIO(legacy.RootElement));
        Assert.IsFalse(ViiperMediaTiming.AdvertisesIO(default));
        byte[] trailer = new byte[28];
        int length = 27;
        Assert.ThrowsExactly<IOException>(() => ViiperMediaTiming.ReadPreviousWrite(trailer, ref length));
        length = trailer.Length;
        Assert.IsNull(ViiperMediaTiming.ReadPreviousWrite(trailer, ref length));
        Assert.AreEqual(16, length);
        length = trailer.Length;
        BinaryPrimitives.WriteUInt32LittleEndian(trailer.AsSpan(20), 1);
        Assert.AreEqual(new ViiperWriteTiming(0, 0, 0), ViiperMediaTiming.ReadPreviousWrite(trailer, ref length));
        BinaryPrimitives.WriteUInt32LittleEndian(trailer.AsSpan(16), uint.MaxValue);
        BinaryPrimitives.WriteUInt32LittleEndian(trailer.AsSpan(20), 14);
        BinaryPrimitives.WriteUInt32LittleEndian(trailer.AsSpan(24), 20646);
        length = trailer.Length;
        Assert.AreEqual(new ViiperWriteTiming(uint.MaxValue, 13, 20646),
            ViiperMediaTiming.ReadPreviousWrite(trailer, ref length));
        BinaryPrimitives.WriteUInt32LittleEndian(trailer.AsSpan(24), uint.MaxValue);
        length = trailer.Length;
        Assert.IsNull(ViiperMediaTiming.ReadPreviousWrite(trailer, ref length));
    }

    [TestMethod]
    public void MixedTimingRequiresBothCapabilitiesAndKeepsLegacyPayloadIntact()
    {
        using var valid = JsonDocument.Parse("""{"localMediaIO":"media-qpc-io-v1","localMixedIO":"media-qpc-mixed-v1"}""");
        using var legacy = JsonDocument.Parse("""{"localMediaIO":"media-qpc-io-v1"}""");
        using var invalid = JsonDocument.Parse("""{"localMixedIO":"media-qpc-mixed-v1"}""");
        Assert.IsTrue(ViiperMediaTiming.AdvertisesMixedIO(valid.RootElement));
        Assert.IsFalse(ViiperMediaTiming.AdvertisesMixedIO(legacy.RootElement));
        Assert.IsFalse(ViiperMediaTiming.AdvertisesMixedIO(invalid.RootElement));
        byte[] trailer = new byte[44];
        int length = 43;
        Assert.ThrowsExactly<IOException>(() => ViiperMediaTiming.ReadControlWindow(trailer, ref length));
        length = trailer.Length;
        Assert.IsNull(ViiperMediaTiming.ReadControlWindow(trailer, ref length));
        Assert.AreEqual(28, length);
        BinaryPrimitives.WriteUInt32LittleEndian(trailer.AsSpan(28), 3);
        BinaryPrimitives.WriteUInt32LittleEndian(trailer.AsSpan(32), uint.MaxValue);
        BinaryPrimitives.WriteUInt32LittleEndian(trailer.AsSpan(36), 24000);
        BinaryPrimitives.WriteUInt32LittleEndian(trailer.AsSpan(40), 23400);
        length = trailer.Length;
        Assert.AreEqual(new ViiperControlWindow(uint.MaxValue, 3, 24000, 23400),
            ViiperMediaTiming.ReadControlWindow(trailer, ref length));
        Assert.IsNull(ViiperMediaTiming.ReadPreviousWrite(trailer, ref length));
        Assert.AreEqual(16, length);
        BinaryPrimitives.WriteUInt32LittleEndian(trailer.AsSpan(36), 20);
        length = trailer.Length;
        Assert.IsNull(ViiperMediaTiming.ReadControlWindow(trailer, ref length));
    }

    [TestMethod]
    public void TraceJoinsThePrecedingWriteByWireIdEvenAcrossCommands()
    {
        var trace = new HapticsTimingTrace(100, 16);
        long tick = System.Diagnostics.Stopwatch.Frequency / 1000;
        var timing = new ViiperMediaTiming(25, 4500, false, true)
        {
            Read = new ViiperReadTiming(10005, tick, 3 * tick, 4 * tick, 5 * tick, 700),
            PreviousWrite = new ViiperWriteTiming(10001, 8, 160),
            ControlWindow = new ViiperControlWindow(10003, 3, 2200, 700)
        };
        trace.ObserveControlRead(0, new ViiperReadTiming(10003, tick, 2 * tick, 2 * tick, 2 * tick, 0), 75);
        trace.ObserveViiperAge(5 * tick, 0, 0x84, timing, 77);
        trace.Stop(6 * tick);
        using var rows = new StringWriter();
        trace.Write(rows);
        string csv = rows.ToString();
        StringAssert.Contains(csv, ",ViiperSocketRead,1,10005,2000,1000,1000,77,");
        StringAssert.Contains(csv, ",ViiperSocketWrite,1,10001,8,160,0,77,");
        StringAssert.Contains(csv, ",ViiperControlWrite,1,10003,3,2200,700,77,");
        StringAssert.Contains(csv, ",ViiperControlRead,1,10003,1000,0,0,75,");
        StringAssert.Contains(csv, ",ViiperReadPause,1,700,0,0,0,77,");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TimingTrailerIsCoveredByCrcBeforeDiscard(bool detailed)
    {
        byte[] payload = MakeFrame(0x87, 1, 2);
        if (detailed) Array.Resize(ref payload, payload.Length + 12);
        byte[] wire = new byte[16 + payload.Length];
        "VPCM"u8.CopyTo(wire);
        wire[4] = 5;
        wire[5] = 0x87;
        BinaryPrimitives.WriteUInt16LittleEndian(wire.AsSpan(6), (ushort)payload.Length);
        payload.CopyTo(wire, 16);
        BinaryPrimitives.WriteUInt32LittleEndian(wire.AsSpan(12),
            ViiperDeviceStream.ComputeFramedCrc(wire, wire.Length));
        wire[^1] ^= 1;
        using var memory = new MemoryStream(wire);
        using var stream = new ViiperDeviceStream(memory, memory,
            new ViiperVirtualDeviceLifetime(2, "test", 2, (_, _) => { }, (_, _) => { },
                _ => { }, () => { }), ViiperHapticsConverter.SonyBluetooth) { TimedMedia = true, MediaIO = detailed };
        var error = Assert.ThrowsExactly<IOException>(() =>
            stream.ReadFeedbackFrame(5, out _, new byte[4096], out _));
        StringAssert.Contains(error.Message, "CRC");
    }
}
