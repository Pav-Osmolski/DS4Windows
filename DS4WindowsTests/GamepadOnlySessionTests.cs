using DS4Windows;

namespace DS4WindowsTests;

[TestClass]
public class GamepadOnlySessionTests
{
    [TestMethod]
    [DataRow(OutContType.ViiperDualSense, ViiperVirtualDeviceType.DualSense, "dualsensegamepadv5rawinput")]
    [DataRow(OutContType.ViiperDualSenseEdge, ViiperVirtualDeviceType.DualSenseEdge, "dualsenseedgegamepadv5rawinput")]
    public void InputOnlyRecoveryIsLimitedToOneConnection(
        OutContType type, ViiperVirtualDeviceType model, string alias)
    {
        var output = new ViiperOutDevice(type, model, gamepadOnly: true);
        Assert.AreEqual(type, output.OutputType);
        Assert.IsTrue(output.IsGamepadOnly);
        Assert.IsFalse(output.IsAudioOnlySidecar);
        Assert.AreEqual(alias, ViiperOutDevice.GetV5RawInputDeviceName(
            model, output.IsAudioOnlySidecar, output.IsGamepadOnly));
        Assert.IsFalse(output.NegotiatesHapticsConverter);
        Assert.IsFalse(PlayStationFeatureOutputPolicy.NeedsAudioOnlySidecar(output.OutputType));
        Assert.IsFalse(PlaybackRestartPolicy.Eligible(true, false, output.IsGamepadOnly, type, 1, 0));
        Assert.IsFalse(output.CanRestartWithSameInterfaces);
        Assert.IsFalse(output.CanAdoptUnboundOutput(0));
        Assert.IsFalse(output.CanProvideDirectSpeakerPcm);
        Assert.AreEqual(DirectSpeakerRouteDecision.Loopback, DualSenseAudioPassthrough.DecideDirectSpeakerRoute(
            null, output.CanProvideDirectSpeakerPcm, output.SupportsDirectSpeakerPcm,
            DirectSpeakerEndpointOwnership.Unresolved));
        // The explicitly selected PC playback device still reaches the physical speaker.
        Assert.AreEqual(DirectSpeakerRouteDecision.Loopback, DualSenseAudioPassthrough.DecideDirectSpeakerRoute(
            "Focusrite", output.CanProvideDirectSpeakerPcm, output.SupportsDirectSpeakerPcm,
            DirectSpeakerEndpointOwnership.Unowned));

        // A new allocation after the temporary recovery always restores virtual audio.
        var next = Assert.IsInstanceOfType<ViiperOutDevice>(new OutputSlotManager().AllocateController(type));
        Assert.IsFalse(next.IsGamepadOnly);
        Assert.IsTrue(next.NegotiatesHapticsConverter);
        Assert.IsTrue(next.CanProvideDirectSpeakerPcm);
        Assert.IsTrue(next.CanRestartWithSameInterfaces);
    }

    [TestMethod]
    public void OtherOutputsAndAudioCompanionsAreUnchanged()
    {
        var manager = new OutputSlotManager();
        foreach (var type in new[] { OutContType.ViiperX360, OutContType.ViiperXboxOne, OutContType.ViiperDS4,
            OutContType.ViiperDS3, OutContType.ViiperSwitch2Pro, OutContType.ViiperGameCube, OutContType.ViiperGenericJoystick })
        {
            var output = Assert.IsInstanceOfType<ViiperOutDevice>(manager.AllocateController(type));
            Assert.AreEqual(type, output.OutputType);
            Assert.IsFalse(output.IsGamepadOnly);
        }
        var sidecar = new ViiperOutDevice(OutContType.ViiperDualSense,
            ViiperVirtualDeviceType.DualSense, audioOnlySidecar: true);
        Assert.IsFalse(sidecar.IsGamepadOnly);
        Assert.IsFalse(sidecar.CanRestartWithSameInterfaces);
    }
}
