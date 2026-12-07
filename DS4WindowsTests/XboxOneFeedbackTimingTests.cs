using DS4Windows;
using System.Collections.Concurrent;

namespace DS4WindowsTests;

[TestClass]
[DoNotParallelize]
public sealed class XboxOneFeedbackTimingTests
{
    [TestMethod]
    public void OptInJoinsHidCompletionAndSlowAcknowledgementByFrame()
    {
        bool originalSetting = ViiperLatencyHistogram.Enabled;
        var lines = new ConcurrentQueue<string>();
        using var logged = new CountdownEvent(2);
        void Capture(object sender, DebugEventArgs args)
        {
            if (!args.Data.StartsWith("Xbox One feedback", StringComparison.Ordinal))
                return;
            lines.Enqueue(args.Data);
            logged.Signal();
        }

        AppLogger.GuiLog += Capture;
        try
        {
            Assert.IsTrue(ControllerFeedbackClock.TryGetTimestampMicroseconds(out ulong now));
            ulong publishedAt = now - 75_000;
            Assert.IsTrue(ControllerFeedbackFrame.TryCreate(
                ControllerFeedbackSource.XboxOneVirtualDevice, ControllerFeedbackCommand.Apply,
                ControllerFeedbackActuators.All, 1, 2, 0, 0,
                42, 3, 4, 5, publishedAt, 250_000, out var frame));
            byte[] wire = new byte[ControllerFeedbackFrame.SerializedLength];
            Assert.IsTrue(frame.TryWriteTo(wire));

            ViiperLatencyHistogram.SetEnabled(false);
            Assert.IsNull(XboxOneFeedbackTiming.Start(wire));
            ViiperLatencyHistogram.SetEnabled(true);
            var trace = XboxOneFeedbackTiming.Start(wire);
            Assert.IsNotNull(trace);
            trace.RecordDirectHidWrite(now, succeeded: true);
            trace.RecordAcknowledgement(77, accepted: true, sent: true);
            Assert.IsTrue(logged.Wait(TimeSpan.FromSeconds(3)));

            var hid = lines.Single(line => line.Contains("HID timing"));
            var ack = lines.Single(line => line.Contains("ackWriteEndedUs"));
            StringAssert.Contains(hid, $"sequence=42, publishedUs={publishedAt}");
            StringAssert.Contains(ack, $"sequence=42, correlation=77, publishedUs={publishedAt}");
            string hidCompletedAt = hid.Split("hidWriteEndedUs=")[1].Split(',')[0];
            StringAssert.Contains(ack, $"hidCompletedUs={hidCompletedAt}");
        }
        finally
        {
            AppLogger.GuiLog -= Capture;
            ViiperLatencyHistogram.SetEnabled(originalSetting);
        }
    }
}
