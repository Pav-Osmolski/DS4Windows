using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Serialization;
using DS4Windows;
using DS4Windows.DS4Control;
using DS4Windows.InputDevices;
using DS4WinWPF.DS4Control.DTOXml;
using SharpOSC;

namespace DS4WindowsTests;

[TestClass]
[DoNotParallelize]
public sealed class ViiperTouchpadClickTests
{
    private const int Slot = 7;
    private static readonly FieldInfo StoreField = typeof(Global).GetField(
        "m_Config", BindingFlags.Static | BindingFlags.NonPublic)!;
    private BackingStore previousStore;
    private VirtualKBMBase previousHandler;
    private VirtualKBMMapping previousMapping;
    private Mapping.SyntheticState previousGlobal;
    private Mapping.SyntheticState[] previousDevices;
    private DS4StateFieldMapping[] previousFields, previousOutputFields;
    private Mapping.TwoStageTriggerMappingData[] previousLeftStages, previousRightStages;
    private NoHidDevice device;
    private Mouse mouse;
    private ControlService service;
    private RecordingHandler handler;

    [TestInitialize]
    public void Initialize()
    {
        previousStore = Global.store;
        previousHandler = Global.outputKBMHandler;
        previousMapping = Global.outputKBMMapping;
        previousGlobal = Mapping.globalState;
        previousDevices = Mapping.deviceState;
        previousFields = Mapping.fieldMappings;
        previousOutputFields = Mapping.outputFieldMappings;
        previousLeftStages = Mapping.l2TwoStageMappingData;
        previousRightStages = Mapping.r2TwoStageMappingData;
        StoreField.SetValue(null, new BackingStore());
        Global.outputKBMHandler = handler = new RecordingHandler();
        var mapping = new SendInputMapping();
        mapping.PopulateConstants();
        mapping.PopulateMappings();
        Global.outputKBMMapping = mapping;
        Mapping.globalState = new();
        Mapping.deviceState = Enumerable.Range(0, Global.MAX_DS4_CONTROLLER_COUNT)
            .Select(_ => new Mapping.SyntheticState()).ToArray();
        Mapping.fieldMappings = Enumerable.Range(0, Global.MAX_DS4_CONTROLLER_COUNT)
            .Select(_ => new DS4StateFieldMapping()).ToArray();
        Mapping.outputFieldMappings = Enumerable.Range(0, Global.MAX_DS4_CONTROLLER_COUNT)
            .Select(_ => new DS4StateFieldMapping()).ToArray();
        Mapping.l2TwoStageMappingData = Enumerable.Range(0, Global.MAX_DS4_CONTROLLER_COUNT)
            .Select(_ => new Mapping.TwoStageTriggerMappingData()).ToArray();
        Mapping.r2TwoStageMappingData = Enumerable.Range(0, Global.MAX_DS4_CONTROLLER_COUNT)
            .Select(_ => new Mapping.TwoStageTriggerMappingData()).ToArray();
        device = new NoHidDevice();
        mouse = new Mouse(Slot, device);
        service = (ControlService)RuntimeHelpers.GetUninitializedObject(typeof(ControlService));
        service.DS4Controllers = new DS4Device[Global.MAX_DS4_CONTROLLER_COUNT];
        service.DS4Controllers[Slot] = device;
        Global.store.profileActions[Slot].Clear();
        Global.store.profileActionCount[Slot] = 0;
    }

    [TestCleanup]
    public void Cleanup()
    {
        Mapping.DiscardPostMapStickData(Slot);
        StoreField.SetValue(null, previousStore);
        Global.outputKBMHandler = previousHandler;
        Global.outputKBMMapping = previousMapping;
        Mapping.globalState = previousGlobal;
        Mapping.deviceState = previousDevices;
        Mapping.fieldMappings = previousFields;
        Mapping.outputFieldMappings = previousOutputFields;
        Mapping.l2TwoStageMappingData = previousLeftStages;
        Mapping.r2TwoStageMappingData = previousRightStages;
    }

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    public void WireClickFollowsMappedStateRatherThanPhysicalClick(bool physical, bool mapped)
    {
        AssertWireClick(new DS4State { TouchButton = physical, OutputTouchButton = mapped }, mapped);
    }

    [TestMethod]
    [DataRow(TouchpadOutMode.Controls, false)]
    [DataRow(TouchpadOutMode.Controls, true)]
    [DataRow(TouchpadOutMode.Mouse, false)]
    [DataRow(TouchpadOutMode.Mouse, true)]
    [DataRow(TouchpadOutMode.MouseJoystick, false)]
    [DataRow(TouchpadOutMode.MouseJoystick, true)]
    [DataRow(TouchpadOutMode.AbsoluteMouse, false)]
    [DataRow(TouchpadOutMode.AbsoluteMouse, true)]
    [DataRow(TouchpadOutMode.Passthru, false)]
    [DataRow(TouchpadOutMode.Passthru, true)]
    public void TouchpadPolicySurvivesPacketSerialization(TouchpadOutMode mode, bool clickPassthrough)
    {
        Global.TouchOutMode[Slot] = mode;
        Global.TouchClickPassthru[Slot] = clickPassthrough;
        DS4State source = device.getCurrentStateRef();
        source.TouchButton = source.OutputTouchButton = true;
        mouse.touchButtonDown(null, new TouchpadEventArgs(DateTime.UtcNow, true, false, null));
        Assert.IsTrue(source.TouchButton, "The physical observation must remain available.");
        AssertWireClick(Map(source), mode == TouchpadOutMode.Passthru || clickPassthrough);
    }

    [TestMethod]
    [DataRow(300, 300, 0, false)]
    [DataRow(300, 301, 0, true)]
    [DataRow(450, 301, 0, false)]
    [DataRow(450, -451, 0, true)]
    [DataRow(450, 0, -451, true)]
    [DataRow(450, 0, 451, true)]
    public void ButtonSwipeRequiresConfiguredDistance(int distance, int deltaX, int deltaY, bool triggered)
    {
        Global.TouchOutMode[Slot] = TouchpadOutMode.Controls;
        Global.TouchpadSwipeDistance[Slot] = distance;
        DateTime start = DateTime.UtcNow;
        var firstTouch = new Touch(900, 460, 0);
        mouse.touchesBegan(null, new TouchpadEventArgs(start, false, true, firstTouch, null));
        var movedTouch = new Touch(900 + deltaX, 460 + deltaY, 0, firstTouch);
        mouse.touchesMoved(null, new TouchpadEventArgs(start.AddMilliseconds(5), false, true, movedTouch, null));
        Assert.AreEqual(triggered && deltaX > 0, mouse.swipeRight);
        Assert.AreEqual(triggered && deltaX < 0, mouse.swipeLeft);
        Assert.AreEqual(triggered && deltaY > 0, mouse.swipeDown);
        Assert.AreEqual(triggered && deltaY < 0, mouse.swipeUp);
    }

    [TestMethod]
    [DataRow(DS4Controls.TouchLeft, false)]
    [DataRow(DS4Controls.TouchLeft, true)]
    [DataRow(DS4Controls.TouchRight, false)]
    [DataRow(DS4Controls.TouchRight, true)]
    [DataRow(DS4Controls.TouchUpper, false)]
    [DataRow(DS4Controls.TouchUpper, true)]
    [DataRow(DS4Controls.TouchMulti, false)]
    [DataRow(DS4Controls.TouchMulti, true)]
    public void RemappedTouchRegionEmitsOnlyItsSelectedOutput(DS4Controls region, bool controllerClick)
    {
        Global.TouchOutMode[Slot] = TouchpadOutMode.Controls;
        Global.TouchClickPassthru[Slot] = false;
        DS4ControlSettings setting = Global.store.GetDS4CSetting(Slot, region);
        setting.UpdateSettings(false, controllerClick ? (object)X360Controls.TouchpadClick : 0x4D,
            string.Empty, DS4KeyType.None);
        if (!controllerClick) setting.action.actionAlias = 0x4D;
        DS4State source = device.getCurrentStateRef();
        source.TouchButton = source.OutputTouchButton = source.Touch1 = true;
        Touch first = region == DS4Controls.TouchUpper ? null :
            new Touch(region == DS4Controls.TouchRight ? 1500 : 400, 400, 0, null);
        Touch second = region == DS4Controls.TouchMulti ? new Touch(1500, 400, 1, null) : null;
        mouse.touchButtonDown(null, new TouchpadEventArgs(DateTime.UtcNow, true, first != null, first, second));
        Assert.IsTrue(region switch
        {
            DS4Controls.TouchLeft => mouse.leftDown,
            DS4Controls.TouchRight => mouse.rightDown,
            DS4Controls.TouchUpper => mouse.upperDown,
            _ => mouse.multiDown,
        }, "The real touch handler must select the requested region.");
        DS4State mapped = Map(source);
        Mapping.Commit(Slot);
        AssertWireClick(mapped, controllerClick);
        Assert.AreEqual(!controllerClick, handler.Keys.Contains(0x4D));
        source.TouchButton = source.OutputTouchButton = false;
        mouse.touchButtonUp(null, new TouchpadEventArgs(DateTime.UtcNow, false, first != null, first, second));
        AssertWireClick(Map(source), false);
        Mapping.Commit(Slot);
        Assert.AreEqual(0, handler.Keys.Count, "Releasing the touch must release the keyboard mapping.");
    }

    [TestMethod]
    [DataRow(OutContType.ViiperDS4, ViiperVirtualDeviceType.DualShock4, true)]
    [DataRow(OutContType.ViiperDS4, ViiperVirtualDeviceType.DualShock4, false)]
    [DataRow(OutContType.ViiperDualSense, ViiperVirtualDeviceType.DualSense, true)]
    [DataRow(OutContType.ViiperDualSense, ViiperVirtualDeviceType.DualSense, false)]
    [DataRow(OutContType.ViiperDualSenseEdge, ViiperVirtualDeviceType.DualSenseEdge, true)]
    [DataRow(OutContType.ViiperDualSenseEdge, ViiperVirtualDeviceType.DualSenseEdge, false)]
    public void DualShock3SelectSendsAndReleasesTheBoundTouchpadSide(
        OutContType output, ViiperVirtualDeviceType type, bool left)
    {
        X360Controls action = left ? X360Controls.TouchpadClickLeft : X360Controls.TouchpadClickRight;
        string label = left ? "Left Touchpad Click" : "Right Touchpad Click";
        var profile = new BackingStore();
        profile.outputDevType[Slot] = output;
        profile.GetDS4CSetting(Slot, DS4Controls.Share)
            .UpdateSettings(false, action, string.Empty, DS4KeyType.None);
        var dto = new ProfileDTO { DeviceIndex = Slot, SerializeAppAttrs = false };
        dto.MapFrom(profile);
        var serializer = new XmlSerializer(typeof(ProfileDTO), ProfileDTO.GetAttributeOverrides());
        using var writer = new StringWriter();
        serializer.Serialize(writer, dto);
        string xml = writer.ToString();
        StringAssert.Contains(xml, $"<Share>{label}</Share>");
        using var reader = new StringReader(xml);
        var saved = (ProfileDTO)serializer.Deserialize(reader)!;
        saved.DeviceIndex = Slot;
        saved.MapTo(Global.store);
        Assert.AreEqual(action, Global.store.GetDS4CSetting(Slot, DS4Controls.Share).action.actionBtn);

        service.DS4Controllers[Slot] = new NoHidDevice(InputDeviceType.DS3);
        var source = new DS4State();
        var mapped = new DS4State();
        const int sxsOffset = 1;
        byte[] input = new byte[49 + sxsOffset];
        input.AsSpan(6 + sxsOffset, 4).Fill(128);

        bool isDs4 = type == ViiperVirtualDeviceType.DualShock4;
        int touchOffset = isDs4 ? 9 : 11;
        int expectedX = left ? 480 : 1440;
        int expectedY = isDs4 ? 471 : 540;
        uint clickMask = isDs4 ? 0x0002u : 0x00020000u;
        byte trackingId = left ? (byte)126 : (byte)127;
        var scheduler = new ViiperInputScheduler();
        scheduler.Reset(1);
        scheduler.Publish(ViiperMappedInputState.Neutral, 1);
        long timestamp = 1;
        bool previousHeld = false;
        foreach (bool held in new[] { false, true, true, false, true, false })
        {
            input[2 + sxsOffset] = held ? (byte)0x01 : (byte)0x00;
            Assert.IsTrue(DS3InputReportParser.TryReadControls(input, sxsOffset, source));
            Assert.AreEqual(held, source.Share);
            Map(source, mapped);
            byte[] packet = ViiperStatePacketBuilder.Build(type, mapped, Slot);
            if (!isDs4)
            {
                ViiperMappedInputState outputState = ViiperStatePacketBuilder.BuildMappedState(mapped, Slot, type);
                Assert.AreEqual(held != previousHeld, scheduler.Publish(outputState, ++timestamp).IsTransition,
                    "A touchpad press and release must be ordered transitions.");
                previousHeld = held;
            }
            uint buttons = isDs4 ? BinaryPrimitives.ReadUInt16LittleEndian(packet.AsSpan(4))
                : BinaryPrimitives.ReadUInt32LittleEndian(packet.AsSpan(4));
            Assert.AreEqual(held, (buttons & clickMask) != 0, "Touchpad click");
            Assert.AreEqual(0u, buttons & 0x1000, "Select must not also emit the default Share output.");
            Assert.AreEqual(held ? expectedX : 0,
                (int)BinaryPrimitives.ReadUInt16LittleEndian(packet.AsSpan(touchOffset)), "First contact X");
            Assert.AreEqual(held ? expectedY : 0,
                (int)BinaryPrimitives.ReadUInt16LittleEndian(packet.AsSpan(touchOffset + 2)), "First contact Y");
            if (isDs4)
            {
                Assert.AreEqual(held ? (byte)1 : (byte)0, packet[touchOffset + 4], "First contact active");
                Assert.AreEqual((byte)0, packet[touchOffset + 9], "Second contact inactive");
            }
            else
            {
                Assert.AreEqual(held ? trackingId : (byte)0x80, packet[touchOffset + 4], "First contact tracking byte");
                Assert.AreNotEqual(0, packet[touchOffset + 9] & 0x80, "Second contact inactive");
            }
        }
    }

    [TestMethod]
    public void SideBindingsReplacePhysicalContactsOnlyWhileHeld()
    {
        Global.OutContType[Slot] = OutContType.ViiperDS4;
        Global.store.GetDS4CSetting(Slot, DS4Controls.Share)
            .UpdateSettings(false, X360Controls.TouchpadClickLeft, string.Empty, DS4KeyType.None);
        Global.store.GetDS4CSetting(Slot, DS4Controls.Options)
            .UpdateSettings(false, X360Controls.TouchpadClickRight, string.Empty, DS4KeyType.None);
        var source = new DS4State
        {
            Share = true,
            Options = true,
            TrackPadTouch0 = new DS4State.TrackPadTouch { IsActive = true, X = 850, Y = 400 },
        };
        var mapped = new DS4State();
        byte[] packet = ViiperStatePacketBuilder.Build(ViiperVirtualDeviceType.DualShock4, Map(source, mapped), Slot);
        Assert.AreEqual((ushort)480, BinaryPrimitives.ReadUInt16LittleEndian(packet.AsSpan(9)));
        Assert.AreEqual((ushort)1440, BinaryPrimitives.ReadUInt16LittleEndian(packet.AsSpan(14)));
        Assert.AreEqual((byte)1, packet[13]);
        Assert.AreEqual((byte)1, packet[18]);
        Assert.AreEqual((short)850, mapped.TrackPadTouch0.X, "Physical observations remain available.");

        source.Share = source.Options = false;
        packet = ViiperStatePacketBuilder.Build(ViiperVirtualDeviceType.DualShock4, Map(source, mapped), Slot);
        Assert.AreEqual((ushort)850, BinaryPrimitives.ReadUInt16LittleEndian(packet.AsSpan(9)));
        Assert.AreEqual((byte)1, packet[13]);
        Assert.AreEqual((byte)0, packet[18]);
        Assert.AreEqual(0, BinaryPrimitives.ReadUInt16LittleEndian(packet.AsSpan(4)) & 0x0002);
    }

    [TestMethod]
    [DataRow(OutContType.ViiperDualSense, ViiperVirtualDeviceType.DualSense)]
    [DataRow(OutContType.ViiperDualSenseEdge, ViiperVirtualDeviceType.DualSenseEdge)]
    public void DualSenseOutputKeepsEachSideContactIdentityUntilReleased(
        OutContType output, ViiperVirtualDeviceType type)
    {
        Global.OutContType[Slot] = output;
        Global.store.GetDS4CSetting(Slot, DS4Controls.Share)
            .UpdateSettings(false, X360Controls.TouchpadClickLeft, string.Empty, DS4KeyType.None);
        Global.store.GetDS4CSetting(Slot, DS4Controls.Options)
            .UpdateSettings(false, X360Controls.TouchpadClickRight, string.Empty, DS4KeyType.None);
        var source = new DS4State
        {
            Share = true,
            Options = true,
            TrackPadTouch0 = new DS4State.TrackPadTouch
            {
                IsActive = true, X = 850, Y = 400, RawTrackingNum = 22,
            },
        };
        var mapped = new DS4State();
        ViiperMappedInputState both = ViiperStatePacketBuilder.BuildMappedState(Map(source, mapped), Slot, type);
        Assert.AreEqual((ushort)480, both.Touch0.X);
        Assert.AreEqual((ushort)1440, both.Touch1.X);
        Assert.IsTrue(both.Touch0.IsActive);
        Assert.IsTrue(both.Touch1.IsActive);
        Assert.AreNotEqual(both.Touch0.TrackingId, both.Touch1.TrackingId);

        ViiperMappedInputState generic = ViiperStatePacketBuilder.BuildMappedState(
            mapped, Slot, ViiperVirtualDeviceType.GenericJoystick);
        Assert.AreEqual((ushort)850, generic.Touch0.X);
        Assert.AreEqual(0u, generic.Buttons & 0x00020000u);

        source.Share = false;
        ViiperMappedInputState right = ViiperStatePacketBuilder.BuildMappedState(Map(source, mapped), Slot, type);
        Assert.AreEqual(both.Touch1, right.Touch0);
        Assert.IsFalse(right.Touch1.IsActive);
        Assert.AreNotEqual(0u, right.Buttons & 0x00020000u);

        source.Options = false;
        ViiperMappedInputState released = ViiperStatePacketBuilder.BuildMappedState(Map(source, mapped), Slot, type);
        Assert.AreEqual(generic.Touch0, released.Touch0, "The physical contact returns when mapped clicks end.");
        Assert.AreEqual(0u, released.Buttons & 0x00020000u);
    }

    [TestMethod]
    public void ControllerMacroClickSurvivesMappingAndSerialization()
    {
        var flags = BindingFlags.Static | BindingFlags.NonPublic;
        FieldInfo controlsField = typeof(Mapping).GetField("macroControl", flags)!;
        bool[] controls = ((bool[][])controlsField.GetValue(null)!)[Slot];
        bool previous = controls[25];
        try
        {
            controls[25] = true; // The existing controller macro touch-click output.
            AssertWireClick(Map(new DS4State()), true);
            controls[25] = false;
            AssertWireClick(Map(new DS4State()), false);
        }
        finally
        {
            controls[25] = previous;
        }
    }

    [TestMethod]
    [DataRow("touchleft", DS4Controls.TouchLeft, (int)OscTouchpadClicks.Left)]
    [DataRow("touchright", DS4Controls.TouchRight, (int)OscTouchpadClicks.Right)]
    [DataRow("touchupper", DS4Controls.TouchUpper, (int)OscTouchpadClicks.Upper)]
    [DataRow("touchmulti", DS4Controls.TouchMulti, (int)OscTouchpadClicks.Multi)]
    public async Task OscTouchpadPressRunsTheBoundMacro(
        string name, DS4Controls control, int expectedClick)
    {
        OscMappedButtonState buttons = EnableOsc();
        long revision = Global.ReadProfileSwitchRevision(Slot);
        const uint key = 0x4D;
        Global.store.GetDS4CSetting(Slot, control)
            .UpdateSettings(false, new[] { (int)key, (int)key }, string.Empty, DS4KeyType.None);
        var released = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        handler.KeyReleased = (code, wasPressed) =>
        {
            if (code == key) released.TrySetResult(wasPressed);
        };

        string address = $"/ds4windows/{Slot}/mapped-press/{name}";
        var press = new OscMessage(address, 1);
        service.HandleOscControlMessage(press, localSender: false);
        Assert.AreEqual(0UL, buttons.Read(device, revision));

        var received = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int packets = 0;
        using var listener = new OscControlListener(0, (message, local) =>
        {
            service.HandleOscControlMessage(message, local);
            if (++packets == 2) received.TrySetResult();
        });
        using var sender = new UdpClient();
        var endpoint = new IPEndPoint(IPAddress.Loopback, listener.Port);
        await sender.SendAsync(press.GetBytes(), endpoint);
        await sender.SendAsync(new OscMessage(address, 0).GetBytes(), endpoint);
        await received.Task.WaitAsync(TimeSpan.FromSeconds(5));

        var clicks = OscMappedButtonState.GetMappedTouchpadClicks(buttons.Read(device, revision, out var direct));
        Assert.AreEqual((OscTouchpadClicks)expectedClick, clicks);
        Assert.AreEqual(OscTouchpadClicks.None, direct);
        AssertWireClick(Map(new DS4State(), inputTouchpadClicks: clicks), false);
        Assert.IsTrue(await released.Task.WaitAsync(TimeSpan.FromSeconds(5)), "The macro pressed and released its key.");
        clicks = OscMappedButtonState.GetMappedTouchpadClicks(buttons.Read(device, revision));
        Assert.AreEqual(OscTouchpadClicks.None, clicks);
        AssertWireClick(Map(new DS4State(), inputTouchpadClicks: clicks), false);
    }

    [TestMethod]
    public void DirectOscTouchpadPressesKeepBothSidesDistinctAndPreserveShortTaps()
    {
        OscMappedButtonState buttons = EnableOsc();
        long revision = Global.ReadProfileSwitchRevision(Slot);
        string left = $"/ds4windows/{Slot}/press/touchleft";
        string right = $"/ds4windows/{Slot}/press/touchright";
        service.HandleOscControlMessage(new OscMessage(left, 1), localSender: true);
        service.HandleOscControlMessage(new OscMessage(right, 1), localSender: true);
        service.HandleOscControlMessage(new OscMessage(left, 0), localSender: true);
        service.HandleOscControlMessage(new OscMessage(right, 0), localSender: true);

        foreach (var expected in new[] { OscTouchpadClicks.Left, OscTouchpadClicks.Left | OscTouchpadClicks.Right,
                     OscTouchpadClicks.Right, OscTouchpadClicks.None })
        {
            Assert.AreEqual(0UL, buttons.Read(device, revision, out var direct));
            Assert.AreEqual(expected, direct);
            var output = new DS4State();
            OscMappedButtonState.ApplyDirectTouchpadClicks(output, direct);
            AssertWireClick(output, direct != OscTouchpadClicks.None);
            var report = ViiperStatePacketBuilder.BuildMappedState(output, Slot, ViiperVirtualDeviceType.DualSense);
            Assert.AreEqual(expected.HasFlag(OscTouchpadClicks.Left),
                report.Touch0.IsActive && report.Touch0.X == 480);
            Assert.AreEqual(expected.HasFlag(OscTouchpadClicks.Right),
                (report.Touch0.IsActive && report.Touch0.X == 1440) ||
                (report.Touch1.IsActive && report.Touch1.X == 1440));
        }
    }

    [TestMethod]
    public void DirectOscUpperAndMultitouchClicksHaveIndependentPressAndRelease()
    {
        OscMappedButtonState buttons = EnableOsc();
        long revision = Global.ReadProfileSwitchRevision(Slot);
        var sequence = new[]
        {
            ("touchupper", 1, true, TouchpadClickSides.None),
            ("touchmulti", 1, true, TouchpadClickSides.Left | TouchpadClickSides.Right),
            ("touchleft", 1, true, TouchpadClickSides.Left | TouchpadClickSides.Right),
            ("touchmulti", 0, true, TouchpadClickSides.Left),
            ("touchupper", 0, false, TouchpadClickSides.Left),
            ("touchleft", 0, false, TouchpadClickSides.None),
        };

        foreach (var (name, value, upper, sides) in sequence)
        {
            service.HandleOscControlMessage(new OscMessage($"/ds4windows/{Slot}/press/{name}", value),
                localSender: true);
            Assert.AreEqual(0UL, buttons.Read(device, revision, out var direct));
            var output = new DS4State();
            OscMappedButtonState.ApplyDirectTouchpadClicks(output, direct);
            Assert.AreEqual(upper, output.OutputTouchButton);
            Assert.AreEqual(sides, output.OutputTouchpadClickSides);
            AssertWireClick(output, upper || sides != TouchpadClickSides.None);
        }
    }

    private OscMappedButtonState EnableOsc()
    {
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var buttons = new OscMappedButtonState[Global.MAX_DS4_CONTROLLER_COUNT];
        buttons[Slot] = new();
        typeof(ControlService).GetField("oscMappedButtons", flags)!.SetValue(service, buttons);
        typeof(ControlService).GetField("oscState", flags)!
            .SetValue(service, new DS4State[Global.MAX_DS4_CONTROLLER_COUNT]);
        service.running = true;
        Global.setUsingOSCServer(true);
        device.PrimaryDevice = true;
        return buttons[Slot];
    }

    private DS4State Map(DS4State source, DS4State mapped = null,
        OscTouchpadClicks inputTouchpadClicks = OscTouchpadClicks.None)
    {
        source.elapsedTime = .004;
        mapped ??= new DS4State();
        Mapping.MapCustom(Slot, source, mapped, new DS4StateExposed(source), mouse, service,
            Stopwatch.GetTimestamp(), inputTouchpadClicks: inputTouchpadClicks);
        source.CopyExtrasTo(mapped);
        return mapped;
    }

    private static void AssertWireClick(DS4State state, bool expected)
    {
        foreach (var type in new[] { ViiperVirtualDeviceType.DualShock4,
                     ViiperVirtualDeviceType.DualSense, ViiperVirtualDeviceType.DualSenseEdge })
        {
            byte[] packet = ViiperStatePacketBuilder.Build(type, state, -1);
            uint buttons = type == ViiperVirtualDeviceType.DualShock4
                ? BinaryPrimitives.ReadUInt16LittleEndian(packet.AsSpan(4))
                : BinaryPrimitives.ReadUInt32LittleEndian(packet.AsSpan(4));
            uint mask = type == ViiperVirtualDeviceType.DualShock4 ? 2u : 0x20000u;
            Assert.AreEqual(expected, (buttons & mask) != 0, type.ToString());
        }
    }

    private sealed class NoHidDevice : DS4Device
    {
        internal NoHidDevice(InputDeviceType type = InputDeviceType.DualSense)
            : base("Synthetic touchpad mapping", type, ConnectionType.BT) { }
    }

    private sealed class RecordingHandler : VirtualKBMBase
    {
        internal readonly HashSet<uint> Keys = new();
        internal Action<uint, bool> KeyReleased;
        public override bool Connect() => throw new AssertFailedException("No system input allowed.");
        public override bool Disconnect() => throw new AssertFailedException("No system input allowed.");
        public override void MoveRelativeMouse(int x, int y) => Assert.Fail("Unexpected mouse movement.");
        public override void MoveAbsoluteMouse(double x, double y) => Assert.Fail("Unexpected absolute mouse.");
        public override void PerformMouseWheelEvent(int vertical, int horizontal) => Assert.Fail("Unexpected wheel.");
        public override void PerformMouseButtonEvent(uint button) { }
        public override void PerformMouseButtonPress(uint button) { }
        public override void PerformMouseButtonRelease(uint button) { }
        public override void PerformKeyPress(uint key) => Keys.Add(key);
        public override void PerformKeyPressAlt(uint key) => Keys.Add(key);
        public override void PerformKeyRelease(uint key)
        {
            bool wasPressed = Keys.Remove(key);
            KeyReleased?.Invoke(key, wasPressed);
        }
        public override void PerformKeyReleaseAlt(uint key) => Keys.Remove(key);
        public override string GetDisplayName() => "Synthetic touchpad mapping";
        public override string GetIdentifier() => GetDisplayName();
        public override string GetFullDisplayName() => GetDisplayName();
    }
}
