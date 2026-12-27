using System.Diagnostics;
using System.Text.Json;
using DS4Windows;

namespace DS4WindowsTests;

[TestClass]
public class PlaybackRestartPolicyTests
{
    private const long Start = 5_000_000;

    private static long Repeat(PlaybackRestartPolicy policy, int count, long period = 34_008, long from = Start)
    {
        long last = 0;
        for (int i = 0; i < count; i++)
        {
            long now = from + i * period;
            policy.OnState(i + 1, true, now);
            last = now + 1_200;
            policy.OnState(i + 1, false, last);
        }
        return last;
    }

    private static JsonElement Snapshot(long end, int streak = 8, int threshold = 8) =>
        JsonSerializer.SerializeToElement(new { speakerRestartThreshold = threshold,
            speakerRestartStreak = streak, speakerRestartLastUs = end });

    [TestMethod]
    public void DetectsOnlyCorrelatedFreshBursts()
    {
        var p = new PlaybackRestartPolicy();
        long last = Repeat(p, 7);
        Assert.IsFalse(p.Candidate(last));
        last = Repeat(p, 1, from: last + 33_000);
        Assert.IsTrue(p.Confirmed(Snapshot(last - 1_000), last + 15_000, out int streak));
        Assert.AreEqual(8, streak);
        Assert.IsFalse(p.Confirmed(Snapshot(last, 7), last, out _));
        Assert.IsFalse(p.Confirmed(Snapshot(last, 8, 9), last, out _));
        Assert.IsFalse(p.Confirmed(Snapshot(last, 1, 1), last, out _));
        Assert.IsFalse(p.Confirmed(Snapshot(last + 100), last, out _));
        Assert.IsFalse(p.Confirmed(Snapshot(last - 151_000), last, out _));
        Assert.IsFalse(p.Confirmed(Snapshot(last), last + 250_001, out _));
        Assert.IsFalse(p.Confirmed(Snapshot(last - 5_000), last + 249_000, out _));
        Assert.IsFalse(p.Confirmed(default, last, out _));
        Assert.IsFalse(p.Confirmed(JsonSerializer.SerializeToElement(new { speakerRestartThreshold = "8" }), last, out _));
    }

    [TestMethod]
    public void RepeatedActivationsAndUnrelatedSessionsCannotTrigger()
    {
        var p = new PlaybackRestartPolicy();
        for (int i = 0; i < 1024; i++)
        {
            p.OnState(1, true, Start + i * 34_000);
            p.OnState(2, false, Start + i * 34_000 + 10_000);
        }
        Assert.AreEqual(0, p.Cycles);
        p = new PlaybackRestartPolicy();
        Assert.IsFalse(p.Candidate(Repeat(p, 200, 300_000)));
        long next = Repeat(p, 9, from: Start + 90_000_000);
        Assert.IsTrue(p.Candidate(next));
        p.OnState(1, true, next + 500_000);
        Assert.IsFalse(p.Candidate(next + 500_000));
    }

    [TestMethod]
    public void HoldReleasesOnQuietAndHasAHardLimit()
    {
        var p = new PlaybackRestartPolicy();
        long first = Repeat(p, 8);
        Assert.IsFalse(p.ShouldRelease(first, first + PlaybackRestartPolicy.QuietUs - 1));
        Assert.IsTrue(p.ShouldRelease(first, first + PlaybackRestartPolicy.QuietUs));
        long last = Repeat(p, 3000, from: first + 34_000);
        Assert.IsTrue(p.Candidate(last));
        Assert.IsTrue(p.ShouldRelease(first, last));
        Assert.IsTrue(p.ShouldRelease(first, first - 1));
    }

    [TestMethod]
    public void OnlyFullMixedDualSenseOutputsAreEligible()
    {
        foreach (var type in Enum.GetValues<OutContType>())
        {
            bool expected = type is OutContType.ViiperDualSense or OutContType.ViiperDualSenseEdge;
            Assert.AreEqual(expected, PlaybackRestartPolicy.Eligible(true, false, false, type, 1, 0));
            Assert.AreEqual(expected, PlaybackRestartPolicy.Eligible(true, false, false, type, 15, 7));
            Assert.IsFalse(PlaybackRestartPolicy.Eligible(false, false, false, type, 1, 0));
            Assert.IsFalse(PlaybackRestartPolicy.Eligible(true, true, false, type, 1, 0));
            Assert.IsFalse(PlaybackRestartPolicy.Eligible(true, false, true, type, 1, 0));
            Assert.IsFalse(PlaybackRestartPolicy.Eligible(true, false, false, type, 0, 0));
            Assert.IsFalse(PlaybackRestartPolicy.Eligible(true, false, false, type, 1, -1));
            Assert.IsFalse(PlaybackRestartPolicy.Eligible(true, false, false, type, 1, ControlService.MAX_DS4_CONTROLLER_COUNT));
        }
    }

    [TestMethod]
    public void TraceAttributesGameAndKeepsSlotsSeparate()
    {
        long t = Stopwatch.GetTimestamp();
        var trace = new HapticsTimingTrace(t, 64);
        trace.Record(t + 1, HapticsTimingTrace.Stage.GameCpu, 0, sequence: 9201);
        trace.Record(t + 2, HapticsTimingTrace.Stage.PlaybackSession, 0, 9201, (int)PlaybackSessions.Kind.Initial);
        trace.Record(t + 3, HapticsTimingTrace.Stage.PlaybackSession, 0, 9201, (int)PlaybackSessions.Kind.Active);
        trace.Record(t + 4, HapticsTimingTrace.Stage.PlaybackSession, 1, 8202, (int)PlaybackSessions.Kind.Active);
        trace.Record(t + 5, HapticsTimingTrace.Stage.PlaybackRecovery, 0, 9201, (int)VirtualPlaybackMonitor.Action.Holding);
        trace.Stop(t + 6);
        var text = new StringWriter();
        trace.Write(text);
        string summary = trace.PlaybackSessionSummary(0);
        StringAssert.Contains(summary, "PID 9201 (game)=1");
        StringAssert.Contains(summary, "Holding PID 9201");
        Assert.IsFalse(summary.Contains("8202"));
        StringAssert.Contains(text.ToString(), ",PlaybackSession,");
        StringAssert.Contains(text.ToString(), ",PlaybackRecovery,");
        Assert.AreEqual(1_500_000L, PlaybackRestartPolicy.Microseconds(Stopwatch.Frequency * 3 / 2));
    }
}
