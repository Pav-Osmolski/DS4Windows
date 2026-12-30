using DS4Windows;
using DS4Windows.InputDevices;

namespace DS4WindowsTests;

[TestClass]
public sealed class DualSensePlaybackDefaultsTests
{
    [TestMethod]
    public void NormalLaunchPrioritisesMediaAndChecksForDuplicateInput()
    {
        Assert.IsTrue(BluetoothDeliveryDiagnostics.ReserveMedia);
        Assert.IsTrue(BluetoothDeliveryDiagnostics.StartupReserve);
        Assert.IsTrue(BluetoothDeliveryDiagnostics.CheckDuplicate);
    }

    [TestMethod]
    [DataRow(false, false, false)]
    [DataRow(false, true, false)]
    [DataRow(true, false, true)]
    [DataRow(true, true, false)]
    public void OnlyTimedPulsesNeedTheVirtualLoopback(bool pulse, bool gamepadOnly, bool expected) =>
        Assert.AreEqual(expected, HapticsDiagnosticRun.NeedsEndpointLoopback(pulse, gamepadOnly));

    [TestMethod]
    public void ReconnectingOneStreamingPadDoesNotResetTheOtherPads()
    {
        var grips = new DualSenseBluetoothPlayout(1000);
        var busy = new DualSenseBluetoothPlayout(1000);
        var streaming = new DualSenseBluetoothPlayout(1000);
        for (int now = 1; now <= 60_000; now += 2)
        {
            grips.Observe(0, true, now, 60);
            busy.Observe(0, true, now, 0, streamingAudio: true);
            if (now % 5000 == 1)
                streaming = new DualSenseBluetoothPlayout(1000);
            Assert.AreEqual((byte)64, streaming.Observe(0, true, now, 65, streamingAudio: true));
        }
        Assert.AreEqual((byte)48, grips.Effective);
        Assert.AreEqual((byte)128, busy.Effective);
        Assert.AreEqual((byte)64, streaming.Effective);
    }
}
