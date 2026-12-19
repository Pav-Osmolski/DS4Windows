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
            RumbleCalls++;
            LastRightLightFast = rightLightFastMotor;
            LastLeftHeavySlow = leftHeavySlowMotor;
        }
    }

    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private static void SetField(Type type, object instance, string name, object value) =>
        type.GetField(name, PrivateInstance)!.SetValue(instance, value);
}
