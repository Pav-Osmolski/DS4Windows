using System.Reflection;
using System.Runtime.CompilerServices;
using DS4Windows;
using DS4Windows.InputDevices;

namespace DS4WindowsTests;

[TestClass]
[DoNotParallelize]
public class DualSenseRumbleOrderingTests
{
    [TestMethod]
    public void LowFrequencyPcmReachesTheLeftHeavyMotor()
    {
        WithRecordingDs4((output, device) =>
        {
            byte[] feedback = BuildToneFrame(60.0);
            ApplyFeedback(output, feedback);

            Assert.IsTrue(device.RumbleCalls > 0, "The PCM frame did not reach the physical rumble path.");
            Assert.IsTrue(device.LastLeftHeavySlow > device.LastRightLightFast,
                $"Low-frequency PCM was routed weaker to the heavy motor ({device.LastLeftHeavySlow}) " +
                $"than to the light motor ({device.LastRightLightFast}).");
        });
    }

    [TestMethod]
    public void HighFrequencyPcmReachesTheRightLightMotor()
    {
        WithRecordingDs4((output, device) =>
        {
            byte[] feedback = BuildToneFrame(750.0);
            ApplyFeedback(output, feedback);

            Assert.IsTrue(device.RumbleCalls > 0, "The PCM frame did not reach the physical rumble path.");
            Assert.IsTrue(device.LastRightLightFast > device.LastLeftHeavySlow,
                $"High-frequency PCM was routed weaker to the light motor ({device.LastRightLightFast}) " +
                $"than to the heavy motor ({device.LastLeftHeavySlow}).");
        });
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void GameResponseShapesThenScalesOnceAndCancelsPendingRelease(bool inverse)
    {
        WithRecordingDs4((_, device) =>
        {
            var previous = Global.RumbleResponse[0];
            var boost = Global.RumbleBoost[0];
            var output = new ViiperOutDevice(OutContType.None, ViiperVirtualDeviceType.DualShock4);
            SetField(typeof(ViiperOutDevice), output, "lastInputDeviceIndex", 0);
            SetField(typeof(ViiperOutDevice), output, "connected", true);
            try
            {
                Global.RumbleResponse[0] = new RumbleResponseSettings(100, 250, 250);
                Global.RumbleBoost[0] = 150;
                Global.InverseRumbleMotors[0] = inverse;
                ApplyFeedback(output, [0, 16, 0, 0, 0, 0, 0]);
                Assert.AreEqual((byte)(inverse ? 96 : 0), device.LastRightLightFast);
                Assert.AreEqual((byte)(inverse ? 0 : 96), device.LastLeftHeavySlow);
                ApplyFeedback(output, new byte[7]);
                Assert.AreEqual(96, device.LastLeftHeavySlow + device.LastRightLightFast);
                output.RemoveFeedback(1);
                Assert.AreEqual(96, device.LastLeftHeavySlow + device.LastRightLightFast);
                output.RemoveFeedback(0);
                Assert.AreEqual(0, device.LastLeftHeavySlow + device.LastRightLightFast);
            }
            finally
            {
                output.RemoveFeedbacks();
                Global.RumbleResponse[0] = previous;
                Global.RumbleBoost[0] = boost;
            }
        });
    }

    [TestMethod]
    [DataRow("normal")]
    [DataRow("profile")]
    [DataRow("disabled")]
    [DataRow("stream")]
    public void GameResponseCannotOutliveItsOwner(string change)
    {
        WithRecordingDs4((_, device) =>
        {
            var previous = Global.RumbleResponse[0];
            var boost = Global.RumbleBoost[0];
            var output = new ViiperOutDevice(OutContType.None, ViiperVirtualDeviceType.DualShock4);
            SetField(typeof(ViiperOutDevice), output, "lastInputDeviceIndex", 0);
            SetField(typeof(ViiperOutDevice), output, "connected", true);
            try
            {
                int minimum = change == "normal" ? 30 : 250;
                Global.RumbleResponse[0] = new RumbleResponseSettings(0, minimum, minimum);
                Global.RumbleBoost[0] = 100;
                ApplyFeedback(output, [80, 40, 0, 0, 0, 0, 0]);
                ApplyFeedback(output, new byte[7]);
                Assert.IsTrue(device.LastRightLightFast > 0);
                if (change == "profile") Global.RumbleResponse[0] = RumbleResponseSettings.Off;
                if (change == "disabled") Global.EnableOutputDataToDS4[0] = false;
                if (change == "stream") SetField(typeof(ViiperOutDevice), output, "streamGeneration", 42L);
                Assert.IsTrue(SpinWait.SpinUntil(() => device.LastLeftHeavySlow + device.LastRightLightFast == 0,
                    change == "normal" ? 1500 : 400));
            }
            finally
            {
                output.RemoveFeedbacks();
                Global.RumbleResponse[0] = previous;
                Global.RumbleBoost[0] = boost;
            }
        });
    }

    private static byte[] BuildToneFrame(double frequencyHz)
    {
        byte[] feedback = new byte[ViiperOutDevice.DualSenseAtomicFeedbackLength];
        const int combinedCarrierOffset = 76;
        feedback[combinedCarrierOffset] = 0x36;
        int sampleOffset = combinedCarrierOffset + 78;
        for (int sample = 0; sample < 32; sample++)
        {
            double radians = 2.0 * Math.PI * frequencyHz * sample / 3000.0;
            byte value = unchecked((byte)(sbyte)Math.Round(Math.Sin(radians) * 80.0));
            feedback[sampleOffset + sample * 2] = value;
            feedback[sampleOffset + sample * 2 + 1] = value;
        }
        return feedback;
    }

    [TestMethod]
    [DataRow(ViiperVirtualDeviceType.Xbox360)]
    [DataRow(ViiperVirtualDeviceType.DualShock3)]
    [DataRow(ViiperVirtualDeviceType.DualShock4)]
    [DataRow(ViiperVirtualDeviceType.DualSense)]
    [DataRow(ViiperVirtualDeviceType.DualSenseEdge)]
    [DataRow(ViiperVirtualDeviceType.GameCube)]
    public void DefaultMotorFeedbackSurvivesPreviewAndRestoringDefaults(ViiperVirtualDeviceType type)
    {
        WithOutput(type, (output, device) =>
        {
            byte[] hit = type switch
            {
                ViiperVirtualDeviceType.Xbox360 or ViiperVirtualDeviceType.DualShock3 => [16, 8],
                ViiperVirtualDeviceType.DualShock4 => [8, 16, 0, 0, 0, 0, 0],
                ViiperVirtualDeviceType.GameCube => new byte[34],
                _ => [8, 16, 0, 0, 0, 0]
            };
            if (type == ViiperVirtualDeviceType.GameCube)
            {
                hit[0] = 16;
                hit[32] = 4;
            }
            var stop = (byte[])hit.Clone();
            stop[0] = stop[1] = 0;
            device.SetRumblePreview(false, 0, true, 48);
            device.ClearRumblePreview();
            foreach (var settings in new[] { RumbleResponseSettings.Off,
                new RumbleResponseSettings(40, 250, 40), new RumbleResponseSettings(0, 0, 0) })
            {
                Global.RumbleResponse[0] = settings;
                int before = device.RumbleCalls;
                ApplyFeedback(output, hit);
                Assert.AreEqual(before + 1, device.RumbleCalls, "An earlier release must not insert an extra stop");
                Assert.AreEqual(settings.Shape(16), device.LastLeftHeavySlow);
                Assert.AreEqual(type == ViiperVirtualDeviceType.GameCube ? (byte)0 : settings.Shape(8),
                    device.LastRightLightFast);
                ApplyFeedback(output, stop);
                Assert.AreEqual(settings.Enabled, device.LastLeftHeavySlow != 0);
            }
        });
    }

    [TestMethod]
    [DataRow("hold")]
    [DataRow("fade")]
    [DataRow("defaults")]
    [DataRow("lift-only")]
    [DataRow("stale")]
    [DataRow("slot")]
    [DataRow("stream")]
    [DataRow("profile")]
    [DataRow("rebind")]
    [DataRow("disabled")]
    [DataRow("cleared")]
    public void FramedDs4RetainsOnlyFreshRequestedMotorEdges(string scenario)
    {
        WithOutput(ViiperVirtualDeviceType.DualShock4, (output, device) =>
        {
            var settings = scenario switch
            {
                "defaults" => new RumbleResponseSettings(0, 0, 0),
                "fade" => new RumbleResponseSettings(0, 0, 250),
                "lift-only" => new RumbleResponseSettings(40, 0, 0),
                _ => new RumbleResponseSettings(0, 250, 0)
            };
            Global.RumbleResponse[0] = settings;
            var buffer = new ViiperFeedbackDispatchBuffer(1, 16, 7);
            Assert.IsNull(output.CapturePendingDs4Rumble([8], 7, 0).Device);
            void Queue(byte[] value, long stream = 1, int slot = 0) =>
                Assert.IsTrue(buffer.QueueControl(value, value.Length, stream, slot,
                    output.CapturePendingDs4Rumble(value, value.Length, 0)));
            Queue([0, 16, 0, 0, 0, 0, 0]);
            Queue([8, 0, 0, 0, 0, 0, 0]);
            if (scenario == "cleared") buffer.ClearPending();
            if (scenario == "disabled") Global.EnableOutputDataToDS4[0] = false;
            byte[] final = [0, 0, 12, 34, 56, 0, 0];
            Queue(final, scenario == "stream" ? 2 : 1, scenario == "slot" ? 1 : 0);
            var latest = new byte[7];
            Assert.IsTrue(buffer.TryTakeControl(latest, out int length, out _, out _, out var pending));
            CollectionAssert.AreEqual(final, latest);
            Assert.IsFalse(buffer.TryTakeControl(latest, out _, out _, out _));
            if (scenario == "profile") Global.RumbleResponse[0] = settings with { };
            if (scenario == "rebind") SetField(typeof(ViiperOutDevice), output, "physicalControllerBindingRevision", 1L);
            // Use a controlled receipt time instead of relying on test runner scheduling.
            long at = Environment.TickCount64 - (scenario == "stale" ? 500 : 0);
            pending = pending with { HeavyAt = at, LightAt = at };
            output.ApplyFeedbackCore(latest, length, 0, true, null, 1, pending);
            bool retain = scenario is "hold" or "fade";
            Assert.AreEqual(retain, device.LastLeftHeavySlow != 0);
            Assert.AreEqual(retain, device.LastRightLightFast != 0);
            Assert.AreEqual(scenario == "disabled" ? 0 : 1, device.RumbleCalls);
        });
    }

    private static void WithOutput(ViiperVirtualDeviceType type, Action<ViiperOutDevice, RecordingDs4> test)
    {
        WithRecordingDs4((_, device) =>
        {
            var previous = Global.RumbleResponse[0];
            byte boost = Global.RumbleBoost[0];
            var output = new ViiperOutDevice(OutContType.None, type);
            SetField(typeof(ViiperOutDevice), output, "lastInputDeviceIndex", 0);
            SetField(typeof(ViiperOutDevice), output, "connected", true);
            try
            {
                Global.RumbleBoost[0] = 100;
                // Only observe writes from these reports, never a scheduled release tick.
                lock (typeof(ViiperOutDevice).GetField("responseGate", PrivateInstance)!.GetValue(output)!)
                    test(output, device);
            }
            finally
            {
                output.RemoveFeedbacks();
                Global.RumbleResponse[0] = previous;
                Global.RumbleBoost[0] = boost;
            }
        });
    }

    private static void ApplyFeedback(ViiperOutDevice output, byte[] feedback) =>
        typeof(ViiperOutDevice).GetMethod("ApplyFeedback", PrivateInstance)!
            .Invoke(output, new object[] { feedback, feedback.Length, 0,
                false, null, 1L });

    private static void WithRecordingDs4(Action<ViiperOutDevice, RecordingDs4> action)
    {
        ControlService previousHub = Program.rootHub;
        bool previousInverse = Global.InverseRumbleMotors[0];
        bool previousOutputEnabled = Global.EnableOutputDataToDS4[0];
        using AudioHapticsService audio = new();
        try
        {
            var device = new RecordingDs4();
            var hub = (ControlService)RuntimeHelpers.GetUninitializedObject(typeof(ControlService));
            hub.DS4Controllers = new DS4Device[4];
            hub.DS4Controllers[0] = device;
            SetField(typeof(ControlService), hub, "audioHapticsService", audio);
            Program.rootHub = hub;
            Global.InverseRumbleMotors[0] = false;
            Global.EnableOutputDataToDS4[0] = true;

            var output = new ViiperOutDevice(OutContType.None, ViiperVirtualDeviceType.DualSense);
            SetField(typeof(ViiperOutDevice), output, "lastInputDeviceIndex", 0);
            action(output, device);
        }
        finally
        {
            Program.rootHub = previousHub;
            Global.InverseRumbleMotors[0] = previousInverse;
            Global.EnableOutputDataToDS4[0] = previousOutputEnabled;
        }
    }

    private sealed class RecordingDs4()
        : DS4Device("Rumble ordering regression test", InputDeviceType.DS4, ConnectionType.BT)
    {
        public int RumbleCalls { get; private set; }
        public byte LastRightLightFast { get; private set; }
        public byte LastLeftHeavySlow { get; private set; }

        public override void setRumble(byte rightLightFastMotor, byte leftHeavySlowMotor)
        {
            base.setRumble(rightLightFastMotor, leftHeavySlowMotor);
            RumbleCalls++;
            LastRightLightFast = rightLightFastMotor;
            LastLeftHeavySlow = leftHeavySlowMotor;
        }
    }

    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private static void SetField(Type type, object instance, string name, object value) =>
        type.GetField(name, PrivateInstance)!.SetValue(instance, value);
}
