using DS4Windows;
using DS4Windows.InputDevices;

namespace DS4WindowsTests
{
    [TestClass]
    public class PlayStationFeatureOutputPolicyTests
    {
        [TestMethod]
        [DataRow(InputDeviceType.DualSense, 0x0CE6, OutContType.ViiperDualSense)]
        [DataRow(InputDeviceType.DualSense, 0x0DF2, OutContType.ViiperDualSense)]
        [DataRow(InputDeviceType.DS4, 0x05C4, OutContType.ViiperDS4)]
        [DataRow(InputDeviceType.DS4, 0x09CC, OutContType.ViiperDS4)]
        public void KeyboardOnlyNeedsExplicitMicrophoneAndSupportedSonyInput(
            InputDeviceType type, int pid, OutContType expected)
        {
            foreach (var transport in new[] { ConnectionType.BT, ConnectionType.USB })
            {
                OutContType Route(int vid, bool enabled) =>
                    PlayStationFeatureOutputPolicy.GetAudioOnlySidecarType(type, transport, vid, pid,
                        OutContType.None, dInputOnly: true, microphoneEnabled: enabled);
                Assert.AreEqual(expected, Route(0x054C, true));
                Assert.AreEqual(OutContType.None, Route(0x054C, false));
                Assert.AreEqual(OutContType.None, Route(0x1234, true));
            }
        }

        [TestMethod]
        public void AudioAndGamepadRolesAreMutuallyExclusive()
        {
            Assert.ThrowsExactly<System.ArgumentException>(() =>
                new ViiperOutDevice(OutContType.ViiperDualSense,
                    ViiperVirtualDeviceType.DualSense,
                    audioOnlySidecar: true, gamepadOnly: true));
        }

        [TestMethod]
        [DataRow(OutContType.ViiperDS4, true, false)]
        [DataRow(OutContType.ViiperDualSense, true, false)]
        [DataRow(OutContType.ViiperDualSenseEdge, true, false)]
        [DataRow(OutContType.ViiperX360, false, true)]
        [DataRow(OutContType.ViiperXboxOne, false, true)]
        [DataRow(OutContType.ViiperSwitch2Pro, false, true)]
        [DataRow(OutContType.ViiperDS3, false, false)]
        [DataRow(OutContType.ViiperGameCube, false, false)]
        [DataRow(OutContType.ViiperGenericJoystick, false, false)]
        [DataRow(OutContType.DS4, true, false)]
        [DataRow(OutContType.X360, false, true)]
        [DataRow(OutContType.None, false, false)]
        public void PrimaryAudioAndCompanionMatchTheSelectedOutput(
            OutContType type, bool compositeAudio, bool needsCompanion)
        {
            Assert.AreEqual(compositeAudio, PlayStationFeatureOutputPolicy.IsPlayStationAudioOutput(type));
            Assert.AreEqual(needsCompanion, PlayStationFeatureOutputPolicy.NeedsAudioOnlySidecar(type));
            var primary = new OutputSlotManager().AllocateController(type);
            if (type == OutContType.None)
            {
                Assert.IsNull(primary);
                return;
            }

            var output = Assert.IsInstanceOfType<ViiperOutDevice>(primary);
            Assert.AreEqual(type.Normalize(), output.OutputType);
            Assert.AreEqual(compositeAudio, output.CanProvideDirectSpeakerPcm);
            Assert.IsFalse(output.IsAudioOnlySidecar);
            Assert.IsFalse(output.IsGamepadOnly);
        }

        [TestMethod]
        [DataRow((int)InputDeviceType.DS4, 0x05C4,
            (int)OutContType.ViiperX360, (int)OutContType.ViiperDS4)]
        [DataRow((int)InputDeviceType.DS4, 0x09CC,
            (int)OutContType.ViiperXboxOne, (int)OutContType.ViiperDS4)]
        [DataRow((int)InputDeviceType.DS4, 0x09CC,
            (int)OutContType.ViiperSwitch2Pro, (int)OutContType.ViiperDS4)]
        [DataRow((int)InputDeviceType.DualSense, 0x0CE6,
            (int)OutContType.ViiperX360,
            (int)OutContType.ViiperDualSense)]
        [DataRow((int)InputDeviceType.DualSense, 0x0CE6,
            (int)OutContType.ViiperXboxOne,
            (int)OutContType.ViiperDualSense)]
        [DataRow((int)InputDeviceType.DualSense, 0x0DF2,
            (int)OutContType.ViiperSwitch2Pro,
            (int)OutContType.ViiperDualSense)]
        public void GenuineBluetoothPlayStationPadsGetAudioOnlySidecar(
            int deviceType, int productId, int primaryType, int expectedType)
        {
            OutContType actual = PlayStationFeatureOutputPolicy
                .GetAudioOnlySidecarType((InputDeviceType)deviceType,
                    ConnectionType.BT, DS4Devices.SONY_VID, productId,
                    (OutContType)primaryType, dInputOnly: false);

            Assert.AreEqual((OutContType)expectedType, actual);
        }

        [TestMethod]
        [DataRow((int)OutContType.ViiperDS4)]
        [DataRow((int)OutContType.ViiperDualSense)]
        [DataRow((int)OutContType.ViiperDualSenseEdge)]
        public void PlayStationCompositeOutputDoesNotCreateSidecar(
            int primaryType)
        {
            OutContType actual = PlayStationFeatureOutputPolicy
                .GetAudioOnlySidecarType(InputDeviceType.DualSense,
                    ConnectionType.BT, DS4Devices.SONY_VID, 0x0CE6,
                    (OutContType)primaryType, dInputOnly: false);

            Assert.AreEqual(OutContType.None, actual);
        }

        [TestMethod]
        [DataRow((int)ConnectionType.USB, 0x054C, 0x0CE6,
            (int)OutContType.ViiperX360, false)]
        [DataRow((int)ConnectionType.BT, 0x1234, 0x0CE6,
            (int)OutContType.ViiperX360, false)]
        [DataRow((int)ConnectionType.BT, 0x054C, 0x0CE6,
            (int)OutContType.ViiperX360, true)]
        public void SidecarIsNotCreatedOutsideSupportedMatrix(
            int connectionType, int vendorId, int productId,
            int primaryType, bool dInputOnly)
        {
            OutContType actual = PlayStationFeatureOutputPolicy
                .GetAudioOnlySidecarType(InputDeviceType.DualSense,
                    (ConnectionType)connectionType, vendorId, productId,
                    (OutContType)primaryType, dInputOnly);

            Assert.AreEqual(OutContType.None, actual);
        }
    }
}
