using DS4Windows;

namespace DS4WindowsTests;

[TestClass]
public class GamepadOnlySessionTests
{
    [TestMethod]
    [DoNotParallelize]
    public void LaunchFlagIsReadOnceAndCannotChangeTheNextSession()
    {
        const string key = "DS4W_164_GAMEPAD_ONLY";
        string previous = Environment.GetEnvironmentVariable(key);
        try
        {
            Environment.SetEnvironmentVariable(key, "1");
            var test = new OutputSlotManager();
            Environment.SetEnvironmentVariable(key, null);
            var regular = new OutputSlotManager();
            Assert.IsTrue(Assert.IsInstanceOfType<ViiperOutDevice>(
                test.AllocateController(OutContType.ViiperDualSenseEdge)).IsGamepadOnlySession);
            Assert.IsFalse(Assert.IsInstanceOfType<ViiperOutDevice>(
                regular.AllocateController(OutContType.ViiperDualSenseEdge)).IsGamepadOnly);
        }
        finally { Environment.SetEnvironmentVariable(key, previous); }
    }

    [TestMethod]
    [DataRow(OutContType.ViiperDualSense, ViiperVirtualDeviceType.DualSense, "dualsensegamepadv5rawinput")]
    [DataRow(OutContType.ViiperDualSenseEdge, ViiperVirtualDeviceType.DualSenseEdge, "dualsenseedgegamepadv5rawinput")]
    public void SessionKeepsTheGamepadWithoutVirtualAudioAcrossAllocations(
        OutContType type, ViiperVirtualDeviceType model, string alias)
    {
        var manager = new OutputSlotManager(null, null, "1");
        // Initial plug, Restart and a later physical reconnect use this factory.
        for (int i = 0; i < 3; i++)
        {
            var output = Assert.IsInstanceOfType<ViiperOutDevice>(manager.AllocateController(type));
            Assert.AreEqual(type, output.OutputType);
            Assert.IsTrue(output.IsGamepadOnlySession);
            Assert.IsTrue(output.IsGamepadOnly);
            Assert.IsFalse(output.IsAudioOnlySidecar);
            Assert.AreEqual(alias, ViiperOutDevice.GetV5RawInputDeviceName(
                model, output.IsAudioOnlySidecar, output.IsGamepadOnly));
            Assert.IsFalse(output.NegotiatesHapticsConverter);
            Assert.IsFalse(PlayStationFeatureOutputPolicy.NeedsAudioOnlySidecar(output.OutputType));
            Assert.IsFalse(PlaybackRestartPolicy.Eligible(true, false, output.IsGamepadOnly, type, 1, 0));
            Assert.IsTrue(output.CanRestartWithSameInterfaces);
            Assert.IsTrue(output.CanAdoptUnboundOutput(0));
            Assert.IsFalse(output.CanProvideDirectSpeakerPcm);
            Assert.AreEqual(DirectSpeakerRouteDecision.Loopback, DualSenseAudioPassthrough.DecideDirectSpeakerRoute(
                null, output.CanProvideDirectSpeakerPcm, output.SupportsDirectSpeakerPcm,
                DirectSpeakerEndpointOwnership.Unresolved));
            // The explicitly selected PC playback device still reaches the physical speaker.
            Assert.AreEqual(DirectSpeakerRouteDecision.Loopback, DualSenseAudioPassthrough.DecideDirectSpeakerRoute(
                "Focusrite", output.CanProvideDirectSpeakerPcm, output.SupportsDirectSpeakerPcm,
                DirectSpeakerEndpointOwnership.Unowned));
        }
        var trial = new ViiperOutDevice(type, model, gamepadOnly: true);
        Assert.IsFalse(trial.IsGamepadOnlySession);
        Assert.IsFalse(trial.CanRestartWithSameInterfaces);
        Assert.IsFalse(trial.CanAdoptUnboundOutput(0));
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("0")]
    [DataRow("true")]
    [DataRow("1 ")]
    public void OnlyExplicitOptInChangesDualSenseDescriptors(string option)
    {
        var manager = new OutputSlotManager(null, null, option);
        foreach (var type in new[] { OutContType.ViiperDualSense, OutContType.ViiperDualSenseEdge })
        {
            var output = Assert.IsInstanceOfType<ViiperOutDevice>(manager.AllocateController(type));
            Assert.IsFalse(output.IsGamepadOnlySession);
            Assert.IsFalse(output.IsGamepadOnly);
            Assert.IsTrue(output.NegotiatesHapticsConverter);
            Assert.IsTrue(output.CanProvideDirectSpeakerPcm);
            Assert.IsTrue(output.CanRestartWithSameInterfaces);
        }
    }

    [TestMethod]
    public void OtherOutputsAndAudioCompanionsAreUnchanged()
    {
        var manager = new OutputSlotManager(null, null, "1");
        foreach (var type in new[] { OutContType.ViiperX360, OutContType.ViiperXboxOne, OutContType.ViiperDS4,
            OutContType.ViiperDS3, OutContType.ViiperSwitch2Pro, OutContType.ViiperGameCube, OutContType.ViiperGenericJoystick })
        {
            var output = Assert.IsInstanceOfType<ViiperOutDevice>(manager.AllocateController(type));
            Assert.AreEqual(type, output.OutputType);
            Assert.IsFalse(output.IsGamepadOnlySession);
            Assert.IsFalse(output.IsGamepadOnly);
        }
        var sidecar = new ViiperOutDevice(OutContType.ViiperDualSense,
            ViiperVirtualDeviceType.DualSense, audioOnlySidecar: true);
        Assert.IsFalse(sidecar.IsGamepadOnly);
        Assert.IsFalse(sidecar.CanRestartWithSameInterfaces);
    }
}
