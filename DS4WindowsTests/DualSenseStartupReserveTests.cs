using System.Diagnostics;
using DS4Windows;
using DS4Windows.InputDevices;

namespace DS4WindowsTests;

[TestClass]
public sealed class DualSenseStartupReserveTests
{
    private const int Frequency = 1000;
    private readonly DualSenseStartupReserve reserve = new(Frequency);

    private long Feed(int start, int end, byte level, bool eligible = true, int id = 1, int step = 2)
    {
        long result = 0;
        for (int t = start; t <= end; t += step)
            result = reserve.Observe(t, id, eligible, level);
        return result;
    }

    [TestMethod]
    public void PrimeAndSingleDipDoNotTrigger()
    {
        Feed(1, 999, 47);
        Feed(1001, 1499, 60);
        Feed(1501, 1501, 0);
        Feed(1503, 2001, 48);
        Assert.AreEqual(DualSenseStartupReserve.State.Measuring, reserve.Status);
        Assert.AreEqual(0L, Feed(2003, 6001, 57));
        Assert.AreEqual(DualSenseStartupReserve.State.Normal, reserve.Status);
        Assert.AreEqual(0L, Feed(6003, 9001, 47));
    }

    [TestMethod]
    [DataRow(32)]
    [DataRow(48)]
    [DataRow(52)]
    public void SustainedLowBaselineRequestsOneAdjustmentAndStopsAtTarget(int level)
    {
        Assert.AreEqual(0L, Feed(1, 499, 90));
        Assert.AreEqual(0L, Feed(501, 1499, (byte)level));
        Assert.AreEqual(1701L, Feed(1501, 1501, 60));
        Assert.AreEqual(level, reserve.TriggerLevel);
        Assert.AreEqual(0L, Feed(1503, 2001, 60));
        Assert.AreEqual(DualSenseStartupReserve.State.Recovered, reserve.Status);
        Assert.AreEqual(500, reserve.FillMilliseconds);
        Assert.AreEqual(0L, Feed(2003, 6001, 48));
    }

    [TestMethod]
    [DataRow(0, 2)]
    [DataRow(31, 2)]
    [DataRow(48, 12)]
    [DataRow(53, 2)]
    [DataRow(120, 2)]
    [DataRow(255, 2)]
    public void InvalidSparseOrHealthyDataDoesNotTrigger(int level, int step)
    {
        Feed(1, 5501, (byte)level, step: step);
        Assert.AreEqual(-1, reserve.TriggerLevel);
        Assert.AreEqual(0, reserve.FillMilliseconds);
    }

    [TestMethod]
    public void WaitingForFirstFrameDoesNotEnableLateArmingAfterManualOrBusyStart()
    {
        Feed(1, 6001, 48, false, 0);
        Assert.AreEqual(DualSenseStartupReserve.State.Waiting, reserve.Status);
        Feed(6003, 6301, 48, false);
        Assert.AreEqual(0L, Feed(6303, 9001, 48));
        Assert.AreEqual(DualSenseStartupReserve.State.Cancelled, reserve.Status);
    }

    [TestMethod]
    [DataRow(0, true, 2)]
    [DataRow(2, true, 2)]
    [DataRow(1, false, 2)]
    [DataRow(1, true, 126)]
    [DataRow(1, true, 0)]
    [DataRow(1, true, -1)]
    public void RouteOverrideGripOrStaleClockCancelsImmediately(int id, bool eligible, int elapsed)
    {
        Assert.IsTrue(Feed(1, 1601, 48) > 0);
        Assert.AreEqual(0L, reserve.Observe(1601 + elapsed, id, eligible, 48));
        Assert.AreEqual(DualSenseStartupReserve.State.Cancelled, reserve.Status);
        Assert.AreEqual(0L, Feed(1803, 5001, 48));
    }

    [TestMethod]
    public void MissingMeasurementsCannotSustainFilling()
    {
        Feed(1, 1501, 48);
        Assert.AreEqual(0L, Feed(1503, 2001, 0));
        Assert.AreEqual(DualSenseStartupReserve.State.Cancelled, reserve.Status);
    }

    [TestMethod]
    public void LimitIsPerControllerAndIncludesTheLastLease()
    {
        var other = new DualSenseStartupReserve(Frequency);
        Assert.AreEqual(9501L, Feed(1, 9499, 48));
        Assert.AreEqual(0L, Feed(9501, 10001, 48));
        Assert.AreEqual(8000, reserve.FillMilliseconds);
        Assert.AreEqual(DualSenseStartupReserve.State.Limit, reserve.Status);
        Assert.AreEqual(DualSenseStartupReserve.State.Waiting, other.Status);
    }

    [TestMethod]
    public void ExpiredAndImplausibleDeadlinesLeaveSourceClockAlone()
    {
        long now = Stopwatch.Frequency;
        long deadline = now + now / 5;
        Assert.AreEqual(1.001, DualSenseStartupReserve.Rate(1, now, deadline), 1e-12);
        Assert.AreEqual(1.005, DualSenseStartupReserve.Rate(1.005, now, deadline));
        Assert.AreEqual(1.0, DualSenseStartupReserve.Rate(1, now, deadline + 1));
        Assert.AreEqual(1.0, DualSenseStartupReserve.Rate(1, deadline, deadline));
        Assert.AreEqual(1.0, DualSenseStartupReserve.Rate(1, now, 0));
    }

    [TestMethod]
    public void FullAdjustmentPreservesTheFifteenReportCycleAndNeverBursts()
    {
        const long ticks = 10000000;
        var clock = new DualSenseV5NativePresentationScheduler(ticks);
        clock.Start(1);
        clock.SetRateRatio(DualSenseStartupReserve.Rate(1, 1, 2));
        int longSteps = 0;
        for (int i = 0; i < 750; i++)
        {
            long at = clock.NextDeadlineQpc;
            clock.AdvanceAfterSend(at);
            long delta = clock.NextDeadlineQpc - at;
            Assert.IsTrue(delta is >= 99900 and <= 99901 or >= 199800 and <= 199802);
            if (delta > 150000) longSteps++;
        }
        Assert.AreEqual(50, longSteps);
        Assert.AreEqual(8.0 / 1.001, (clock.NextDeadlineQpc - 1) / (double)ticks, 0.000001);
    }

    [TestMethod]
    public void SummarySeparatesRequestedDurationFromAddedReserve()
    {
        var trace = new HapticsTimingTrace(0, 100);
        trace.Record(1, HapticsTimingTrace.Stage.MediaHeader, 0, 0x36, 64, 0, 1);
        trace.Record(2, HapticsTimingTrace.Stage.StartupReserve, 0,
            (int)DualSenseStartupReserve.State.Limit, 50, 48, 8000);
        trace.Stop(10);
        var result = trace.Analyze("test", true, 0, default, false);
        StringAssert.Contains(result.Details, "Trigger reading 48");
        StringAssert.Contains(result.Details, "Requested +0.1% for 8000 ms");
    }
}
