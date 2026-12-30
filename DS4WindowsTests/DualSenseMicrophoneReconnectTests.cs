using System.Buffers.Binary;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using Concentus;
using Concentus.Enums;
using DS4Windows;
using DS4Windows.InputDevices;

namespace DS4WindowsTests;

[TestClass]
[DoNotParallelize]
public class DualSenseMicrophoneReconnectTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    // Simulate the controller and Windows capture state. Exercise the monitor, codec,
    // routing policy and PCM queue without opening a microphone on the test PC.
    private sealed class Controller : DualSenseDevice
    {
        internal readonly List<bool> Writes = new();

        internal Controller(ushort product) : base(CreateHid(product), "Bluetooth mic")
        {
            conType = ConnectionType.BT;
            deviceType = InputDeviceType.DualSense;
        }

        public override bool SetBluetoothMicrophoneStreaming(bool enabled)
        {
            Writes.Add(enabled);
            return true;
        }

        private static HidDevice CreateHid(ushort product)
        {
            var hid = (HidDevice)RuntimeHelpers.GetUninitializedObject(typeof(HidDevice));
            typeof(HidDevice).GetField("_deviceAttributes", Private).SetValue(hid,
                new HidDeviceAttributes(new NativeMethods.HIDD_ATTRIBUTES
                {
                    VendorID = 0x054C, ProductID = product
                }));
            return hid;
        }
    }

    private sealed class Session : IDisposable
    {
        private readonly ControlService previous = Program.rootHub;
        private readonly bool enabled = Global.DualSenseEnableMicrophonePassthrough[0];
        private readonly byte level = Global.DualSenseMicrophoneVolume[0];
        private readonly byte suppression = Global.DualSenseMicrophoneNoiseSuppression[0];
        internal readonly ViiperOutDevice Owner;
        internal readonly Controller Source;
        internal readonly MemoryStream Wire = new();
        private readonly bool events;

        internal Session(int pid = 0x0DF2, OutContType output = OutContType.ViiperX360)
        {
            Source = new Controller((ushort)pid);
            Assert.IsTrue(ControllerMicrophoneRoutePolicy.IsEligibleBluetoothSource(Source));
            var sidecar = PlayStationFeatureOutputPolicy.GetAudioOnlySidecarType(Source, output, false);
            var route = sidecar == OutContType.None ? output : sidecar;
            var type = route switch
            {
                OutContType.ViiperDualSense => ViiperVirtualDeviceType.DualSense,
                OutContType.ViiperDualSenseEdge => ViiperVirtualDeviceType.DualSenseEdge,
                OutContType.ViiperDS4 => ViiperVirtualDeviceType.DualShock4,
                _ => throw new AssertFailedException("Missing audio route")
            };
            events = type != ViiperVirtualDeviceType.DualShock4;
            Owner = new ViiperOutDevice(route, type, audioOnlySidecar: sidecar != OutContType.None);
            Set("connected", true);
            Set("writerStopRequested", false);
            Set("lastInputDeviceIndex", 0);
            Set("activeStreamSupportsMicrophone", true);
            Set("activeStreamUsesFramedProtocol", true);
            Set("activeStreamFrameVersion", events ? (byte)5 : (byte)3);
            var lifetime = new ViiperVirtualDeviceLifetime(2, "1", 2,
                (_, _) => { }, (_, _) => { }, _ => { }, () => { });
            Set("deviceStream", new ViiperDeviceStream(Wire, Wire, lifetime));
            Set("activeStreamSupportsMicrophoneInterfaceEvents", events);
            Set("physicalDualSenseIdentityPath", Source.HidDevice.DevicePath ?? string.Empty);
            Set("physicalDualSenseIdentityVerified", true);
            var hub = (ControlService)RuntimeHelpers.GetUninitializedObject(typeof(ControlService));
            hub.DS4Controllers = new DS4Device[ControlService.MAX_DS4_CONTROLLER_COUNT];
            hub.DS4Controllers[0] = Source;
            Program.rootHub = hub;
            Global.DualSenseEnableMicrophonePassthrough[0] = true;
            Global.DualSenseMicrophoneVolume[0] = 255;
            Global.DualSenseMicrophoneNoiseSuppression[0] = 0;
        }

        internal void Set(string field, object value) =>
            typeof(ViiperOutDevice).GetField(field, Private).SetValue(Owner, value);
        internal T Get<T>(string field) =>
            (T)typeof(ViiperOutDevice).GetField(field, Private).GetValue(Owner);
        internal object Call(string method, params object[] args) =>
            typeof(ViiperOutDevice).GetMethod(method, Private).Invoke(Owner, args);

        internal void Capture(bool active, ulong generation = 1, long stream = 0)
        {
            if (!events)
            {
                Set("virtualMicrophoneInterfaceActive", active ? 1 : 0);
                return;
            }
            byte[] payload = new byte[9];
            payload[0] = active ? (byte)1 : (byte)0;
            BinaryPrimitives.WriteUInt64LittleEndian(payload.AsSpan(1), generation);
            Call("PublishMicrophoneInterfaceStateEvent", payload, payload.Length, stream);
        }

        internal void Tick() => Call("UpdateBluetoothMicrophoneSource", 0, 0L);

        internal void SimulateReceiveTimeout()
        {
            var monitor = Get<DualSenseMicrophoneRecovery>("microphoneRecovery");
            monitor.Reset();
            monitor.ShouldRestart(Source, Stopwatch.GetTimestamp() - 2 * Stopwatch.Frequency,
                Stopwatch.Frequency, 0, false);
            Tick();
        }

        internal void FeedAndSubmit(bool muted)
        {
            using var encoder = OpusCodecFactory.CreateEncoder(48000, 1,
                OpusApplication.OPUS_APPLICATION_RESTRICTED_LOWDELAY);
            encoder.Bitrate = 56800;
            encoder.UseVBR = false;
            short[] pcm = Enumerable.Range(0, 480).Select(i => (short)(12000 * Math.Sin(i * 0.1))).ToArray();
            byte[] opus = new byte[71];
            Assert.AreEqual(71, encoder.Encode(pcm.AsSpan(), 480, opus.AsSpan(), opus.Length));
            Call("EnsureMicrophoneWriterAlive");
            Call("BluetoothMicrophoneOpusFrameReceived", Source, opus);
            Assert.IsTrue(SpinWait.SpinUntil(() => Get<int>("preparedMicrophoneCount") > 0, 3000));
            Wire.SetLength(0);
            Assert.IsTrue((bool)Call("TryWritePreparedMicrophoneFromWriter", 0L));
            byte[] frame = Wire.ToArray();
            Assert.AreEqual(16 + (events ? 1920 : 320), frame.Length);
            Assert.AreEqual(events ? (byte)5 : (byte)3, frame[4]);
            Assert.AreEqual((byte)2, frame[5]);
            Assert.AreEqual(muted, frame.Skip(16).All(b => b == 0));
        }

        public void Dispose()
        {
            try
            {
                Set("writerStopRequested", true);
                Set("connected", false);
                Get<AutoResetEvent>("microphoneWriterSignal").Set();
                Get<Thread>("microphoneWriterThread")?.Join(3000);
                Call("DetachBluetoothMicrophoneSource");
                Get<ViiperDeviceStream>("deviceStream").Dispose();
            }
            finally
            {
                Program.rootHub = previous;
                Global.DualSenseEnableMicrophonePassthrough[0] = enabled;
                Global.DualSenseMicrophoneVolume[0] = level;
                Global.DualSenseMicrophoneNoiseSuppression[0] = suppression;
            }
        }
    }

    public static IEnumerable<object[]> AudioRoutes()
    {
        foreach (int pid in new[] { 0x0CE6, 0x0DF2 })
        foreach (var output in new[] { OutContType.ViiperDS4, OutContType.ViiperDualSense,
            OutContType.ViiperDualSenseEdge, OutContType.ViiperX360, OutContType.ViiperXboxOne,
            OutContType.ViiperSwitch2Pro })
            yield return new object[] { pid, output };
    }

    [TestMethod]
    [DynamicData(nameof(AudioRoutes))]
    public void ActivityRequiresRecentUnmutedDeliveryToThisControllersRecordingDevice(int pid, OutContType output)
    {
        using var s = new Session(pid, output);
        var hub = Program.rootHub;
        hub.running = true;
        hub.outputDevices = new OutputDevice[ControlService.MAX_DS4_CONTROLLER_COUNT];
        if (s.Owner.IsAudioOnlySidecar)
        {
            var owners = new ViiperOutDevice[ControlService.MAX_DS4_CONTROLLER_COUNT];
            owners[0] = s.Owner;
            typeof(ControlService).GetField("playStationFeatureOutputDevices", Private).SetValue(hub, owners);
        }
        else hub.outputDevices[0] = s.Owner;

        bool Live() => hub.IsControllerMicrophoneForwarding(0, s.Source);
        Assert.IsFalse(Live());
        s.Capture(true);
        s.Tick();
        Assert.IsFalse(Live(), "Capture open without PCM");
        s.FeedAndSubmit(false);
        Assert.IsTrue(Live());
        Assert.IsFalse(hub.IsControllerMicrophoneForwarding(-1, s.Source));
        Assert.IsFalse(hub.IsControllerMicrophoneForwarding(1, s.Source));
        Assert.IsFalse(hub.IsControllerMicrophoneForwarding(0, new Controller((ushort)pid)));
        hub.running = false;
        Assert.IsFalse(Live());
        hub.running = true;
        Global.DualSenseEnableMicrophonePassthrough[0] = false;
        Assert.IsFalse(Live());
        Global.DualSenseEnableMicrophonePassthrough[0] = true;
        Global.DualSenseMicrophoneVolume[0] = 0;
        Assert.IsFalse(Live());
        Global.DualSenseMicrophoneVolume[0] = 255;
        s.Source.SetProfileMicrophoneMuteState(true, true);
        Assert.IsFalse(Live());
        s.FeedAndSubmit(true);
        s.Source.SetProfileMicrophoneMuteState(true, false);
        Assert.IsFalse(Live(), "Muted keepalives are not active audio");
        s.FeedAndSubmit(false);
        Assert.IsTrue(Live());
        s.Capture(false, 2);
        Assert.IsFalse(Live());
        s.Tick();
        s.Capture(true, 3);
        s.Tick();
        Assert.IsFalse(Live(), "Reopening needs a new submission");
        s.FeedAndSubmit(false);
        Assert.IsTrue(Live());
        s.Set("lastForwardedMicrophoneQueuedAt", Stopwatch.GetTimestamp() - Stopwatch.Frequency);
        Assert.IsFalse(Live(), "An open but stalled capture must time out");
        s.FeedAndSubmit(false);
        Assert.IsTrue(Live());
        s.Source.IsRemoving = true;
        Assert.IsFalse(Live());
    }

    [TestMethod]
    [DynamicData(nameof(AudioRoutes))]
    public void ReconnectRecoversWithoutTogglingProfileAndDeliversFreshPcm(int pid, OutContType output)
    {
        using var s = new Session(pid, output);
        s.Tick();
        Assert.IsEmpty(s.Source.Writes);
        s.Capture(true);
        s.Tick();
        s.FeedAndSubmit(false);
        s.Capture(false, 2);
        s.Tick();
        s.Capture(true, 3);
        s.Tick();
        s.SimulateReceiveTimeout();
        s.Tick();
        CollectionAssert.AreEqual(new[] { true, false, true, false, true }, s.Source.Writes);
        s.FeedAndSubmit(false);
        s.Tick();
        Assert.AreEqual(5, s.Source.Writes.Count);
        s.Source.SetProfileMuteButtonState(true, true, true, true, false, false, 0);
        s.Tick();
        s.FeedAndSubmit(true);
        Assert.IsTrue(Global.DualSenseEnableMicrophonePassthrough[0]);
    }

    [TestMethod]
    [DataRow(0x0CE6, OutContType.ViiperX360)]
    [DataRow(0x0DF2, OutContType.ViiperX360)]
    [DataRow(0x0CE6, OutContType.ViiperXboxOne)]
    [DataRow(0x0DF2, OutContType.ViiperXboxOne)]
    [DataRow(0x0CE6, OutContType.ViiperSwitch2Pro)]
    [DataRow(0x0DF2, OutContType.ViiperSwitch2Pro)]
    public void KeyboardProfileKeepsOpenRecordingHandleAndResumesWithoutNewOpenEvent(
        int pid, OutContType output)
    {
        using var s = new Session(pid, output);
        var hub = Program.rootHub;
        bool previous = Global.DinputOnly[0];
        hub.outputDevices = new OutputDevice[ControlService.MAX_DS4_CONTROLLER_COUNT];
        var owners = new ViiperOutDevice[ControlService.MAX_DS4_CONTROLLER_COUNT];
        owners[0] = s.Owner;
        typeof(ControlService).GetField("playStationFeatureOutputDevices", Private).SetValue(hub, owners);
        typeof(ControlService).GetField("playStationFeatureOutputLock", Private).SetValue(hub, new object());
        var ensure = typeof(ControlService).GetMethod("EnsurePlayStationFeatureOutput", Private);
        s.Set("requestedSonyBluetoothHaptics", true);
        try
        {
            s.Capture(true);
            s.Tick();
            s.FeedAndSubmit(false);
            Global.DinputOnly[0] = true;
            s.Set("writerStopRequested", true); // No gamepad writer in this fixture.
            Assert.IsTrue(s.Owner.IsRuntimeConnected && s.Owner.CanReuseForPhysicalController(0));
            Assert.AreSame(s.Owner, ensure.Invoke(hub, new object[] { 0, s.Source }));
            Assert.IsNull(hub.outputDevices[0]);
            Assert.IsTrue(s.Owner.IsAudioOnlySidecar);
            s.Tick();
            CollectionAssert.AreEqual(new[] { true }, s.Source.Writes);

            Global.DualSenseEnableMicrophonePassthrough[0] = false;
            Assert.AreSame(s.Owner, ensure.Invoke(hub, new object[] { 0, s.Source }));
            s.Tick();
            Assert.IsNull(s.Get<DS4Device>("microphoneSourceDevice"));
            CollectionAssert.AreEqual(new[] { true, false }, s.Source.Writes);

            Global.DinputOnly[0] = false;
            Global.DualSenseEnableMicrophonePassthrough[0] = true;
            var primary = Assert.IsInstanceOfType<ViiperOutDevice>(new OutputSlotManager().AllocateController(output));
            typeof(ViiperOutDevice).GetField("connected", Private).SetValue(primary, true);
            typeof(ViiperOutDevice).GetField("deviceStream", Private).SetValue(primary, s.Get<ViiperDeviceStream>("deviceStream"));
            hub.outputDevices[0] = primary;
            Assert.AreSame(s.Owner, ensure.Invoke(hub, new object[] { 0, s.Source }));
            Assert.AreSame(primary, hub.outputDevices[0]);
            s.Set("writerStopRequested", false);
            s.Tick();
            s.FeedAndSubmit(false);
            CollectionAssert.AreEqual(new[] { true, false, true }, s.Source.Writes);
        }
        finally { Global.DinputOnly[0] = previous; }
    }

    [TestMethod]
    public void NoCaptureAfterUserTurnsOffForwardingDuringRestart()
    {
        using var s = new Session();
        s.Capture(true);
        s.Tick();
        s.SimulateReceiveTimeout();
        Global.DualSenseEnableMicrophonePassthrough[0] = false;
        s.Tick();
        CollectionAssert.AreEqual(new[] { true, false }, s.Source.Writes);
        Assert.IsNull(s.Get<DS4Device>("microphoneSourceDevice"));
    }

    [TestMethod]
    public void ClosedCaptureAndStaleOpenCannotRearm()
    {
        using var s = new Session();
        s.Capture(true);
        s.Tick();
        s.SimulateReceiveTimeout();
        s.Capture(false, 2);
        s.Capture(true, 1);
        s.Capture(true, 3, stream: -1);
        s.Tick();
        CollectionAssert.AreEqual(new[] { true, false }, s.Source.Writes);
    }

    [TestMethod]
    public void RestartIsBoundedAndResetsOnFreshPacketsAndNewControllers()
    {
        var recovery = new DualSenseMicrophoneRecovery();
        var source = new Controller(0x0DF2);
        Assert.IsFalse(recovery.ShouldRestart(source, 0, 100, 0, false));
        Assert.IsFalse(recovery.ShouldRestart(source, 99, 100, 0, false));
        Assert.IsTrue(recovery.ShouldRestart(source, 100, 100, 0, false));
        Assert.IsFalse(recovery.ShouldRestart(source, 1000, 100, 0, false));
        Assert.IsFalse(recovery.ShouldRestart(source, 1010, 100, 1005, false));
        Assert.IsTrue(recovery.ShouldRestart(source, 1105, 100, 1005, false));
        source = new Controller(0x0CE6);
        Assert.IsFalse(recovery.ShouldRestart(source, 5000, 100, 0, false));
        Assert.IsFalse(recovery.ShouldRestart(source, 6000, 100, 0, true));
        Assert.IsFalse(recovery.ShouldRestart(source, 6001, 100, 0, false));
        Assert.IsTrue(recovery.ShouldRestart(source, 6100, 100, 0, false));
    }

    [TestMethod]
    public void ReplacedSourceCannotPublishIntoNewControllerInSameSlot()
    {
        using var s = new Session();
        s.Capture(true);
        s.Tick();
        var replacement = new Controller(0x0CE6);
        Program.rootHub.DS4Controllers[0] = replacement;
        s.Tick();
        s.Call("BluetoothMicrophoneOpusFrameReceived", s.Source, new byte[71]);
        Assert.AreEqual(0, s.Get<int>("pendingMicrophoneCount"));
        CollectionAssert.AreEqual(new[] { true, false }, s.Source.Writes);
        CollectionAssert.AreEqual(new[] { true }, replacement.Writes);
    }

    [TestMethod]
    public void CloseAndReopenBeforeMonitorWakesRetiresOldCapture()
    {
        using var s = new Session();
        s.Capture(true);
        s.Tick();
        CollectionAssert.AreEqual(new[] { true }, s.Source.Writes);
        s.Capture(false, 2);
        s.Capture(true, 3);
        s.Tick();
        s.Tick();
        CollectionAssert.AreEqual(new[] { true, false, true }, s.Source.Writes);
    }

    [TestMethod]
    public void DuplicateActiveSnapshotsDoNotInterruptWorkingAudio()
    {
        using var s = new Session();
        s.Capture(true);
        s.Tick();
        s.FeedAndSubmit(false);
        s.Capture(true);
        s.Capture(true, 2);
        s.Tick();
        CollectionAssert.AreEqual(new[] { true }, s.Source.Writes);
        s.FeedAndSubmit(false);
    }

    [TestMethod]
    public void CloseIsHonouredEvenBeforeTheMonitorRuns()
    {
        using var s = new Session();
        s.Capture(true);
        s.Tick();
        s.Call("QueuePreparedMicrophonePayload", new byte[1920], -1L, true);
        s.Capture(false, 2);
        s.Capture(true, 3);
        s.Call("TryWritePreparedMicrophoneFromWriter", 0L);
        Assert.AreEqual(0L, s.Wire.Length);
        s.Call("BluetoothMicrophoneOpusFrameReceived", s.Source, new byte[71]);
        Assert.AreEqual(0, s.Get<int>("pendingMicrophoneCount"));
    }

    [TestMethod]
    public void OldCapturePcmCannotLeakIntoNewCapture()
    {
        using var s = new Session();
        s.Capture(true);
        s.Tick();
        s.Call("QueuePreparedMicrophonePayload", new byte[1920], -1L, true);
        Assert.AreEqual(1, s.Get<int>("preparedMicrophoneCount"));
        s.Capture(false, 2);
        s.Tick();
        s.Capture(true, 3);
        s.Tick();
        Assert.AreEqual(0, s.Get<int>("preparedMicrophoneCount"));
    }
}
