using System.Buffers.Binary;
using DS4Windows;
using DS4Windows.Switch2;

namespace DS4WindowsTests;

[TestClass]
public class Switch2GameCubeTests
{
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void PhysicalReportPreservesAnalogTriggersAndIndependentClicks(bool usb)
    {
        Switch2InputProtocolIdentity identity;
        if (usb)
        {
            Assert.IsFalse(Switch2InputProtocolIdentity.TryCreateFullControllerUsb(
                0x057e, 0x2073, 0x0100, out _), "Reject the virtual revision as physical input.");
            Assert.IsTrue(Switch2InputProtocolIdentity.TryCreateFullControllerUsb(
                0x057e, 0x2073, 0x0101, out identity));
        }
        else
        {
            Assert.IsTrue(Switch2InputProtocolIdentity.TryCreateBluetoothLe(
                Switch2InputCodec.ServiceUuid, Switch2InputCodec.Common05CharacteristicUuid,
                Switch2GattProperty.Notify | Switch2GattProperty.Read,
                Switch2ControllerModel.GameCube, out identity));
        }
        Assert.IsTrue(Switch2InputSessionDescriptor.TryCreate(identity, 7, 8, 1_000_000, out var descriptor));
        Assert.IsTrue(Switch2InputCalibrationSnapshot.TryCreateFallback(
            Switch2ControllerModel.GameCube, 7, out var calibration));

        byte[] body = new byte[64];
        body[0] = 5;
        body[1] = 1;
        body[5] = 0xC4; // A, Z and the right click.
        body[6] = 0x72; // Start, Home, Capture, C.
        body[7] = 0x42; // Up and the left click.
        body[12] = body[15] = 0x08;
        body[13] = body[16] = 0x80;
        body[61] = 120;
        body[62] = 36;

        var session = new Switch2InputSession(descriptor, calibration.WithGameCubeTriggerZero(30, 36));
        Assert.IsTrue(session.TryProcess(descriptor, body.AsSpan(usb ? 0 : 1), 100,
            out var input, out var error), error.ToString());
        Assert.IsTrue(Switch2ProProfileInputMapper.TryMap(input, out var profile, out var mapping), mapping.ToString());
        var state = new DS4State();
        Assert.IsTrue(profile.TryWriteLegacyState(state));
        Assert.IsTrue(state.Cross && state.R1 && state.Options && state.PS && state.Capture && state.DpadUp);
        Assert.IsFalse(state.L1);
        Assert.IsTrue(state.Switch2RawInputStatus.IsGameCube && state.Switch2RawInputStatus.CButton);
        Assert.AreEqual(usb ? (byte)109 : (byte)113, state.L2);
        Assert.AreEqual((byte)0, state.R2);
        Assert.IsTrue(state.L2Btn && state.R2Btn);
        Assert.IsFalse(profile.HasCommonMotion);
        byte[] output = ViiperStatePacketBuilder.Build(ViiperVirtualDeviceType.GameCube, state, -1);
        Assert.AreEqual(0x00132872u, BinaryPrimitives.ReadUInt32LittleEndian(output));
        Assert.AreEqual(usb ? (byte)99 : (byte)103, output[24]);
        Assert.AreEqual((byte)0, output[25]);

        // Slightly short of the nominal ceiling on both triggers, with only
        // the left clicked. The right keeps its own analog value.
        body[1]++;
        body[5] &= 0xbf;
        body[61] = body[62] = 223;
        Assert.IsTrue(session.TryProcess(descriptor, body.AsSpan(usb ? 0 : 1), 200,
            out input, out error), error.ToString());
        Assert.IsTrue(Switch2ProProfileInputMapper.TryMap(input, out profile, out mapping), mapping.ToString());
        Assert.IsTrue(profile.TryWriteLegacyState(state));
        Assert.AreEqual(byte.MaxValue, state.L2);
        Assert.IsTrue(state.L2Btn);
        Assert.IsTrue(state.R2 < byte.MaxValue);
        Assert.IsFalse(state.R2Btn);
    }

    [TestMethod]
    public void UsbRestToleranceClearsIdleWithoutLosingTravelOrClicks()
    {
        Assert.IsTrue(Switch2InputProtocolIdentity.TryCreateFullControllerUsb(
            0x057e, 0x2073, 0x0101, out var identity));
        Assert.IsTrue(Switch2InputSessionDescriptor.TryCreate(identity, 7, 8,
            1_000_000, out var descriptor));
        Assert.IsTrue(Switch2InputCalibrationSnapshot.TryCreateFallback(
            Switch2ControllerModel.GameCube, 7, out var calibration));
        var session = new Switch2InputSession(descriptor, calibration.WithGameCubeUsbTriggerDefaults());
        byte[] report = new byte[64];
        report[0] = 5;
        report[7] = 0x40; // The L click is independent of analog travel.
        byte last = 0;
        for (int raw = 30; raw <= 232; raw++)
        {
            report[1]++;
            report[61] = (byte)raw;
            report[62] = 36;
            Assert.IsTrue(session.TryProcess(descriptor, report, report[1],
                out var input, out var error), error.ToString());
            Assert.IsTrue(Switch2ProProfileInputMapper.TryMap(input, out var profile,
                out var mapping), mapping.ToString());
            var state = new DS4State();
            Assert.IsTrue(profile.TryWriteLegacyState(state));
            Assert.IsTrue(state.L2Btn);
            Assert.AreEqual((byte)0, state.R2);
            Assert.IsTrue(state.L2 >= last);
            Assert.AreEqual(raw > 36, state.L2 > 0);
            last = state.L2;
        }
        Assert.AreEqual(byte.MaxValue, last);
    }

    [TestMethod]
    public void VirtualGameCubeUsesScalarFeedbackWithSwitch2Input()
    {
        Assert.AreEqual(ControllerFeedbackSource.Invalid,
            ViiperOutDevice.GetSwitch2VirtualFeedbackSource(ViiperVirtualDeviceType.GameCube));
        Assert.AreEqual(ControllerFeedbackSource.Xbox360VirtualDevice,
            ViiperOutDevice.GetSwitch2VirtualFeedbackSource(ViiperVirtualDeviceType.Xbox360));
        Assert.AreEqual(ControllerFeedbackSource.Invalid,
            ViiperOutDevice.GetSwitch2VirtualFeedbackSource(ViiperVirtualDeviceType.GenericJoystick));
    }

    [TestMethod]
    public void DualSenseInputUsesPositionalButtonsAndClicksOnlyAtFullTravel()
    {
        var source = new DS4State
        {
            Cross = true, Circle = true, Square = true, Triangle = true,
            LX = 128, LY = 0, RX = 128, RY = 255,
            L2 = 128, L2Btn = true, R2 = 255, R2Btn = true,
        };
        byte[] report = ViiperStatePacketBuilder.Build(ViiperVirtualDeviceType.GameCube, source, -1);
        Assert.AreEqual(0x2Fu, BinaryPrimitives.ReadUInt32LittleEndian(report));
        Assert.AreEqual((ushort)4095, BinaryPrimitives.ReadUInt16LittleEndian(report.AsSpan(6)));
        Assert.AreEqual((ushort)0, BinaryPrimitives.ReadUInt16LittleEndian(report.AsSpan(10)));
        Assert.AreEqual(26, report.Length);
        Assert.AreEqual((byte)116, report[24]);
        Assert.AreEqual((byte)232, report[25]);
        Assert.IsTrue(report.AsSpan(12, 12).IndexOfAnyExcept((byte)0) < 0);
    }

    [TestMethod]
    [DataRow(Switch2Transport.BluetoothLe)]
    [DataRow(Switch2Transport.Usb)]
    public void MotionProjectsToSixAxisAndRoundTripsToGameCubeOutput(Switch2Transport transport)
    {
        bool usb = transport == Switch2Transport.Usb;
        Switch2InputProtocolIdentity identity;
        Assert.IsTrue(usb
            ? Switch2InputProtocolIdentity.TryCreateFullControllerUsb(0x057e, 0x2073, 0x0101, out identity)
            : Switch2InputProtocolIdentity.TryCreateBluetoothLe(
                Switch2InputCodec.ServiceUuid, Switch2InputCodec.Common05CharacteristicUuid,
                Switch2GattProperty.Notify | Switch2GattProperty.Read,
                Switch2ControllerModel.GameCube, out identity));
        Assert.IsTrue(Switch2RuntimeInputDevice.TryCreateFullController(
            Switch2ControllerModel.GameCube, 7, 8, transport, out var runtime, out _));
        Assert.IsTrue(runtime.OutputMapGyro);
        Assert.IsTrue(Switch2InputSessionDescriptor.TryCreate(identity, 7, 8, 1_000_000, out var descriptor));
        Assert.IsTrue(Switch2InputCalibrationSnapshot.TryCreateFallback(
            Switch2ControllerModel.GameCube, 7, out var calibration));
        var session = new Switch2InputSession(descriptor, calibration);
        byte[] report = new byte[64];
        report[0] = 5;
        short[] native = [256, -512, 4096, 1640, -820, 410];
        for (int i = 0; i < native.Length; i++)
            BinaryPrimitives.WriteInt16LittleEndian(report.AsSpan(49 + 2 * i), native[i]);
        var state = new DS4State();
        var projection = new Switch2ProMotionProjection();
        if (usb)
        {
            // A USB report may carry nonzero bytes before the sensor clock starts.
            Assert.IsFalse(ReadMotion(0).HasCommonMotion);
            Assert.IsFalse(ApplyMotion(24));
            Assert.IsFalse(ApplyMotion(24));
            // Clearing a published motion state must preserve the clock observation.
            projection.Reset(state);
        }
        Assert.IsTrue(ApplyMotion(4024));
        Assert.AreEqual(100d, state.Motion.angVelPitch, 0.0001);
        Assert.AreEqual(-50d, state.Motion.angVelRoll, 0.0001);
        Assert.AreEqual(-25d, state.Motion.angVelYaw, 0.0001);
        Assert.AreEqual(-1d, state.Motion.accelYG, 0.0001);

        state.L2 = 255;
        byte[] wire = ViiperStatePacketBuilder.Build(ViiperVirtualDeviceType.GameCube, state, -1);
        for (int i = 0; i < native.Length; i++)
            Assert.AreEqual(native[i], BinaryPrimitives.ReadInt16LittleEndian(wire.AsSpan(12 + i * 2)));
        Assert.AreEqual((byte)232, wire[24]);
        Assert.AreEqual((byte)0, wire[25]);

        state.GyroStickGateOpen = false;
        wire = ViiperStatePacketBuilder.Build(ViiperVirtualDeviceType.GameCube, state, -1);
        Assert.AreEqual((short)4096, BinaryPrimitives.ReadInt16LittleEndian(wire.AsSpan(16)));
        Assert.IsTrue(wire.AsSpan(18, 6).IndexOfAnyExcept((byte)0) < 0);
        Assert.AreEqual((byte)232, wire[24]);

        if (usb)
        {
            Assert.IsFalse(ApplyMotion(4024));
            Assert.IsFalse(ApplyMotion(24));
            Assert.IsTrue(ApplyMotion(4024));
            Assert.IsFalse(ApplyMotion(0));
        }

        short[] stationary = [0, 0, 4096, 8, -4, 2];
        for (int i = 0; i < stationary.Length; i++)
            BinaryPrimitives.WriteInt16LittleEndian(report.AsSpan(49 + 2 * i), stationary[i]);
        runtime.Report += (_, _) => { };
        runtime.StartUpdate();
        for (uint i = 1; i <= 20; i++)
            Assert.IsTrue(runtime.TryPublishPro(ReadMotion(50_000 * i, 1_000_000 + 50_000 * i)));
        Assert.IsGreaterThan(0L, runtime.ContinuousGyroCalibrationElapsedMilliseconds);
        var baseline = runtime.GyroCalibrationRevisions;
        runtime.ResetContinuousGyroCalibration();
        Assert.AreEqual(0L, runtime.ContinuousGyroCalibrationElapsedMilliseconds);
        for (uint i = 21; i <= 125; i++)
            Assert.IsTrue(runtime.TryPublishPro(ReadMotion(50_000 * i, 1_000_000 + 50_000 * i)));
        Assert.AreNotEqual(baseline, runtime.GyroCalibrationRevisions);

        bool ApplyMotion(uint timestamp) => projection.TryApply(ReadMotion(timestamp), state,
            magnetometerYawAssistEnabled: false, virtualGyroSoftDeadzone: 0,
            horizonStabilizationEnabled: false);

        Switch2ProProfileInputFrame ReadMotion(uint timestamp, long? qpc = null)
        {
            report[1]++;
            BinaryPrimitives.WriteUInt32LittleEndian(report.AsSpan(43), timestamp);
            Assert.IsTrue(session.TryProcess(descriptor, report.AsSpan(usb ? 0 : 1),
                qpc ?? 50_000 + report[1] * 4_000, out var input, out var error), error.ToString());
            Assert.IsTrue(Switch2ProProfileInputMapper.TryMap(input, out var profile, out var mapping),
                mapping.ToString());
            return profile;
        }
    }

    [TestMethod]
    public void RumblePacketsAreSpecificToTransportAndCanStop()
    {
        byte[] usb = new byte[64];
        Switch2GameCubeRumble.WriteUsb(7, false, usb);
        CollectionAssert.AreEqual(new byte[] { 3, 0x67, 0, 1, 0 }, usb[..5]);
        Assert.IsTrue(Switch2GameCubeRumble.IsValidUsbReport(Switch2ControllerModel.GameCube, usb));
        Switch2GameCubeRumble.WriteUsb(8, true, usb);
        CollectionAssert.AreEqual(new byte[] { 3, 0x58, 0, 0, 0 }, usb[..5]);
        Assert.IsTrue(Switch2GameCubeRumble.IsValidUsbReport(Switch2ControllerModel.GameCube, usb));
        Assert.IsFalse(Switch2GameCubeRumble.IsValidUsbReport(Switch2ControllerModel.ProController2, usb));
        usb[2] = 1;
        Assert.IsFalse(Switch2GameCubeRumble.IsValidUsbReport(Switch2ControllerModel.GameCube, usb));

        byte[] bluetooth = new byte[Switch2GameCubeRumble.BluetoothReportLength];
        Switch2GameCubeRumble.WriteBluetooth(0x19, false, bluetooth);
        CollectionAssert.AreEqual(new byte[] { 0, 0x59, 1, 0, 0 }, bluetooth[..5]);
        Assert.IsTrue(bluetooth.AsSpan(3).IndexOfAnyExcept((byte)0) < 0);
        Switch2GameCubeRumble.WriteBluetooth(10, true, bluetooth);
        CollectionAssert.AreEqual(new byte[] { 0, 0x5A, 0, 0, 0 }, bluetooth[..5]);
        Assert.IsTrue(bluetooth.AsSpan(2).IndexOfAnyExcept((byte)0) < 0);
        Assert.AreEqual(42, Switch2BluetoothHdRumblePhysicalWriter.PayloadLengthFor(Switch2ControllerModel.GameCube));
        Assert.AreEqual(new Guid("3f8fb670-ab25-45bf-b540-38c72834d064"),
            Switch2BluetoothHdRumblePhysicalWriter.CharacteristicUuidFor(Switch2ControllerModel.GameCube));
    }
}
