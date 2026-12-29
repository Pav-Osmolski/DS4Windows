using System.Diagnostics;
using System.Xml.Serialization;
using DS4Windows;
using DS4Windows.InputDevices;
using DS4WinWPF.DS4Control.DTOXml;

namespace DS4WindowsTests;

[TestClass]
public sealed class DualSensePlaybackTests
{
    [TestMethod]
    [DataRow(null, 0)]
    [DataRow("Auto", 0)]
    [DataRow("invalid", 0)]
    [DataRow("-32", 0)]
    [DataRow("63", 0)]
    [DataRow("256", 0)]
    [DataRow("128", 128)]
    [DataRow("96", 96)]
    [DataRow("80", 80)]
    [DataRow("64", 64)]
    [DataRow("48", 48)]
    [DataRow("32", 32)]
    public void ApplicationSettingRoundTrips(string value, int expected)
    {
        var serializer = new XmlSerializer(typeof(AppSettingsDTO));
        string element = value == null ? "" : $"<BluetoothPlaybackDepth>{value}</BluetoothPlaybackDepth>";
        using var reader = new StringReader($"<Profile>{element}</Profile>");
        var store = new BackingStore();
        ((AppSettingsDTO)serializer.Deserialize(reader)).MapTo(store);
        Assert.AreEqual((byte)expected, store.bluetoothPlaybackDepth);
        var saved = new AppSettingsDTO();
        saved.MapFrom(store);
        using var writer = new StringWriter();
        serializer.Serialize(writer, saved);
        using var roundTrip = new StringReader(writer.ToString());
        var restored = (AppSettingsDTO)serializer.Deserialize(roundTrip);
        Assert.AreEqual((byte)expected, restored.BluetoothPlaybackDepth);
        Assert.AreEqual(expected == 0 ? "Auto" : value, restored.BluetoothPlaybackDepthString);
    }

    private sealed class Connection
    {
        internal readonly DualSenseBluetoothPlayout Policy = new(1000);
        internal long Now = 1;
        internal byte Feed(int seconds, byte level, byte value = 0, bool playing = true, byte activity = 0,
            bool streaming = false)
        {
            long end = Now + seconds * 1000;
            for (; Now < end; Now += 2) Policy.Observe(value, playing, Now, level, activity, streaming);
            return Policy.Effective;
        }
    }

    [TestMethod]
    public void StreamingAutoHoldsBalancedAcrossSilenceClockGapsAndResume()
    {
        var c = new Connection();
        Assert.AreEqual((byte)48, c.Feed(35, 58));
        Assert.AreEqual((byte)64, c.Policy.Observe(0, true, c.Now++, 54, streamingAudio: true));
        Assert.AreEqual((byte)64, c.Feed(120, 65, streaming: true));
        Assert.IsFalse(c.Policy.ReductionDeferred);
        Assert.AreEqual((byte)64, c.Feed(5, 62, activity: 3, streaming: true));
        c.Now += 15000;
        Assert.AreEqual((byte)64, c.Feed(60, 63, streaming: true));
        Assert.AreEqual((byte)64, c.Feed(1, 0, playing: false, streaming: true));
        Assert.AreEqual((byte)64, c.Feed(45, 60, streaming: true));
        Assert.AreEqual((byte)64, c.Feed(30, 60));
        Assert.AreEqual((byte)48, c.Feed(1, 60));
    }

    [TestMethod]
    public void StreamingMinimumPreservesStrongerProtectionAndPerDeviceLearning()
    {
        var speaker = new Connection();
        var grips = new Connection();
        Assert.AreEqual((byte)80, speaker.Feed(3, 0));
        Assert.AreEqual((byte)80, speaker.Feed(1, 90, streaming: true));
        Assert.AreEqual((byte)96, speaker.Feed(3, 0, streaming: true));
        Assert.AreEqual((byte)128, speaker.Feed(3, 0, streaming: true));
        Assert.AreEqual((byte)128, speaker.Feed(102, 120, activity: 1, streaming: true));
        Assert.IsTrue(speaker.Policy.ReductionDeferred);
        Assert.AreEqual((byte)64, speaker.Feed(160, 70, streaming: true));
        Assert.AreEqual((byte)48, grips.Feed(160, 70));
        Assert.AreEqual((byte)80, speaker.Feed(3, 0, streaming: true));
        Assert.AreEqual((byte)48, grips.Policy.Effective);
    }

    [TestMethod]
    public void FixedValuesIgnoreTheStreamingMinimumAndAutoStartsAtBalanced()
    {
        var c = new Connection();
        foreach (byte depth in new byte[] { 128, 96, 80, 64, 48, 32 })
        {
            Assert.AreEqual(depth, c.Feed(2, 70, depth));
            Assert.AreEqual(depth, c.Feed(60, 70, depth, streaming: true));
            Assert.AreEqual(depth, c.Feed(3, 0, depth, activity: 3, streaming: true));
            Assert.AreEqual((byte)64, c.Feed(1, 62, streaming: true));
        }
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    public void AutoWaitsForAQuietWindowToReduceButReactsToPressure(int mask)
    {
        var c = new Connection();
        byte active = (byte)mask;
        Assert.AreEqual((byte)64, c.Feed(40, 60, activity: active));
        Assert.IsTrue(c.Policy.ReductionDeferred);
        Assert.AreEqual((byte)80, c.Feed(3, 0, activity: active));
        Assert.IsFalse(c.Policy.ReductionDeferred);
        Assert.AreEqual((byte)80, c.Feed(95, 86, activity: active));
        Assert.IsTrue(c.Policy.ReductionDeferred);
        Assert.AreEqual((byte)64, c.Feed(2, 86));
        Assert.IsFalse(c.Policy.ReductionDeferred);
        Assert.AreEqual((byte)64, c.Feed(31, 66, activity: active));
        Assert.AreEqual((byte)32, c.Feed(1, 60, value: 32, activity: active));
        Assert.IsFalse(c.Policy.ReductionDeferred);
        Assert.AreEqual((byte)64, c.Feed(1, 60, playing: false));
    }

    [TestMethod]
    public void AutoTracksSpeakerAndGripActivityIndependentlyAcrossObservationSkew()
    {
        var p = new DualSenseBluetoothPlayout(1000);
        Assert.AreEqual((byte)0, p.Activity(1, 0, 0));
        Assert.AreEqual((byte)1, p.Activity(1000, 501, 500));
        Assert.AreEqual((byte)2, p.Activity(1000, 500, 1005));
        Assert.AreEqual((byte)3, p.Activity(1000, 999, 1000));
        Assert.AreEqual((byte)0, p.Activity(1500, 999, 1000));
        var c = new Connection();
        c.Feed(32, 60, activity: 1);
        c.Now += 400;
        Assert.AreEqual((byte)64, c.Feed(2, 60));
        Assert.IsFalse(c.Policy.ReductionDeferred);
    }

    [TestMethod]
    public void IndependentControllersReactToPressureAndWaitBeforeBackingOff()
    {
        var steady = new Connection();
        var busy = new Connection();
        Assert.AreEqual((byte)64, steady.Feed(29, 57));
        Assert.AreEqual((byte)48, steady.Feed(2, 55));
        Assert.AreEqual((byte)48, steady.Feed(120, 49));
        Assert.AreEqual((byte)64, busy.Feed(1, 0));
        Assert.AreEqual((byte)80, busy.Feed(2, 0));
        Assert.AreEqual((byte)96, busy.Feed(2, 0));
        Assert.AreEqual((byte)128, busy.Feed(4, 0));
        Assert.AreEqual((byte)128, busy.Feed(75, 100));
        Assert.AreEqual((byte)96, busy.Feed(15, 100));
        Assert.AreEqual((byte)48, steady.Policy.Effective);
        Assert.AreEqual((byte)64, steady.Feed(1, 10, playing: false));
        Assert.AreEqual((byte)64, steady.Feed(90, 10, playing: false));
    }

    [TestMethod]
    public void IsolatedNoiseIdleAndClockGapsDoNotCauseOscillation()
    {
        var p = new DualSenseBluetoothPlayout(1000);
        for (int i = 1; i <= 31000; i += 2)
            p.Observe(0, true, i, i % 1000 == 1 ? (byte)0 : (byte)60);
        Assert.AreEqual((byte)48, p.Effective);
        for (int i = 1; i < 120; i++)
            Assert.AreEqual((byte)48, p.Observe(0, true, 31000 + i * 1000, 0));
        Assert.AreEqual((byte)64, p.Observe(0, false, 152000, 0));
    }

    [TestMethod]
    public void FixedDepthPersistsThroughStallsAndCaptureOverridesExpire()
    {
        var c = new Connection();
        using var owner = DualSenseRealtimeHapticsSharedRing.CreateOwner("DS4W.Depth." + Guid.NewGuid(), 8);
        using var helper = DualSenseRealtimeHapticsSharedRing.OpenConsumer(owner.MapName,
            owner.SpaceAvailableName, owner.StopRequestedName, owner.Capacity);
        foreach (byte depth in new byte[] { 128, 96, 80, 64, 48, 32 })
        {
            Assert.AreEqual(depth, c.Feed(60, 0, depth));
            Assert.AreEqual(depth, c.Feed(60, 100, depth));
            owner.SetPlaybackPolicy(depth, true);
            owner.SelectPlayout(999, 128);
            Assert.AreEqual(depth, helper.PlayoutDepth(0));
            Assert.AreEqual((byte)128, helper.PlayoutDepth(999));
            Assert.AreEqual(depth, helper.PlayoutDepth(1000));
        }
        Assert.AreEqual((byte)64, c.Feed(1, 60));
    }

    [TestMethod]
    [DataRow(true, 2, 0)]
    [DataRow(false, 0, 23)]
    public void StallRecoveryPreservesFreshStopAndControlState(bool skipDelayed, int retired, int first)
    {
        long At(int ms) => Stopwatch.Frequency * ms / 1000;
        using var owner = DualSenseRealtimeHapticsSharedRing.CreateOwner("DS4W.Age." + Guid.NewGuid(), 8);
        using var helper = DualSenseRealtimeHapticsSharedRing.OpenConsumer(owner.MapName,
            owner.SpaceAvailableName, owner.StopRequestedName, owner.Capacity);
        owner.SetPlaybackPolicy(64, skipDelayed);
        byte[] report = Enumerable.Repeat((byte)0x55, 398).ToArray();
        foreach (var (ms, level) in new[] { (1000, 23), (1050, 12), (1110, 0), (1120, 43) })
            Assert.IsTrue(owner.Publish(Enumerable.Repeat((byte)level, 64).ToArray(), 0, 1, long.MaxValue, At(ms)));
        Assert.IsTrue(helper.PrepareForPresentation(report, At(1125)));
        Assert.AreEqual((byte)first, report[78]);
        Assert.AreEqual((long)retired, helper.RetiredBlocks);
        Assert.IsTrue(report[..76].All(x => x == 0x55) && report[142..].All(x => x == 0x55));
        helper.CommitPrepared();
        if (skipDelayed)
        {
            Assert.IsTrue(helper.PrepareForPresentation(report, At(1135)));
            Assert.AreEqual((byte)43, report[78]);
        }
    }

    [TestMethod]
    public void WatchdogRequiresContinuousNativeDataAndStopsOnRecovery()
    {
        var p = new BluetoothGripRecovery();
        for (int i = 0; i < 12; i++)
        {
            Assert.IsFalse(p.Observe(false, 94, 0));
            Assert.IsFalse(p.Observe(true, 0, 0));
            Assert.IsFalse(p.Observe(true, 94, 0));
            Assert.IsFalse(p.Observe(true, 94, -78));
            Assert.IsFalse(p.Observe(true, 94, 94));
        }
        Assert.IsFalse(p.Observe(true, 94, 0));
        Assert.IsTrue(p.Observe(true, 93, 0));
        for (int i = 0; i < 5; i++) Assert.IsFalse(p.Observe(true, 94, 0));
        Assert.IsTrue(p.Observe(true, 94, 0));
        for (int i = 0; i < 10; i++) Assert.IsFalse(p.Observe(true, 94, 93));
        Assert.IsFalse(p.Observe(true, 94, 0));
        Assert.IsTrue(p.Observe(true, 94, 0));
    }

    [TestMethod]
    [DataRow(0, false)]
    [DataRow(64, true)]
    public void AutoAcceptsDepthTransitionsAndFixedComparisonFlagsMismatch(int depth, bool stop)
    {
        var trace = new HapticsTimingTrace(0, 100);
        trace.Record(1, HapticsTimingTrace.Stage.MediaHeader, 0, 0x36, 64, 0, 1);
        trace.Record(2, HapticsTimingTrace.Stage.MediaHeader, 0, 0x36, 48, 0, 2);
        trace.Stop(10);
        var result = trace.Analyze("test", true, (byte)depth, default, false);
        Assert.AreEqual(stop, result.StopSweep);
        StringAssert.Contains(result.Csv, depth == 0 ? ",Auto,64/48," : ",64,64/48,");
    }
}
