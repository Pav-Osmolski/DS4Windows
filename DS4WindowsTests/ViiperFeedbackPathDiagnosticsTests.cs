using System.Diagnostics;
using DS4Windows;

namespace DS4WindowsTests;

[TestClass]
public class ViiperFeedbackPathDiagnosticsTests
{
    [TestMethod]
    public void Ds4CountersDistinguishLightUpdatesFromHostRumbleAndMissingTelemetry()
    {
        const string report = """{"ds4Output":{"motorOn":2,"motorOff":1,"other":6,"unflagged":3,"invalid":0,"rejected":1,"admittedOn":1}}""";
        using var json = System.Text.Json.JsonDocument.Parse(report);
        Assert.IsTrue(ViiperFeedbackPathDiagnostics.HasDs4Counters(json.RootElement));
        Assert.AreEqual(" ds4Usb(deviceLifetime): motorOn=2 admittedOn=1 motorOff=1 other=6 unflagged=3 invalid=0 rejected=1",
            ViiperFeedbackPathDiagnostics.FormatDs4Counters(json.RootElement));
        Assert.IsFalse(ViiperFeedbackPathDiagnostics.HasDs4Counters(default));
        foreach (var raw in new[] { "null", "{}", """{"ds4Output":null}""", """{"ds4Output":{}}""",
            report.Replace(":2", ":-1"), report.Replace(":2", ":0"), report.Replace(":3", ":7"),
            report.Replace(":2", ":true") })
        {
            using var missing = System.Text.Json.JsonDocument.Parse(raw);
            Assert.AreEqual(" ds4Usb=unavailable", ViiperFeedbackPathDiagnostics.FormatDs4Counters(missing.RootElement));
        }
    }

    [TestMethod]
    public void DisabledVerboseDoesNotCollectOrSchedule()
    {
        var diagnostics = new ViiperFeedbackPathDiagnostics();
        for (int i = 0; i < 100; i++) Assert.IsFalse(diagnostics.Observe(false, 0x84, i + 1));
        StringAssert.Contains(diagnostics.Format(1000), "rearHapticsFrames=0");
        Assert.IsTrue(diagnostics.Observe(true, 0x85, 1000));
        StringAssert.Contains(diagnostics.Format(1000), "microphoneStateFrames=1");
        StringAssert.Contains(diagnostics.Format(1000), "lastControlAgeMs=-1");
    }
    [TestMethod]
    public void CountsDistinguishGameControlMediaAndMicrophoneStatusAndAreThrottled()
    {
        var diagnostics = new ViiperFeedbackPathDiagnostics();
        Assert.IsTrue(diagnostics.Observe(true, 0x85, 1));
        foreach (byte type in new byte[] { 0x81, 0x82, 0x83, 0x84, 0x99 }) Assert.IsFalse(diagnostics.Observe(true, type, 2));
        string text = diagnostics.Format(3);
        foreach (string field in new[] { "controlFrames=1", "speakerFrames=1", "atomicFrames=1", "rearHapticsFrames=1", "microphoneStateFrames=1", "otherFrames=1" }) StringAssert.Contains(text, field);
        Assert.IsTrue(diagnostics.Observe(true, 0x84, Stopwatch.Frequency * 30 + 1));
    }
    [TestMethod]
    public void SilentMediaAndLedOnlyReportsAreNotNonzeroActuatorRequests()
    {
        var diagnostics = new ViiperFeedbackPathDiagnostics();
        byte[] control = new byte[76]; control[28] = 2;
        byte[] rear = new byte[474]; rear[76] = 0x36; rear[152] = 0x92; rear[153] = 64;
        diagnostics.Observe(true, 0x81, 1, control, ViiperVirtualDeviceType.DualSense);
        diagnostics.Observe(true, 0x84, 2, rear, ViiperVirtualDeviceType.DualSense);
        control[29] = 3; control[31] = 40; rear[154] = 2;
        diagnostics.Observe(false, 0x81, 3, control, ViiperVirtualDeviceType.DualSense);
        diagnostics.Observe(false, 0x84, 3, rear, ViiperVirtualDeviceType.DualSense);
        diagnostics.Observe(true, 0x81, 4, control, ViiperVirtualDeviceType.DualShock4);
        StringAssert.Contains(diagnostics.Format(5), "nonzeroMotorRequests=0");
        StringAssert.Contains(diagnostics.Format(5), "nonzeroRearRequests=0");
        diagnostics.Observe(true, 0x81, 6, control, ViiperVirtualDeviceType.DualSenseEdge);
        diagnostics.Observe(true, 0x84, 6, rear, ViiperVirtualDeviceType.DualSenseEdge);
        StringAssert.Contains(diagnostics.Format(7), "nonzeroMotorRequests=1");
        StringAssert.Contains(diagnostics.Format(7), "nonzeroRearRequests=1");
    }

    [TestMethod]
    [DataRow(ViiperVirtualDeviceType.DualSense)]
    [DataRow(ViiperVirtualDeviceType.DualSenseEdge)]
    public void CompactMotorReportsCountWithoutMistakingCachedBytesForNewHits(ViiperVirtualDeviceType output)
    {
        var diagnostics = new ViiperFeedbackPathDiagnostics();
        byte[] control = new byte[76];
        control[0] = 15;
        control[28] = 2;
        foreach (int length in new[] { 6, 28, 76 })
            diagnostics.Observe(true, 0x81, 1, control.AsSpan(0, length), output);
        StringAssert.Contains(diagnostics.Format(2), "nonzeroMotorRequests=2 ");
    }

    [TestMethod]
    public void CountsStandardMotorRequestsIndependentlyOfDispatchAndLighting()
    {
        var d = new ViiperFeedbackPathDiagnostics();
        d.Observe(true, 0x81, 1, [0, 3], ViiperVirtualDeviceType.Xbox360);
        d.Observe(true, 0x81, 2, [7, 0], ViiperVirtualDeviceType.DualShock3);
        d.Observe(true, 0x81, 3, [0, 0, 12, 34, 56, 78, 90], ViiperVirtualDeviceType.DualShock4);
        d.Observe(true, 0x81, 4, [0, 8, 12, 34, 56, 78, 90], ViiperVirtualDeviceType.DualShock4);
        byte[] gc = new byte[34];
        gc[0] = 1;
        d.Observe(true, 0x81, 5, gc, ViiperVirtualDeviceType.GameCube);
        gc[32] = 4;
        d.Observe(true, 0x81, 6, gc, ViiperVirtualDeviceType.GameCube);
        d.Observe(true, 0x81, 7, gc, ViiperVirtualDeviceType.Switch2Pro);
        d.Observe(true, 0x81, 8, [0, 0], ViiperVirtualDeviceType.Xbox360);
        d.Observe(true, 0x81, 9, [2], ViiperVirtualDeviceType.XboxOne);
        StringAssert.Contains(d.Format(10), "nonzeroMotorRequests=4 ");
        Assert.IsTrue(ControllerFeedbackFrame.TryCreate(
            ControllerFeedbackSource.XboxOneVirtualDevice, ControllerFeedbackCommand.Apply,
            ControllerFeedbackActuators.All, 257, 514, 0, 0, 1, 5, 6, 7, 1000, 1000, out var frame));
        byte[] wire = new byte[ControllerFeedbackFrame.SerializedLength];
        Assert.IsTrue(frame.TryWriteTo(wire));
        d.Observe(true, 0x81, 10, wire, ViiperVirtualDeviceType.XboxOne);
        d.ObserveMotorSubmission();
        StringAssert.Contains(d.Format(11), "nonzeroMotorRequests=5 nonzeroMotorSubmissions=1 ");
    }
}
