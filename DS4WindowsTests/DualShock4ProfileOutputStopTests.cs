using System.Reflection;
using System.Xml.Serialization;
using DS4WinWPF.DS4Control.DTOXml;
using System.Runtime.CompilerServices;
using DS4Windows;
using DS4Windows.InputDevices;
using DS4WinWPF.DS4Control;

namespace DS4WindowsTests;

// Actual DS4 composition and report construction; only the final transport
// admission is replaced. No PostInit, HID handle or hardware.
[TestClass]
public sealed class DualShock4ProfileOutputStopTests
{
    [ClassInitialize]
    public static void InitializeCrcTable(TestContext context) =>
        Crc32Algorithm.InitializeTable(DS4Device.DefaultPolynomial);

    [TestMethod]
    [DataRow(0)] // USB
    [DataRow(1)] // Sony wireless adapter
    [DataRow(2)] // Bluetooth 0x11
    [DataRow(3)] // Bluetooth clone 0x05
    [DataRow(4)] // Bluetooth speaker owner
    [DataRow(5)] // Bluetooth full-duplex audio owner
    public void ProfileDisableSendsOneNeutralThenSuppressesFurtherEffects(int transport)
    {
        var device = new RecordingDevice(transport);
        device.setRumble(120, 230);
        Assert.IsTrue(device.Pump());
        Assert.AreEqual(1, device.Reports.Count);
        Assert.AreEqual((byte)120, device.Reports[0][device.MotorOffset]);
        var features = device.FeatureSet;
        device.ConfigureDualShock4ProfileOutput(false);
        device.SetRumblePreview(true, 255, true, 255);
        Assert.IsTrue(device.Pump());
        Assert.AreEqual(2, device.Reports.Count, "The final stop must reach the existing writer.");
        device.AssertNeutral(device.Reports[1]);
        Assert.AreEqual(features, device.FeatureSet, "A profile is not a hardware capability.");
        device.setRumble(200, 200);
        device.LightBarColor = new DS4Color(100, 200, 255);
        Assert.IsTrue(device.Pump());
        Assert.AreEqual(2, device.Reports.Count, "Even forced refresh must respect disabled output.");
    }

    [TestMethod]
    [DataRow(0, false)]
    [DataRow(2, false)]
    [DataRow(3, true)]
    [DataRow(4, false)]
    [DataRow(5, true)]
    public void FailedNeutralIsNotAcknowledgedAndRetriesOnTheNextWriterPass(int transport, bool throws)
    {
        var device = new RecordingDevice(transport);
        device.setRumble(190, 130);
        device.Pump();
        device.ConfigureDualShock4ProfileOutput(false);
        device.Accept = false;
        device.Throw = throws;
        Assert.IsFalse(device.Pump());
        device.setRumble(255, 255);
        device.Accept = true;
        device.Throw = false;
        Assert.IsTrue(device.Pump());
        Assert.AreEqual(3, device.Reports.Count);
        device.AssertNeutral(device.Reports[1]);
        device.AssertNeutral(device.Reports[2]);
        device.Pump();
        Assert.AreEqual(3, device.Reports.Count);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(2)]
    [DataRow(4)]
    public void ReenablingDoesNotResurrectFeedbackOrPreviewPublishedWhileDisabled(int transport)
    {
        var device = new RecordingDevice(transport);
        device.SetRumblePreview(true, 200, true, 240);
        device.Pump();
        device.ConfigureDualShock4ProfileOutput(false);
        device.Pump();
        device.setRumble(255, 255);
        device.SetRumblePreview(true, 255, true, 255);
        device.ConfigureDualShock4ProfileOutput(true);
        device.Pump();
        Assert.AreEqual((byte)0, device.Reports[^1][device.MotorOffset]);
        Assert.AreEqual((byte)0, device.Reports[^1][device.MotorOffset + 1]);
        device.setRumble(70, 140);
        device.Pump();
        Assert.AreEqual((byte)70, device.Reports[^1][device.MotorOffset]);
        Assert.AreEqual((byte)140, device.Reports[^1][device.MotorOffset + 1]);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(2)]
    [DataRow(4)]
    public void CompletionOfAnOlderStopCannotAcknowledgeAnotherDisable(int transport)
    {
        var device = new RecordingDevice(transport);
        device.setRumble(150, 200);
        device.Pump();
        device.ConfigureDualShock4ProfileOutput(false);
        device.DuringWrite = () =>
        {
            device.ConfigureDualShock4ProfileOutput(true);
            device.ConfigureDualShock4ProfileOutput(false);
        };
        device.Pump();
        device.DuringWrite = null;
        // No new nonzero report was admitted during the rapid toggle, so the
        // accepted old zero already neutralized this same sole-writer lifetime.
        device.Pump();
        Assert.AreEqual(2, device.Reports.Count);
        device.AssertNeutral(device.Reports[1]);
        // A later enabled report is a new possible-active state and MUST stop.
        device.ConfigureDualShock4ProfileOutput(true);
        device.setRumble(100, 100);
        device.Pump();
        device.ConfigureDualShock4ProfileOutput(false);
        device.Pump();
        Assert.AreEqual(4, device.Reports.Count);
        device.AssertNeutral(device.Reports[3]);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(2)]
    [DataRow(4)]
    public void DisablePublicationDoesNotWaitForAnInFlightWriter(int transport)
    {
        var device = new RecordingDevice(transport);
        device.setRumble(200, 100);
        device.DuringWrite = () =>
        {
            Assert.IsTrue(Task.Run(() => device.ConfigureDualShock4ProfileOutput(false))
                .Wait(TimeSpan.FromSeconds(2)), "Profile publication must not take the HID writer lock.");
        };
        device.Pump();
        device.DuringWrite = null;
        device.Pump();
        Assert.AreEqual(2, device.Reports.Count);
        device.AssertNeutral(device.Reports[1]);
    }

    [TestMethod]
    public void ProfilesCannotEnableWritesForImmutableInputOnlyHardware()
    {
        var device = new RecordingDevice(0, VidPidFeatureSet.NoOutputData);
        device.ConfigureDualShock4ProfileOutput(true);
        Assert.IsFalse(device.SupportsPhysicalOutput);
        Assert.IsTrue(device.FeatureSet.HasFlag(VidPidFeatureSet.NoOutputData));
        device.ConfigureDualShock4ProfileOutput(false);
        device.Pump();
        Assert.AreEqual(0, device.Reports.Count);
        // Even an unrelated mutable flag change cannot create the ctor capability.
        device.ModifyFeatureSetFlag(VidPidFeatureSet.NoOutputData, false);
        device.ConfigureDualShock4ProfileOutput(true);
        device.setRumble(200, 200);
        device.Pump();
        Assert.AreEqual(0, device.Reports.Count);
    }

    [TestMethod]
    public void AHardwareOutputFailureFlagStillPreventsTheFinalWrite()
    {
        var device = new RecordingDevice(0);
        device.ModifyFeatureSetFlag(VidPidFeatureSet.NoOutputData, true);
        device.ConfigureDualShock4ProfileOutput(false);
        device.Pump();
        device.ConfigureDualShock4ProfileOutput(true);
        device.Pump();
        Assert.AreEqual(0, device.Reports.Count);
        Assert.IsTrue(device.FeatureSet.HasFlag(VidPidFeatureSet.NoOutputData));
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(2)]
    [DataRow(4)]
    public void DisabledAtStartupDoesNotProbeAnOtherwiseUnprovenOutputInterface(int transport)
    {
        var device = new RecordingDevice(transport);
        device.ConfigureDualShock4ProfileOutput(false);
        device.setRumble(255, 255);
        device.SetRumblePreview(true, 255, true, 255);
        Assert.IsTrue(device.Pump());
        Assert.AreEqual(0, device.Reports.Count);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(2)]
    [DataRow(4)]
    public void RejectedNonzeroRemainsPossiblyActiveUntilStopIsAccepted(int transport)
    {
        var device = new RecordingDevice(transport) { Accept = false };
        device.setRumble(160, 190);
        device.Pump();
        device.ConfigureDualShock4ProfileOutput(false);
        device.Accept = true;
        device.Pump();
        Assert.AreEqual(2, device.Reports.Count);
        device.AssertNeutral(device.Reports[1]);
    }

    [TestMethod]
    public void AudioMailboxOwnsRetryAfterDeviceAdmitsTheStop()
    {
        var device = new RecordingDevice(5);
        device.setRumble(160, 190);
        device.Pump();
        device.AudioMailbox = new DualShock4BluetoothEffectMailbox(78);
        device.ConfigureDualShock4ProfileOutput(false);
        device.Pump();
        byte[] claimed = new byte[78];
        Assert.IsTrue(device.AudioMailbox.TryClaim(claimed, out int length, out long version));
        Assert.AreEqual(78, length);
        device.AssertNeutral(claimed);
        Assert.AreEqual((byte)0xA1, claimed[2]);
        Assert.AreEqual((byte)0xF1, claimed[3]);
        Assert.AreEqual((byte)40, claimed[23]);
        Assert.AreEqual((byte)60, claimed[24]);
        device.AudioMailbox.Reject(version);
        device.Pump();
        Assert.AreEqual(2, device.Reports.Count);
        Assert.IsTrue(device.AudioMailbox.TryClaim(claimed, out _, out long retryVersion));
        Assert.AreEqual(version, retryVersion);
        device.AssertNeutral(claimed);
        device.AudioMailbox.Acknowledge(retryVersion);
        Assert.IsFalse(device.AudioMailbox.HasPending);
    }

    [TestMethod]
    public void AudioModeControlCanOwnActiveMotorsBeforeTheFirstOrdinaryEffectPass()
    {
        var device = new RecordingDevice(5);
        var rumble = new DS4ForceFeedbackState
        {
            RumbleMotorStrengthLeftHeavySlow = 200,
            RumbleMotorStrengthRightLightFast = 100,
        };
        device.SetRumbleState(ref rumble);
        device.PublishAudioModeControl();
        Assert.AreEqual((byte)100, device.Reports[0][6]);
        device.ConfigureDualShock4ProfileOutput(false);
        device.Pump();
        Assert.AreEqual(2, device.Reports.Count);
        device.AssertNeutral(device.Reports[1]);
        // A subsequent mode change while disabled cannot reintroduce motors.
        device.SetRumbleState(ref rumble);
        device.PublishAudioModeControl();
        device.AssertNeutral(device.Reports[2]);
    }

    [TestMethod]
    public void RuntimeInputOnlyFoundationRetainsItsImmutableNoHidPolicy()
    {
        var device = new RuntimeInputOnly();
        var features = device.FeatureSet;
        device.ConfigureDualShock4ProfileOutput(false);
        device.ConfigureDualShock4ProfileOutput(true);
        Assert.AreEqual(features, device.FeatureSet);
        Assert.IsFalse(device.HasHidInterface);
        Assert.IsFalse(device.SupportsPhysicalOutput);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(2)]
    [DataRow(5)]
    [DoNotParallelize]
    // Optimise the measurement loop before warmup, as in the audio pacer
    // tests. Keep normal production tiering and the exact zero-byte limit.
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    public void WarmPolicyTransitionsAndWriterCompositionAllocateNothing(int transport)
    {
        var device = new RecordingDevice(transport) { CaptureReports = false };
        for (int i = 0; i < 2000; i++) Step();
        long allocated;
        // GC allocation-context repair can advance the counter without an
        // object allocation. Isolate only this warmed synchronous measurement;
        // scope failure still fails and the allocation limit stays exactly zero.
        using (StrictAllocationMeasurementScope.Begin())
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 20000; i++) Step();
            allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        }
        Assert.AreEqual(0L, allocated);

        void Step()
        {
            device.ConfigureDualShock4ProfileOutput(true);
            device.setRumble(100, 200);
            device.Pump();
            device.ConfigureDualShock4ProfileOutput(false);
            device.Pump();
            device.Pump();
        }
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(2)]
    [DataRow(5)]
    [DoNotParallelize]
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    public void RealWriterReportCloneStillFailsTheExactZeroAllocationGate(int transport)
    {
        var device = new RecordingDevice(transport) { CaptureReports = false };
        for (int i = 0; i < 2000; i++)
        {
            device.setRumble((byte)i, (byte)(i + 1));
            device.Pump();
        }

        // Warm the same writer's real recording clone and list capacity before
        // measuring one changed report. The clone itself stays inside the gate.
        device.CaptureReports = true;
        device.setRumble(100, 200);
        device.Pump();
        Assert.AreEqual(1, device.Reports.Count);
        device.Reports.Clear();
        device.setRumble(101, 201);
        long allocated;
        using (StrictAllocationMeasurementScope.Begin())
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            device.Pump();
            allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        }

        Assert.AreEqual(1, device.Reports.Count);
        Assert.IsTrue(allocated >= device.Reports[0].Length,
            "The actual writer's managed report clone must remain visible.");
        Assert.ThrowsExactly<AssertFailedException>(() => Assert.AreEqual(0L, allocated));
        GC.KeepAlive(device.Reports);
    }

    [TestMethod, DoNotParallelize]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    [DataRow(4)]
    [DataRow(5)]
    [DataRow(6)] // microphone only
    public void ServiceStopClearsFlashAcrossOutputSelections(int transport)
    {
        int slot = Global.MAX_DS4_CONTROLLER_COUNT - 1;
        var previous = Global.OutContType[slot];
        var lighting = Global.getLightbarSettingsInfo(slot);
        var mode = lighting.mode;
        var settings = lighting.ds4winSettings;
        bool forced = DS4LightBar.forcelight[slot], defaultLight = DS4LightBar.defaultLight;
        try
        {
            lighting.mode = LightbarMode.DS4Win;
            DS4LightBar.forcelight[slot] = DS4LightBar.defaultLight = false;
            lighting.ds4winSettings = new LightbarDS4WinInfo
            {
                useCustomLed = true, m_CustomLed = new DS4Color(41, 92, 173), flashAt = 10
            };
            foreach (var output in Enum.GetValues<OutContType>())
            {
                Global.OutContType[slot] = output;
                var device = new RecordingDevice(transport);
                device.SetBattery(10);
                DS4LightBar.updateLightBar(device, slot);
                Assert.IsTrue(device.Pump());
                int flags = device.MotorOffset - 3;
                byte[] report = device.Reports.Single();
                Assert.AreEqual(4, report[flags] & 4, output.ToString());
                Assert.AreEqual((byte)41, report[flags + 5]);
                Assert.IsTrue(report[flags + 8] > 0 && report[flags + 9] > 0);
                if (transport is 4 or 5)
                {
                    Assert.AreEqual((byte)0xF7, report[3]);
                    device.RetireSpeaker();
                }
                device.IsRemoving = true;
                Assert.IsTrue(device.FlushOnWriter(), output.ToString());
                byte[] final = device.Reports.Last();
                Assert.AreEqual(report[0], final[0]);
                Assert.AreEqual((byte)4, final[flags], "Only flash timings are valid.");
                CollectionAssert.AreEqual(new byte[7], final[(flags + 3)..(flags + 10)]);
                if (flags == 3)
                    Assert.AreEqual(DualShock4BluetoothAudioProtocol.ComputeBluetoothCrc(
                        0xA2, final, final.Length - 4), BitConverter.ToUInt32(final, final.Length - 4));
                device.Pump();
                Assert.AreEqual(2, device.Reports.Count, "Late input must not re-arm the flash.");
            }
        }
        finally
        {
            Global.OutContType[slot] = previous;
            lighting.mode = mode;
            lighting.ds4winSettings = settings;
            DS4LightBar.forcelight[slot] = forced;
            DS4LightBar.defaultLight = defaultLight;
        }
    }

    [TestMethod, DoNotParallelize]
    [DataRow(0, false, false, false, 0, false)]
    [DataRow(0, true, false, true, 0, false)]
    [DataRow(0, true, true, false, 0, false)]
    [DataRow(0, true, false, false, 0, true)]
    [DataRow(0, true, false, false, -10, false)]
    [DataRow(-1, true, false, false, 10, false)]
    [DataRow(101, true, false, false, 100, false)]
    [DataRow(11, true, false, false, 10, false)]
    public void BatteryFlashRequiresAnEnabledAlertAndValidReading(int level,
        bool available, bool pluggedIn, bool unsupported, int threshold, bool flash)
    {
        int slot = Global.MAX_DS4_CONTROLLER_COUNT - 1;
        var lighting = Global.getLightbarSettingsInfo(slot);
        var settings = lighting.ds4winSettings;
        var mode = lighting.mode;
        bool forced = DS4LightBar.forcelight[slot], defaultLight = DS4LightBar.defaultLight;
        try
        {
            DS4LightBar.forcelight[slot] = DS4LightBar.defaultLight = false;
            lighting.mode = LightbarMode.DS4Win;
            lighting.ds4winSettings = new LightbarDS4WinInfo
            {
                m_Led = new DS4Color(0, 100, 10), m_FlashLed = new DS4Color(200, 0, 0),
                flashAt = threshold
            };
            var device = new RecordingDevice(0, unsupported ?
                VidPidFeatureSet.NoBatteryReading : VidPidFeatureSet.DefaultDS4);
            device.SetBattery(level, available, pluggedIn);
            DS4LightBar.updateLightBar(device, slot);
            device.Pump();
            var report = device.Reports.Single();
            Assert.AreEqual(flash, report[9] != 0);
            Assert.AreEqual(flash, report[6] == 200);
        }
        finally
        {
            lighting.mode = mode;
            lighting.ds4winSettings = settings;
            DS4LightBar.forcelight[slot] = forced;
            DS4LightBar.defaultLight = defaultLight;
        }
    }

    [TestMethod, DoNotParallelize]
    [DataRow(OutContType.ViiperDS4, ViiperVirtualDeviceType.DualShock4)]
    [DataRow(OutContType.ViiperDualSense, ViiperVirtualDeviceType.DualSense)]
    [DataRow(OutContType.ViiperDualSenseEdge, ViiperVirtualDeviceType.DualSenseEdge)]
    public void GameLightingHonoursProfileOwnershipAndStopsCleanly(
        OutContType type, ViiperVirtualDeviceType persona)
    {
        const int slot = 0;
        var previousHub = DS4Windows.Program.rootHub;
        var lighting = Global.getLightbarSettingsInfo(slot);
        var mode = lighting.mode;
        bool enabled = Global.EnableOutputDataToDS4[slot];
        try
        {
            var hub = (ControlService)RuntimeHelpers.GetUninitializedObject(typeof(ControlService));
            var device = new RecordingDevice(2);
            hub.DS4Controllers = new DS4Device[] { device };
            DS4Windows.Program.rootHub = hub;
            Global.EnableOutputDataToDS4[slot] = true;
            var output = new ViiperOutDevice(type, persona);
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(ViiperOutDevice).GetField("lastInputDeviceIndex", flags)!.SetValue(output, slot);
            var apply = typeof(ViiperOutDevice).GetMethod("ApplyFeedback", flags)!;
            byte[] feedback = persona == ViiperVirtualDeviceType.DualShock4 ?
                [0, 0, 41, 23, 93, 10, 20] : [0, 0, 41, 23, 93, 0];
            void Send() => apply.Invoke(output, [feedback, feedback.Length, slot, true, null, 0L]);
            lighting.mode = LightbarMode.DS4Win;
            device.LightBarColor = new DS4Color(44, 0, 0);
            Send();
            device.Pump();
            Assert.AreEqual((byte)44, device.Reports.Last()[8]);
            lighting.mode = LightbarMode.Passthru;
            Send();
            DS4LightBar.updateLightBar(device, slot);
            device.Pump();
            var report = device.Reports.Last();
            CollectionAssert.AreEqual(feedback[2..5], report[8..11]);
            bool ds4 = persona == ViiperVirtualDeviceType.DualShock4;
            Assert.AreEqual(ds4 ? 10 : 0, (int)report[11]);
            Assert.AreEqual(ds4 ? 20 : 0, (int)report[12]);
            Assert.IsTrue(device.FlushOnWriter());
            Assert.AreEqual(ds4 ? 3 : 2, device.Reports.Count);
            Assert.AreEqual((byte)0, device.Reports.Last()[11]);
        }
        finally
        {
            lighting.mode = mode;
            Global.EnableOutputDataToDS4[slot] = enabled;
            DS4Windows.Program.rootHub = previousHub;
        }
    }

    [TestMethod]
    public void FailedClearIsRetriedAndSteadyDevicesNeedNoStopReport()
    {
        var device = new RecordingDevice(2);
        device.GetLightbarStateRef().LightBarFlashDurationOn = 12;
        device.Pump();
        device.Accept = false;
        Assert.IsFalse(device.ClearDualShock4FlashForStop());
        device.Pump();
        Assert.IsFalse(device.ClearDualShock4FlashForStop());
        device.Accept = true;
        device.Pump();
        Assert.IsTrue(device.ClearDualShock4FlashForStop());
        Assert.AreEqual(3, device.Reports.Count);
        Assert.AreEqual((byte)4, device.Reports.Last()[3]);

        var steady = new RecordingDevice(0);
        steady.Pump();
        Assert.IsTrue(steady.ClearDualShock4FlashForStop());
        steady.Pump();
        Assert.AreEqual(1, steady.Reports.Count);
    }

    [TestMethod]
    public void AudioEffectsMarkTheEndOfAnIntentionalFlashWithoutRearmingAudio()
    {
        var device = new RecordingDevice(5);
        device.Pump();
        Assert.AreEqual((byte)0xF3, device.Reports.Last()[3]);
        device.GetLightbarStateRef().LightBarFlashDurationOn = 12;
        device.Pump();
        Assert.AreEqual((byte)0xF7, device.Reports.Last()[3]);
        device.GetLightbarStateRef().LightBarFlashDurationOn = 0;
        device.Pump();
        var clear = device.Reports.Last();
        Assert.AreEqual((byte)0xF7, clear[3]);
        Assert.AreEqual((byte)0, clear[11]);
        Assert.AreEqual((byte)0xA1, clear[2]);
        Assert.IsFalse(device.ClearDualShock4FlashForStop());
        device.Pump();
        Assert.AreEqual(3, device.Reports.Count, "Wait until the speaker lane retires.");
    }

    [TestMethod]
    public void DisabledBatteryAlertKeepsTheThresholdAcrossProfileSaveAndLoad()
    {
        var store = new BackingStore();
        var light = store.lightbarSettingInfo[0].ds4winSettings;
        light.FlashThreshold = 30;
        light.BatteryAlertEnabled = false;
        var dto = new ProfileDTO { DeviceIndex = 0 };
        dto.MapFrom(store);
        var serializer = new XmlSerializer(typeof(ProfileDTO), ProfileDTO.GetAttributeOverrides());
        using var text = new StringWriter();
        serializer.Serialize(text, dto);
        StringAssert.Contains(text.ToString(), "<flashBatteryAt>-10</flashBatteryAt>");
        StringAssert.Contains(text.ToString(), "<SavedFlashThreshold>30</SavedFlashThreshold>");
        using var reader = new StringReader(text.ToString());
        var loaded = (ProfileDTO)serializer.Deserialize(reader)!;
        var destination = new BackingStore();
        loaded.DeviceIndex = 0;
        loaded.MapTo(destination);
        var restored = destination.lightbarSettingInfo[0].ds4winSettings;
        Assert.IsFalse(restored.BatteryAlertEnabled);
        restored.BatteryAlertEnabled = true;
        Assert.AreEqual(30, restored.flashAt);
        loaded.SavedFlashThreshold = 0;
        loaded.MapTo(destination);
        Assert.IsFalse(restored.BatteryAlertEnabled);
        Assert.AreEqual(0, restored.FlashThreshold);
    }

    private sealed class RuntimeInputOnly()
        : DS4Device("Runtime input-only", InputDeviceType.Switch2Pro, ConnectionType.USB);

    private sealed class RecordingDevice : DS4Device
    {
        private readonly Func<bool, bool, bool, bool> send;
        private readonly bool hasBluetoothCrc;
        internal readonly List<byte[]> Reports = new();
        internal bool Accept = true;
        internal bool CaptureReports = true;
        internal bool Throw;
        internal Action DuringWrite;
        internal DualShock4BluetoothEffectMailbox AudioMailbox;
        internal int MotorOffset { get; }

        internal RecordingDevice(int transport, VidPidFeatureSet features = VidPidFeatureSet.DefaultDS4)
            : base((HidDevice)RuntimeHelpers.GetUninitializedObject(typeof(HidDevice)),
                "Recording DS4", transport == 3 ? features | VidPidFeatureSet.OnlyOutputData0x05 : features)
        {
            deviceType = InputDeviceType.DS4;
            conType = transport == 0 ? ConnectionType.USB : transport == 1 ? ConnectionType.SONYWA : ConnectionType.BT;
            hasBluetoothCrc = transport >= 2 && transport != 3;
            MotorOffset = hasBluetoothCrc ? 6 : 4;
            outReportBuffer = new byte[hasBluetoothCrc ? 78 : 64];
            outputReport = new byte[outReportBuffer.Length];
            send = typeof(DS4Device).GetMethod("sendOutputReport", BindingFlags.Instance | BindingFlags.NonPublic)!
                .CreateDelegate<Func<bool, bool, bool, bool>>(this);
            if (hasBluetoothCrc)
                typeof(DS4Device).GetField("btOutputPayloadLen", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .SetValue(this, 78);
            if (transport >= 4)
            {
                var audioState = (DualShock4BluetoothAudioState)typeof(DS4Device)
                    .GetField("bluetoothAudioState", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(this)!;
                Assert.IsTrue(audioState.Update(transport != 6, transport >= 5, 60, 50, 40, null));
                Assert.IsTrue(RegisterDualShock4BluetoothAudioControlLane(this, Record, Record));
            }
        }

        internal void SetBattery(int level, bool available = true, bool pluggedIn = false)
        {
            battery = level;
            batteryReadingAvailable = available;
            charging = pluggedIn;
        }

        internal void RetireSpeaker()
        {
            RetireDualShock4BluetoothSpeakerStreaming(0, attemptPhysicalWrite: false);
            UnregisterDualShock4BluetoothAudioControlLane(this);
        }

        internal bool FlushOnWriter()
        {
            using var ready = new ManualResetEventSlim();
            var stopping = typeof(DS4Device).GetField("dualShock4LightbarStopping",
                BindingFlags.Instance | BindingFlags.NonPublic)!;
            ds4Input = new Thread(() =>
            {
                ready.Set();
                if (SpinWait.SpinUntil(() => (int)stopping.GetValue(this)! != 0, 2000))
                    send(true, false, true);
            }) { IsBackground = true };
            ds4Input.Start();
            ready.Wait();
            try { return ClearDualShock4FlashForStop(); }
            finally { ds4Input.Join(); ds4Input = null!; }
        }

        internal bool Pump() => send(true, true, false);
        internal void PublishAudioModeControl()
        {
            var build = typeof(DS4Device).GetMethod("CreateDualShock4BluetoothAudioControlReport",
                BindingFlags.Instance | BindingFlags.NonPublic)!
                .CreateDelegate<Func<DualShock4BluetoothAudioState.Snapshot, byte[], bool, byte[]>>(this);
            Record(build(new DualShock4BluetoothAudioState.Snapshot(true, true, 60, 50, 40), null!, false));
        }
        protected override bool writeOutput() => Record(conType == ConnectionType.BT ? outputReport : outReportBuffer);
        private bool Record(byte[] report)
        {
            if (CaptureReports) Reports.Add((byte[])report.Clone());
            DuringWrite?.Invoke();
            if (Throw) throw new IOException("Injected output rejection");
            return Accept && (AudioMailbox == null || AudioMailbox.TryPublish(report));
        }

        internal void AssertNeutral(byte[] report)
        {
            Assert.AreEqual((byte)0, report[MotorOffset]);
            Assert.AreEqual((byte)0, report[MotorOffset + 1]);
            int flagsOffset = MotorOffset == 6 ? 3 : 1;
            Assert.AreEqual(1, report[flagsOffset] & 7, "Stop rumble without changing lightbar/flash.");
            if (hasBluetoothCrc)
            {
                uint expected = DualShock4BluetoothAudioProtocol.ComputeBluetoothCrc(0xA2, report, report.Length - 4);
                Assert.AreEqual(expected, BitConverter.ToUInt32(report, report.Length - 4));
            }
        }
    }
}
