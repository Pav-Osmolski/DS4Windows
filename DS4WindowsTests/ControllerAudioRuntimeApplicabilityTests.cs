using DS4Windows;
using DS4Windows.InputDevices;
using DS4WinWPF.DS4Forms.ViewModels;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace DS4WindowsTests;

[TestClass]
public sealed class ControllerAudioRuntimeApplicabilityTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance |
        BindingFlags.NonPublic;

    [TestMethod]
    [DataRow(InputDeviceType.Switch2Pro, ConnectionType.USB, 0x057E, 0x2069, false)]
    [DataRow(InputDeviceType.Switch2Pro, ConnectionType.BT, 0x057E, 0x2069, false)]
    [DataRow(InputDeviceType.Switch2JoyConLeft, ConnectionType.BT, 0x057E, 0x2067, false)]
    [DataRow(InputDeviceType.Switch2JoyConRight, ConnectionType.BT, 0x057E, 0x2066, false)]
    [DataRow(InputDeviceType.Switch2JoyConJoined, ConnectionType.BT, 0x057E, 0x2067, false)]
    [DataRow(InputDeviceType.SwitchPro, ConnectionType.USB, 0x057E, 0x2009, false)]
    [DataRow(InputDeviceType.DS3, ConnectionType.USB, 0x054C, 0x0268, false)]
    [DataRow(InputDeviceType.DS4, ConnectionType.USB, 0x054C, 0x09CC, false)]
    [DataRow(InputDeviceType.DS4, ConnectionType.BT, 0x054C, 0x09CC, true)]
    [DataRow(InputDeviceType.DS4, ConnectionType.BT, 0x054C, 0x05C4, true)]
    [DataRow(InputDeviceType.DualSense, ConnectionType.USB, 0x054C, 0x0CE6, true)]
    [DataRow(InputDeviceType.DualSense, ConnectionType.BT, 0x054C, 0x0DF2, true)]
    [DataRow(InputDeviceType.DualSense, ConnectionType.BT, 0x1234, 0x0CE6, false)]
    [DataRow(InputDeviceType.DualSense, ConnectionType.USB, 0x054C, 0xFFFF, false)]
    public void UiAndRuntimeUseTheSamePhysicalAudioEligibility(
        InputDeviceType deviceType, ConnectionType connection,
        int vendorId, int productId, bool expected)
    {
        Assert.AreEqual(expected,
            ControllerAudioCapabilityPolicy.SupportsControllerAudio(
                deviceType, connection, vendorId, productId));
        Assert.AreEqual(expected,
            ControllerUiCapabilities.For(deviceType, connection,
                vendorId, productId).SupportsControllerAudio);
        Assert.AreEqual(expected,
            ControllerAudioCapabilityPolicy.SupportsControllerAudio(
                new TestPhysicalDevice(deviceType, connection,
                    vendorId, productId)));
    }

    [TestMethod]
    [DoNotParallelize]
    [DataRow(InputDeviceType.Switch2Pro, ConnectionType.USB)]
    [DataRow(InputDeviceType.Switch2Pro, ConnectionType.BT)]
    [DataRow(InputDeviceType.Switch2JoyConLeft, ConnectionType.BT)]
    [DataRow(InputDeviceType.Switch2JoyConRight, ConnectionType.BT)]
    [DataRow(InputDeviceType.Switch2JoyConJoined, ConnectionType.BT)]
    [DataRow(InputDeviceType.SwitchPro, ConnectionType.USB)]
    [DataRow(InputDeviceType.DS3, ConnectionType.USB)]
    public void InheritedSonySettingsDoNotMakeUnsupportedControllersNeedAttention(
        InputDeviceType deviceType, ConnectionType connection)
    {
        using var profile = new ProfileScope();
        DS4Device device = new TestPhysicalDevice(deviceType, connection,
            deviceType == InputDeviceType.DS4 ? 0x054C : 0x057E,
            deviceType == InputDeviceType.DS4 ? 0x09CC : 0x2069);
        // No audio services are installed in this fake host: querying an
        // inapplicable lane at all is a test failure, not merely a label check.
        ControlService service = Service(device, installAudioServices: false);
        ControllerRuntimeSignals signals = service.GetControllerRuntimeSignals(0);

        Assert.AreEqual(ControllerRuntimeLaneState.NotRequired, signals.Speaker);
        Assert.AreEqual(ControllerRuntimeLaneState.NotRequired, signals.Microphone);
        Assert.AreEqual(ControllerRuntimeLaneState.NotRequired, signals.AudioHaptics);
        Assert.IsTrue(ControllerRuntimeStatusPolicy.Evaluate(signals).IsReady);
        Assert.IsTrue(Global.DualSenseEnableSpeakerOutput[0]);
        Assert.IsTrue(Global.DualSenseEnableMicrophonePassthrough[0]);
        Assert.IsTrue(Global.store.audioHapticsSettings[0].Enabled);
        Assert.IsTrue(Global.store.audioHapticsSettings[0].StreamAppAudioToController,
            "Status evaluation must not rewrite a shared profile's saved choices.");
    }

    [TestMethod]
    [DoNotParallelize]
    [DataRow(InputDeviceType.DS4, ConnectionType.BT)]
    [DataRow(InputDeviceType.DualSense, ConnectionType.BT)]
    [DataRow(InputDeviceType.DualSense, ConnectionType.USB)]
    public void SupportedPhysicalAudioFailuresRemainVisible(
        InputDeviceType deviceType, ConnectionType connection)
    {
        using var profile = new ProfileScope();
        DS4Device device = deviceType == InputDeviceType.DualSense ?
            new TestDualSense(connection) :
            new TestPhysicalDevice(deviceType, connection, 0x054C, 0x09CC);
        ControlService service = Service(device, installAudioServices: true);
        ControllerRuntimeSignals signals = service.GetControllerRuntimeSignals(0);
        Assert.AreEqual(ControllerRuntimeLaneState.Unavailable, signals.Speaker);
        ControllerStartupStatus status = ControllerRuntimeStatusPolicy.Evaluate(signals);
        Assert.IsTrue(status.NeedsAttention);
        StringAssert.Contains(status.Detail, "speaker");

        Global.DualSenseEnableSpeakerOutput[0] = false;
        Global.store.audioHapticsSettings[0].StreamAppAudioToController = false;
        signals = service.GetControllerRuntimeSignals(0);
        Assert.AreEqual(ControllerRuntimeLaneState.NotRequired, signals.Speaker);
        Assert.AreEqual(ControllerRuntimeLaneState.Unavailable, signals.Microphone);
        status = ControllerRuntimeStatusPolicy.Evaluate(signals);
        Assert.IsTrue(status.NeedsAttention);
        StringAssert.Contains(status.Detail, "microphone");

        Global.DualSenseEnableMicrophonePassthrough[0] = false;
        signals = service.GetControllerRuntimeSignals(0);
        Assert.AreEqual(deviceType == InputDeviceType.DualSense ?
            ControllerRuntimeLaneState.Unavailable :
            ControllerRuntimeLaneState.NotRequired, signals.AudioHaptics);
        status = ControllerRuntimeStatusPolicy.Evaluate(signals);
        Assert.AreEqual(deviceType == InputDeviceType.DualSense,
            status.NeedsAttention);
    }

    [TestMethod]
    [DoNotParallelize]
    [DataRow("profileOptionsRefreshQueues")]
    [DataRow("profileColdWorkQueues")]
    public async Task SpeakerReportsStartingWhileProfileRefreshIsPending(string queueField)
    {
        using var profile = new ProfileScope();
        Global.DualSenseEnableMicrophonePassthrough[0] = false;
        Global.store.audioHapticsSettings[0].Enabled = false;
        var service = Service(new TestDualSense(ConnectionType.USB), installAudioServices: true);
        var queue = ((ProfileColdWorkQueue[])typeof(ControlService).GetField(queueField,
            PrivateInstance).GetValue(service))[0];

        int finish = 0;
        Task update = queue.Queue(() => Volatile.Read(ref finish) != 0);
        try
        {
            var signals = service.GetControllerRuntimeSignals(0);
            Assert.AreEqual(ControllerRuntimeLaneState.Starting, signals.Speaker);
            Assert.AreEqual(ControllerStartupStage.StartingSpeaker,
                ControllerRuntimeStatusPolicy.Evaluate(signals).Stage);
            Global.DualSenseEnableSpeakerOutput[0] = false;
            Assert.IsTrue(ControllerRuntimeStatusPolicy.Evaluate(service.GetControllerRuntimeSignals(0)).IsReady);
        }
        finally
        {
            Volatile.Write(ref finish, 1);
            await update.WaitAsync(TimeSpan.FromSeconds(5));
        }

        Global.DualSenseEnableSpeakerOutput[0] = true;
        var failed = ControllerRuntimeStatusPolicy.Evaluate(service.GetControllerRuntimeSignals(0));
        Assert.IsTrue(failed.NeedsAttention);
        StringAssert.Contains(failed.Detail, "speaker");
    }

    [TestMethod]
    public void UnknownLiveIdentityDoesNotBorrowOfflineProfileAudioCapabilities()
    {
        Assert.IsFalse(ControllerAudioCapabilityPolicy.SupportsControllerAudio(null));
        Assert.IsFalse(ControllerAudioCapabilityPolicy.SupportsControllerAudio(
            InputDeviceType.DualSense, ConnectionType.USB, null, null));
        Assert.IsTrue(ControllerUiCapabilities.For(InputDeviceType.DualSense).
            SupportsControllerAudio, "Offline profile editing remains available.");
    }

    [TestMethod]
    [DoNotParallelize]
    public void ServiceReportsMissingProfileUntilRegularOrTemporarySelectionExists()
    {
        using var profile = new ProfileScope();
        var service = Service(new TestPhysicalDevice(InputDeviceType.Switch2Pro,
            ConnectionType.USB, 0x057E, 0x2069), installAudioServices: false);
        Global.ProfilePath[0] = "";
        var signals = service.GetControllerRuntimeSignals(0);
        Assert.IsTrue(signals.PhysicalPresent && signals.PhysicalAlive && signals.PhysicalSynced);
        Assert.IsFalse(signals.ProfileSelected);
        Assert.AreEqual(ControllerStartupStage.ProfileRequired,
            ControllerRuntimeStatusPolicy.Evaluate(signals).Stage);
        Global.ProfilePath[0] = "Chosen profile";
        Assert.IsTrue(ControllerRuntimeStatusPolicy.Evaluate(service.GetControllerRuntimeSignals(0)).IsReady);
        Global.ProfilePath[0] = "";
        Global.useTempProfile[0] = true;
        Global.tempprofilename[0] = "Temporary game profile";
        Assert.IsTrue(ControllerRuntimeStatusPolicy.Evaluate(service.GetControllerRuntimeSignals(0)).IsReady);
        Global.tempprofilename[0] = "";
        Assert.IsFalse(service.GetControllerRuntimeSignals(0).ProfileSelected);
    }

    [TestMethod]
    [DoNotParallelize]
    [DataRow(InputDeviceType.DualSense, ConnectionType.USB)]
    [DataRow(InputDeviceType.DualSense, ConnectionType.BT)]
    [DataRow(InputDeviceType.DS4, ConnectionType.BT)]
    public void OverviewStatusDoesNotWaitBehindSpeakerRuntimeWork(InputDeviceType type, ConnectionType connection)
    {
        using var profile = new ProfileScope();
        DS4Device device = type == InputDeviceType.DualSense ? new TestDualSense(connection) :
            new TestPhysicalDevice(type, connection, 0x054C, 0x09CC);
        var service = Service(device, installAudioServices: true);
        string field = type == InputDeviceType.DualSense ? "dualSenseAudioPassthrough" : "dualShock4AudioPassthrough";
        var audio = typeof(ControlService).GetField(field, PrivateInstance).GetValue(service);
        var gate = audio.GetType().GetField("syncRoot", PrivateInstance).GetValue(audio);
        NonBlockingRuntimeStatusTests.WhileHeld(gate, () => service.GetControllerRuntimeSignals(0),
            signals => Assert.AreEqual(ControllerRuntimeLaneState.Starting, signals.Speaker));
    }

    public static IEnumerable<object[]> BluetoothSpeakerCases =>
        from pid in new[] { 0x05C4, 0x09CC, 0x0CE6, 0x0DF2 }
        from output in Enum.GetValues<OutContType>()
        select new object[] { pid, output };

    [TestMethod]
    [DynamicData(nameof(BluetoothSpeakerCases))]
    [DoNotParallelize]
    public async Task BatteryPreviewChecksPhysicalBluetoothSpeaker(int pid, OutContType output)
    {
        using var profile = new ProfileScope();
        bool ds4 = pid is 0x05C4 or 0x09CC;
        DS4Device device = ds4
            ? new TestPhysicalDevice(InputDeviceType.DS4, ConnectionType.BT, 0x054C, pid)
            : new TestDualSense(ConnectionType.BT, pid);
        device.Synced = true;
        var hub = Service(device, installAudioServices: false);
        var manager = new OutputSlotManager();
        Global.DinputOnly[0] = output == OutContType.None;
        if (!Global.DinputOnly[0]) hub.outputDevices[0] = manager.AllocateController(output);
        var sidecar = PlayStationFeatureOutputPolicy.GetAudioOnlySidecarType(device, output, Global.DinputOnly[0]);
        if (sidecar != OutContType.None)
        {
            var companions = (ViiperOutDevice[])typeof(ControlService)
                .GetField("playStationFeatureOutputDevices", PrivateInstance).GetValue(hub);
            companions[0] = new ViiperOutDevice(sidecar, PlayStationFeatureOutputPolicy.GetViiperType(sidecar), audioOnlySidecar: true);
        }
        var alerts = new BatteryAlertService(hub);
        string status = null;
        alerts.StatusChanged += message => status = message;
        var previous = Global.BatteryAlerts;
        byte previousVolume = Global.DualSenseSpeakerVolume[0];
        try
        {
            var settings = new BatteryAlertSettings { Endpoint = "controller", Volume = 100 };
            settings.Low.Mode = BatteryAlertMode.Sound;
            settings.Full.Mode = BatteryAlertMode.Both;
            Global.BatteryAlerts = settings;
            Global.DualSenseSpeakerVolume[0] = 180;
            string muted = ds4 ? "Increase Speaker volume in Profile Editor > Advanced > Audio."
                : "The controller speaker is muted or its volume is zero. Check Profile Editor > Advanced > Audio and the controller mute button.";
            // The virtual devices are deliberately offline. An audible speaker
            // must reach the ordinary route check without attempting audio I/O.
            const string offline = "This controller has no active native audio route.";
            if (device is DualSenseDevice sense)
            {
                sense.SetProfileAudioAndMuteButtonState(true, 180, 100, false, true, true, false, false, true, true);
                await Check(muted);
                sense.SetProfileAudioAndMuteButtonState(true, 0, 100, false, false, false, false, false, false, false);
                await Check(muted);
                sense.SetProfileAudioAndMuteButtonState(true, 180, 100, false, true, true, true, true, false, false);
            }
            else
            {
                Assert.IsTrue(device.SetDualShock4BluetoothSpeakerStreaming(true, 0, false));
                await Check(muted);
                Assert.IsTrue(device.SetDualShock4BluetoothSpeakerStreaming(true, 1, false));
                await Check(muted); // Gain rounds down to zero in the DS4 report.
                Assert.IsTrue(device.SetDualShock4BluetoothSpeakerStreaming(true, 2, false));
            }
            await Check(offline);
            Global.DualSenseSpeakerVolume[0] = 0;
            await Check(muted);
            await Check(muted, BatteryAlertKind.Low);
            await Check(muted, BatteryAlertKind.Full);
            Global.DualSenseEnableSpeakerOutput[0] = false;
            await Check("Enable 'Stream audio to controller' in Profile Editor > Advanced > Audio and turn off 'Headset only'.");
            Global.DualSenseEnableSpeakerOutput[0] = true;
            Global.DualSenseSpeakerVolume[0] = 180;
            await Check(offline);

            async Task Check(string expected, BatteryAlertKind kind = BatteryAlertKind.Check)
            {
                status = null;
                await alerts.PreviewAsync(0, kind);
                Assert.AreEqual("Battery alert: " + UiText.Get(expected), status);
            }
        }
        finally
        {
            alerts.Stop();
            Global.BatteryAlerts = previous;
            Global.DualSenseSpeakerVolume[0] = previousVolume;
        }
    }

    private static ControlService Service(DS4Device device,
        bool installAudioServices)
    {
        var service = (ControlService)RuntimeHelpers.GetUninitializedObject(
            typeof(ControlService));
        service.DS4Controllers = new[] { device };
        service.outputDevices = new OutputDevice[1];
        SetServiceField("playStationFeatureOutputLock", new object());
        SetServiceField("playStationFeatureOutputDevices", new ViiperOutDevice[1]);
        SetServiceField("profileOptionsRefreshQueues", new[] { new ProfileColdWorkQueue(_ => { }) });
        SetServiceField("profileColdWorkQueues", new[] { new ProfileColdWorkQueue(_ => { }) });
        if (installAudioServices)
        {
            SetServiceField("dualSenseAudioPassthrough", new DualSenseAudioPassthrough());
            SetServiceField("dualShock4AudioPassthrough", new DualShock4AudioPassthrough());
            SetServiceField("dualSenseMicrophonePassthrough", new DualSenseMicrophonePassthrough());
            SetServiceField("audioHapticsService", new AudioHapticsService());
        }
        return service;

        void SetServiceField(string name, object value) =>
            typeof(ControlService).GetField(name, PrivateInstance).
                SetValue(service, value);
    }

    private static HidDevice Hid(int vendorId, int productId)
    {
        var hid = (HidDevice)RuntimeHelpers.GetUninitializedObject(typeof(HidDevice));
        var attributes = new HidDeviceAttributes(new NativeMethods.HIDD_ATTRIBUTES
        {
            VendorID = (ushort)vendorId, ProductID = (ushort)productId,
        });
        typeof(HidDevice).GetField("_deviceAttributes", PrivateInstance).
            SetValue(hid, attributes);
        return hid;
    }

    private sealed class TestPhysicalDevice : DS4Device
    {
        internal TestPhysicalDevice(InputDeviceType type, ConnectionType connection,
            int vendorId, int productId)
            : base("Audio applicability test", type, connection)
        {
            hDevice = Hid(vendorId, productId);
        }

        public override bool IsAlive() => true;
    }

    private sealed class TestDualSense : DualSenseDevice
    {
        internal TestDualSense(ConnectionType connection, int pid = 0x0CE6)
            : base(Hid(0x054C, pid), "DualSense audio applicability test")
        {
            if (pid == 0x0DF2)
                typeof(DualSenseDevice).GetField("subType", PrivateInstance)
                    .SetValue(this, DeviceSubType.DSEdge);
            deviceType = InputDeviceType.DualSense;
            conType = connection;
        }

        public override bool IsAlive() => true;
    }

    private sealed class ProfileScope : IDisposable
    {
        private readonly string selectedProfile = Global.ProfilePath[0];
        private readonly bool temporaryProfile = Global.useTempProfile[0];
        private readonly string temporaryName = Global.tempprofilename[0];
        private readonly bool speaker = Global.DualSenseEnableSpeakerOutput[0];
        private readonly bool microphone = Global.DualSenseEnableMicrophonePassthrough[0];
        private readonly bool dinputOnly = Global.DinputOnly[0];
        private readonly AudioHapticsProfileSettings audio = Global.store.audioHapticsSettings[0];

        internal ProfileScope()
        {
            Global.ProfilePath[0] = "Audio applicability test";
            Global.useTempProfile[0] = false;
            Global.DinputOnly[0] = true;
            Global.DualSenseEnableSpeakerOutput[0] = true;
            Global.DualSenseEnableMicrophonePassthrough[0] = true;
            Global.store.audioHapticsSettings[0] = new AudioHapticsProfileSettings
            {
                Enabled = true, Source = AudioHapticsSourceKind.AppSession,
                StreamAppAudioToController = true,
            };
        }

        public void Dispose()
        {
            Global.ProfilePath[0] = selectedProfile;
            Global.useTempProfile[0] = temporaryProfile;
            Global.tempprofilename[0] = temporaryName;
            Global.DinputOnly[0] = dinputOnly;
            Global.DualSenseEnableSpeakerOutput[0] = speaker;
            Global.DualSenseEnableMicrophonePassthrough[0] = microphone;
            Global.store.audioHapticsSettings[0] = audio;
        }
    }
}
