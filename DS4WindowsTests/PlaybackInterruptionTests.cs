using System.Diagnostics;
using System.Text.Json;
using DS4Windows;

namespace DS4WindowsTests;

[TestClass]
public class PlaybackInterruptionTests
{
    private const long T = 10_000_000;

    [TestMethod]
    public void WindowsBurstArmsWithoutUsbCyclesAndRearmsAfterExpiration()
    {
        PlaybackInterruption watch = null;
        var policy = new PlaybackRestartPolicy();
        for (int i = 0; i < 150; i++)
        {
            long now = T + 20000 * i;
            policy.OnState(7, true, now);
            policy.OnState(7, false, now + 10000);
            Assert.IsFalse(policy.Confirmed(default, now + 10000, out _));
            bool armed = PlaybackInterruption.TryArm(ref watch, policy, 25, 7, now + 10000);
            Assert.AreEqual(i is 7 or 108, armed, $"cycle {i}");
        }
        Assert.IsFalse(watch.Check(T + 3000000, 25, new PlaybackFeedback()));
        watch.State(25, 7, PlaybackSessions.Kind.Disconnected, T + 3000001);
        Assert.IsTrue(watch.Expired(T + 3000001));
        Assert.IsFalse(PlaybackInterruption.TryArm(ref watch, policy, 0, 7, T + 3000001));
        Assert.IsFalse(PlaybackInterruption.TryArm(ref watch, policy, 25, 0, T + 3000001));
        Assert.IsFalse(PlaybackInterruption.TryArm(ref watch, policy, 25, 7, T + 4000000));
    }

    [TestMethod]
    [DataRow("positive", true)]
    [DataRow("no-media", false)]
    [DataRow("delayed", false)]
    [DataRow("no-control", false)]
    [DataRow("steady", false)]
    [DataRow("wrong-session", false)]
    [DataRow("another-client", false)]
    [DataRow("exclusive", false)]
    [DataRow("expired", false)]
    [DataRow("background", false)]
    [DataRow("short", false)]
    [DataRow("gap", false)]
    [DataRow("sparse", false)]
    [DataRow("late", false)]
    public void RequiresConvergingEvidence(string test, bool expected)
    {
        var state = new PlaybackInterruption(400, 1, T);
        var flow = new PlaybackFeedback();
        bool interrupted = false;
        for (int i = 0; i <= 280; i++)
        {
            long now = T + i * 10000;
            if (test != "no-control" && (i < 100 || test == "steady") && (test != "sparse" || i % 10 == 0))
                flow.Command(now);
            if (test != "no-media" && (test != "gap" || i % 20 == 0))
                flow.Packet(now, test != "delayed");
            if (i == 105)
            {
                if (test == "another-client") state.State(500, 2, PlaybackSessions.Kind.Active, now);
                if (test == "exclusive") state.State(0, 0, PlaybackSessions.Kind.Exclusive, now);
                if (test == "expired") state.State(400, 1, PlaybackSessions.Kind.Expired, now);
            }
            if (i % 3 == 0 && (test != "short" || i < 55) && (test != "late" || i > 120))
            {
                state.State(400, test == "wrong-session" ? 3 : 1, PlaybackSessions.Kind.Active, now);
                state.State(400, 1, PlaybackSessions.Kind.Inactive, now + 1000);
            }
            if (i % 10 == 0)
                interrupted |= state.Check(now + 2000, test == "background" ? 500 : 400, flow);
        }
        Assert.AreEqual(expected, interrupted);
        Assert.IsTrue(state.Expired(T + 12_000_001));
    }

    [TestMethod]
    public void PassiveUsbRequiresRecentEvidence()
    {
        JsonElement Snapshot(long last) => JsonSerializer.SerializeToElement(new { speakerUsbLevels =
            new[] { new long[] { T, last, 1, 120, 0, 32 } } });
        Assert.IsFalse(PlaybackInterruption.FreshUsb(default, T));
        Assert.IsFalse(PlaybackInterruption.FreshUsb(Snapshot(T + 1), T));
        Assert.IsFalse(PlaybackInterruption.FreshUsb(Snapshot(T), T + 100001));
        Assert.IsTrue(PlaybackInterruption.FreshUsb(Snapshot(T), T + 100000));
    }

    [TestMethod]
    public void OnlyMatchedTrialCanOverrideFullOutput()
    {
        foreach (var type in new[] { OutContType.ViiperDualSense, OutContType.ViiperDualSenseEdge })
        {
            const string address = "02:00:00:00:00:01";
            var trial = new PlaybackTrial(0, address, type, Environment.ProcessId, T);
            Assert.IsFalse(trial.GameExited());
            Assert.IsTrue(trial.Matches(0, address, type, T, true));
            Assert.IsFalse(trial.Matches(0, address, type, T, false));
            Assert.IsFalse(trial.Matches(1, address, type, T, true));
            Assert.IsFalse(trial.Matches(0, address, OutContType.ViiperX360, T, true));
            Assert.IsFalse(trial.Matches(0, "02:00:00:00:00:02", type, T, true));
            Assert.IsFalse(trial.Matches(0, address, type, T + 300 * Stopwatch.Frequency, true));
        }
    }

    [TestMethod]
    public void LevelsAreBoundedAndAlignedToCaptureAndWireId()
    {
        var snapshot = JsonSerializer.SerializeToElement(new
        {
            speakerEvents = Array.Empty<int[]>(),
            speakerUsbLevels = new[] {
                new long[] { 999999, 1010000, 3, 5, 23, 99 },
                new long[] { 1010000, 1220000, 4, 21, 0, 32768 },
                new long[] { 1300000, 1300010, 4, 3, 32769, 0 },
                new long[] { 1300000, 1300010, 4, 3 },
                new long[] { 1900000, 2010000, 4, 8, 0, 19 }
            },
            speakerSentLevels = new[] { new long[] { 1400000, 4294967295, 12 },
                new long[] { 1400000, 4294967296, 0 }, new long[] { long.MaxValue, 1, 1 } }
        });
        var h = ViiperPlaybackHistory.Read(snapshot, Stopwatch.Frequency, Stopwatch.Frequency * 2);
        Assert.AreEqual(2, h.Levels.Count);
        Assert.AreEqual(0, h.Levels[0].Front);
        Assert.AreEqual(32768, h.Levels[0].Rear);
        Assert.AreEqual(4294967295L, h.Levels[1].Id);
        Assert.AreEqual(12, h.Levels[1].Front);
    }

    [TestMethod]
    public void AtomicPeakIgnoresHeaderAndIncludesSignedMinimum()
    {
        var trace = new HapticsTimingTrace(T, 64);
        byte[] b = new byte[476 + 1920];
        b[0] = 0xda; b[1] = 1; b[105] = 127;
        trace.ObserveViiper(0, 0x83, b, T + 1, 1, false);
        b[^1] = 128;
        trace.ObserveViiper(0, 0x83, b, T + 2, 2, false);
        trace.Stop(T + 3);
        using var csv = new StringWriter();
        trace.Write(csv);
        StringAssert.Contains(csv.ToString(), ",ViiperAtomicMedia,1,-1,0,480,0,1,");
        StringAssert.Contains(csv.ToString(), ",ViiperAtomicMedia,1,-1,32768,480,0,2,");
    }
}
