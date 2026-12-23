using System.Buffers.Binary;
using System.Reflection;
using DS4Windows;
using DS4Windows.InputDevices;

namespace DS4WindowsTests;

[TestClass]
[DoNotParallelize]
public sealed class DsHidMiniDs4wMotionTests
{
    private const int Slot = 7;
    private const int Gravity = SixAxis.ACC_RES_PER_G;
    private (bool Enabled, int Window, bool Adaptive) saved;

    [TestInitialize]
    public void EnableTilt()
    {
        saved = (Global.UseDs3PitchRollSim[Slot], Global.Ds3MotionSmoothingMs[Slot], Global.Ds3AdaptiveSmoothing[Slot]);
        Global.UseDs3PitchRollSim[Slot] = true;
        Global.Ds3MotionSmoothingMs[Slot] = 120;
        Global.Ds3AdaptiveSmoothing[Slot] = true;
    }

    [TestCleanup]
    public void RestoreProfile() =>
        (Global.UseDs3PitchRollSim[Slot], Global.Ds3MotionSmoothingMs[Slot], Global.Ds3AdaptiveSmoothing[Slot]) = saved;

    [TestMethod]
    public void OnlyDsHidMiniDs4wSelectsTheEstimatorOnTheDs4Path()
    {
        var devices = (VidPidInfo[])typeof(DS4Devices)
            .GetField("knownDevices", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null);
        var ds4w = devices.Single(d => d.featureSet.HasFlag(VidPidFeatureSet.DsHidMiniDs4W));
        Assert.AreEqual((0x7331, 1), (ds4w.vid, ds4w.pid));
        Assert.AreEqual(InputDeviceType.DS4, ds4w.inputDevType);
        Assert.IsTrue(ds4w.featureSet.HasFlag(VidPidFeatureSet.NoGyroCalib));
    }

    // DsHidMini presents the same DS4W HID layout for a USB or Bluetooth pad.
    // Exercise both cadences with signed, quantised readings, including slot 8.
    [TestMethod]
    [DataRow(4000, false, 1)]
    [DataRow(4000, true, -1)]
    [DataRow(8000, false, -1)]
    [DataRow(8000, true, 1)]
    public void Ds4wAndCalibratedSxsAgreeOnTiltAndKeepMeasuredYaw(int intervalUs, bool roll, int direction)
    {
        var ds4w = Reader();
        var sxs = Reader();
        var a = new DS4State();
        var b = new DS4State();
        for (int i = 0; i < 12; ++i)
        {
            int x = roll ? direction * i : 0, z = roll ? 0 : direction * i;
            a.totalMicroSec = b.totalMicroSec = (ulong)((i + 1) * intervalUs);
            b.DS3Motion = new DS3MotionSample((ushort)(512 - x), (ushort)(512 - z), 399,
                (ushort)(512 - direction * 123), DS3MotionInputFormat.DsHidMiniCalibrated);
            sxs.HandleDS3Sixaxis(b, intervalUs / 1e6, Slot);
            byte[] report = Report(x * Gravity / 113, z * Gravity / 113, direction * 1440);
            ds4w.HandleDs4Report(report, a, intervalUs / 1e6, VidPidFeatureSet.DsHidMiniDs4W, Slot);
            Assert.AreEqual(-direction * 1440, a.Motion.gyroYawFull);
            Assert.AreEqual(b.Motion.gyroYawFull, a.Motion.gyroYawFull);
            Assert.AreEqual(Tilt(b), Tilt(a));
            Assert.IsNull(a.DS3Motion);
        }

        Assert.AreEqual(-direction, Math.Sign(roll ? a.Motion.gyroRollFull : a.Motion.gyroPitchFull));
        Assert.AreEqual(0, roll ? a.Motion.gyroPitchFull : a.Motion.gyroRollFull);
    }

    [TestMethod]
    public void NativeAndCompatibleDs4ReportsKeepAllThreeMeasuredAxes()
    {
        foreach (var features in new[] { VidPidFeatureSet.DefaultDS4,
            VidPidFeatureSet.NoGyroCalib | VidPidFeatureSet.VendorDefinedDevice })
        {
            var reader = Reader();
            var state = new DS4State();
            for (int i = 0; i < 10; i++)
            {
                var report = Report(50 * i, -20 * i);
                BinaryPrimitives.WriteInt16LittleEndian(report.AsSpan(13), -860);
                BinaryPrimitives.WriteInt16LittleEndian(report.AsSpan(17), 510);
                state.totalMicroSec += 8000;
                reader.HandleDs4Report(report, state, 0.008, features, Slot);
                Assert.AreEqual((-860, -510), Tilt(state));
                Assert.AreEqual(-1440, state.Motion.gyroYawFull);
            }
        }
    }

    [TestMethod]
    [DataRow("disable")]
    [DataRow("profile")]
    [DataRow("disconnect")]
    [DataRow("empty")]
    [DataRow("unassigned")]
    public void FirstReadingAfterInterruptionDoesNotReplayTilt(string reason)
    {
        var reader = Reader();
        var state = new DS4State();
        for (int i = 0; i < 12; ++i)
            Send(reader, state, Report(0, i * 64));
        Assert.IsLessThan(0, state.Motion.gyroPitchFull);

        switch (reason)
        {
            case "disable":
                Global.UseDs3PitchRollSim[Slot] = false;
                Send(reader, state, Report(0, 800));
                Assert.AreEqual((0, 0), Tilt(state));
                Assert.AreEqual(-1440, state.Motion.gyroYawFull);
                Global.UseDs3PitchRollSim[Slot] = true;
                break;
            case "profile":
                Global.BeginProfileSwitchRevision(Slot);
                break;
            case "disconnect":
                state.totalMicroSec += 100_000;
                break;
            case "empty":
                Send(reader, state, new byte[64]);
                Assert.AreEqual((0, 0), Tilt(state));
                Assert.AreEqual(0, state.Motion.gyroYawFull);
                break;
            case "unassigned":
                Send(reader, state, Report(0, 800), -1);
                Assert.AreEqual((0, 0), Tilt(state));
                break;
        }

        Send(reader, state, Report(0, 900));
        Assert.AreEqual((0, 0), Tilt(state));
        Assert.AreEqual(-1440, state.Motion.gyroYawFull);
    }

    [TestMethod]
    public void FastTiltSettlesEarlierWithAdaptiveSmoothing()
    {
        int Tail(int smoothing, bool adaptive)
        {
            Global.Ds3MotionSmoothingMs[Slot] = smoothing;
            Global.Ds3AdaptiveSmoothing[Slot] = adaptive;
            var reader = Reader();
            var state = new DS4State();
            for (int i = 0; i < 24; ++i)
                Send(reader, state, Report(0, Math.Min(i, 15) * 160));
            return state.Motion.gyroPitchFull;
        }

        int fixedTail = Tail(120, false);
        Assert.IsTrue(fixedTail < -500);
        Assert.IsTrue(Math.Abs(Tail(120, true)) < Math.Abs(fixedTail) / 2);
        Assert.AreEqual(0, Tail(0, false));
    }

    [TestMethod]
    public void OnlyMotionCapableOutputsReceiveEstimatedTilt()
    {
        var reader = Reader();
        var state = new DS4State { Cross = true };
        for (int i = 0; i < 12; i++)
            Send(reader, state, Report(i * 50, -i * 80));
        Assert.AreNotEqual(0, state.Motion.gyroPitchFull);
        Assert.AreNotEqual(0, state.Motion.gyroRollFull);
        foreach (var type in Enum.GetValues<ViiperVirtualDeviceType>())
        {
            var enabled = ViiperStatePacketBuilder.Build(type, state, -1);
            var tilt = Tilt(state);
            (state.Motion.gyroPitchFull, state.Motion.gyroRollFull) = (0, 0);
            var measuredOnly = ViiperStatePacketBuilder.Build(type, state, -1);
            (state.Motion.gyroPitchFull, state.Motion.gyroRollFull) = tilt;
            bool carriesTilt = type is ViiperVirtualDeviceType.DualShock4 or ViiperVirtualDeviceType.DualSense
                or ViiperVirtualDeviceType.DualSenseEdge or ViiperVirtualDeviceType.Switch2Pro
                or ViiperVirtualDeviceType.GameCube;
            Assert.AreEqual(carriesTilt, !enabled.SequenceEqual(measuredOnly), type.ToString());
        }
    }

    private static DS4SixAxis Reader()
    {
        var reader = new DS4SixAxis();
        reader.StopContinuousCalibration();
        reader.SixAccelMoved += (_, _) => { };
        return reader;
    }

    private static (int, int) Tilt(DS4State state) => (state.Motion.gyroPitchFull, state.Motion.gyroRollFull);

    private static void Send(DS4SixAxis reader, DS4State state, byte[] report, int slot = Slot)
    {
        state.totalMicroSec += 8000;
        reader.HandleDs4Report(report, state, 0.008, VidPidFeatureSet.DsHidMiniDs4W, slot);
    }

    private static byte[] Report(int x, int z, int yaw = 1440)
    {
        var report = new byte[64];
        report[0] = 1;
        BinaryPrimitives.WriteInt16LittleEndian(report.AsSpan(15), (short)yaw);
        BinaryPrimitives.WriteInt16LittleEndian(report.AsSpan(19), (short)x);
        BinaryPrimitives.WriteInt16LittleEndian(report.AsSpan(21), Gravity);
        BinaryPrimitives.WriteInt16LittleEndian(report.AsSpan(23), (short)z);
        return report;
    }
}
