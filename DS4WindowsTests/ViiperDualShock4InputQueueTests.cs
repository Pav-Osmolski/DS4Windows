
using System.Diagnostics;
using DS4Windows;

namespace DS4WindowsTests;

[TestClass]
public sealed class ViiperDualShock4InputQueueTests
{
    [TestMethod]
    public void AShortPressAndReleaseSurviveCoalescedMotionAndWriterDeferral()
    {
        var queue = new ViiperDualShock4InputQueue();
        long now = Stopwatch.GetTimestamp();
        byte[] press = Packet(cross: true);
        byte[] release = Packet(cross: false);
        byte[] latest = Packet(cross: false, x: 238);
        queue.Publish(press, now);
        Assert.AreSame(press, queue.Peek(now, out _));
        queue.Publish(Packet(cross: true, x: 166), now);
        queue.Publish(release, now);
        queue.Publish(latest, now);

        Assert.AreSame(press, queue.Peek(now, out _));
        queue.Commit(press);
        Assert.AreSame(release, queue.Peek(now, out _));
        queue.Commit(release);
        Assert.AreSame(latest, queue.Peek(now, out _));
        queue.Commit(latest);
        Assert.IsNull(queue.Peek(now, out _));
    }

    [TestMethod]
    public void StaleOrOverflowedHistoryResumesWithCurrentState()
    {
        var queue = new ViiperDualShock4InputQueue();
        long now = Stopwatch.GetTimestamp();
        queue.Publish(Packet(cross: true), now);
        byte[] release = Packet(cross: false);
        queue.Publish(release, now);
        Assert.AreSame(release, queue.Peek(now + Stopwatch.Frequency, out _));
        queue.Commit(release);
        Assert.IsNull(queue.Peek(now + Stopwatch.Frequency, out _));

        queue.Clear();
        for (int index = 0; index < 64; index++)
            queue.Publish(Packet(index % 2 != 0), now);
        Assert.IsTrue(queue.Publish(release, now));
        Assert.AreSame(release, queue.Peek(now, out _));
        queue.Commit(release);
        Assert.IsNull(queue.Peek(now, out _));
    }

    [TestMethod]
    public void ClearingTheQueueAbandonsUnsentMacroReports()
    {
        var progress = new MacroControllerReportProgress();
        var queue = new ViiperDualShock4InputQueue();
        long now = Stopwatch.GetTimestamp();

        progress.Request();
        progress.Capture();
        byte[] down = Packet(cross: true);
        queue.Publish(down, now, progress.GetMappedPublication());
        Assert.AreSame(down, queue.Peek(now, out _));
        Assert.IsTrue(progress.HasPending);

        queue.Clear();
        byte[] neutral = Packet(cross: false);
        queue.Publish(neutral, now);
        queue.Commit(down);
        Assert.IsTrue(progress.HasPending, "An old write cannot acknowledge an edge after reset.");
        Assert.AreSame(neutral, queue.Peek(now, out _));
        queue.Commit(neutral);
        Assert.IsTrue(progress.HasPending, "An unrelated neutral report cannot acknowledge the press.");
    }

    [TestMethod]
    [DataRow(1, 0, false)]
    [DataRow(9, 0, true)]
    [DataRow(9, 12, false)]
    public void AGameSamplingControllerStateCanMissADeliveredTap(int holdMs, int writerBlockedUntilMs,
        bool gameSawPress)
    {
        var queue = new ViiperDualShock4InputQueue();
        byte[] neutral = Packet(cross: false);
        byte[] down = Packet(cross: true);
        queue.Publish(neutral, Tick(0));
        queue.Commit(neutral);

        int deliveredEdges = 0;
        bool hidState = false;
        bool observedPress = false;
        for (int ms = 1; ms <= 40; ms++)
        {
            if (ms == 4) queue.Publish(down, Tick(ms));
            if (ms == 4 + holdMs) queue.Publish(neutral, Tick(ms));

            // Serve one HID read per millisecond whenever the writer is available.
            if (ms >= writerBlockedUntilMs && queue.Peek(Tick(ms), out _) is { } packet)
            {
                hidState = ReferenceEquals(packet, down);
                deliveredEdges++;
                queue.Commit(packet);
            }

            // Model a game reading current state once per roughly 60 Hz frame.
            if (ms == 10 || ms == 27) observedPress |= hidState;
        }

        Assert.AreEqual(2, deliveredEdges);
        Assert.IsFalse(hidState);
        Assert.AreEqual(gameSawPress, observedPress);

        static long Tick(int milliseconds) => milliseconds * Stopwatch.Frequency / 1000;
    }

    private static byte[] Packet(bool cross, byte x = 128) =>
        ViiperStatePacketBuilder.Build(ViiperVirtualDeviceType.DualShock4,
            new DS4State { Cross = cross, LX = x }, -1);
}
