using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Serialization;
using DS4Windows;
using DS4Windows.InputDevices;
using DS4Windows.Switch2;
using DS4WinWPF.DS4Control.DTOXml;
using DS4WinWPF.DS4Forms.ViewModels;
using Windows.Gaming.Input;

namespace DS4WindowsTests;

[TestClass]
[DoNotParallelize]
public sealed class EightPlayerTests
{
    [TestMethod]
    public void EveryOutputCanInheritOrOverrideEitherGroupWithoutChangingProfile()
    {
        var choices = OutputControllerChoice.All.Select(c => c.Type).ToArray();
        CollectionAssert.AreEquivalent(Enum.GetValues<OutContType>().Where(ViiperOutDevice.IsViiperType).ToArray(), choices);
        foreach (var choice in OutputControllerChoice.All)
            Assert.AreEqual(choice.Name, choice.ToString(), "UI automation should announce the controller name.");
        Assert.AreEqual(OutContType.None, MultiplayerRouting.Parse("X360, DS4"));
        foreach (var first in choices.Prepend(OutContType.None))
        foreach (var last in choices.Prepend(OutContType.None))
        foreach (var saved in choices)
        {
            var policy = new MultiplayerRouting(true, first, last);
            for (int i = 0; i < 8; i++)
            {
                var selected = i < 4 ? first : last;
                Assert.AreEqual(selected == OutContType.None ? saved : selected, policy.Resolve(i, saved, false));
                Assert.AreEqual(saved, policy.Resolve(i, saved, true));
                Assert.AreEqual(OutContType.None, policy.Resolve(i, OutContType.None, false));
                Assert.AreEqual(saved, new MultiplayerRouting(false, first, last).Resolve(i, saved, false));
            }
            Assert.AreEqual(saved, policy.Resolve(Global.TEST_PROFILE_INDEX, saved, false));
            Assert.AreEqual(saved, policy.Resolve(-1, saved, false));
        }
    }

    [TestMethod]
    public void EightOwnersKeepIndependentSlotsAcrossRemovalAndReplacement()
    {
        Assert.AreEqual(8, ControlService.CURRENT_DS4_CONTROLLER_LIMIT);
        var table = new InputControllerRegistrationTable(8);
        Assert.IsTrue(table.TryOpen(1, out _));
        var slots = new ControllerSlotManager();
        var devices = new DS4Device[8];
        var admission = new ControlServiceInputSlotAdmission(table, devices, slots);
        var manager = new OutputSlotManager();
        var bound = new OutputDevice[8];
        var policy = new MultiplayerRouting(true, OutContType.ViiperX360, OutContType.ViiperDS4);
        try
        {
            for (int i = 0; i < 8; i++)
            {
                var device = (DS4Device)RuntimeHelpers.GetUninitializedObject(typeof(DS4Device));
                Assert.IsTrue(admission.TryClaimLegacySlot(i, device));
                slots.AddController(device, i);
                var type = policy.Resolve(i, OutContType.ViiperDualSense, false);
                var output = new TestOutput(type);
                var slot = manager.DeferredPlugin(output, i, $"P{i + 1}", bound, type);
                Assert.AreEqual(i, slot.InputIndex);
                Assert.AreEqual(type, slot.CurrentType);
                Assert.IsTrue(manager.IsExactBoundOutput(output, i));
            }
            Assert.AreEqual(8, bound.Distinct().Count());
            Assert.IsNull(manager.FindOpenSlot());
            Assert.IsFalse(admission.TryClaimLegacySlot(8, devices[0]));
            var eighth = devices[7];
            var old = devices[2];
            slots.RemoveController(old, 2);
            Assert.IsTrue(admission.TryReleaseLegacySlot(2, old));
            manager.DeferredRemoval(bound[2], 2, bound);
            Assert.IsTrue(admission.TryClaimLegacySlot(2, (DS4Device)RuntimeHelpers.GetUninitializedObject(typeof(DS4Device))));
            Assert.IsFalse(admission.TryReleaseLegacySlot(2, old));
            Assert.IsNotNull(manager.DeferredPlugin(new TestOutput(OutContType.ViiperX360), 2, "New", bound, OutContType.ViiperX360));
            Assert.AreSame(eighth, devices[7]);
            Assert.IsTrue(manager.IsExactBoundOutput(bound[7], 7));
        }
        finally { manager.Stop(); }
    }

    private sealed class TestOutput(OutContType type) : OutputDevice
    {
        public override void Connect() => connected = true;
        public override void Disconnect() => connected = false;
        public override string GetDeviceType() => type.ToString();
        public override void ResetState(bool submit = true) { }
        public override void RemoveFeedbacks() { }
        public override void RemoveFeedback(int inIdx) { }
        public override void ConvertandSendReport(DS4State state, int device) { }
    }

    [TestMethod]
    public void AllVirtualDevicesBindEachPhysicalSlotWithoutOverwritingProfile()
    {
        // Use the actual output factory and binding code, without connecting
        // a virtual USB device or opening a physical HID interface.
        const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
        var previous = DS4Windows.Program.rootHub;
        var hub = (ControlService)RuntimeHelpers.GetUninitializedObject(typeof(ControlService));
        hub.DS4Controllers = new DS4Device[8];
        var saved = Global.OutContType.ToArray();
        var disabled = Global.DinputOnly.ToArray();
        var factory = new OutputSlotManager();
        try
        {
            DS4Windows.Program.rootHub = hub;
            // Identity-only shells exercise both groups and the exact physical
            // target retained for DualSense feedback. No native handles.
            var inputs = Enum.GetValues<InputDeviceType>().Append(InputDeviceType.DualSense).ToArray();
            foreach (int start in new[] { 0, 8 })
            {
                for (int slot = 0; slot < 8; slot++)
                {
                    Global.DinputOnly[slot] = false;
                    Global.OutContType[slot] = OutContType.ViiperDualSense;
                    int index = (start + slot) % inputs.Length;
                    hub.DS4Controllers[slot] = InputShell(inputs[index], index == inputs.Length - 1, slot);
                }
                VerifyBindings();
            }
        }
        finally
        {
            DS4Windows.Program.rootHub = previous;
            saved.CopyTo(Global.OutContType, 0);
            disabled.CopyTo(Global.DinputOnly, 0);
        }

        void VerifyBindings()
        {
            foreach (var choice in OutputControllerChoice.All)
            {
                var policy = new MultiplayerRouting(true, choice.Type, choice.Type);
                typeof(ControlService).GetField("routing", fields).SetValue(hub, policy);
                var ids = new HashSet<string>();
                for (int i = 0; i < 8; i++)
                {
                    var output = (ViiperOutDevice)factory.AllocateController(Global.RuntimeOutput(i));
                    Assert.AreEqual(choice.Type, output.OutputType);
                    output.BindPhysicalController(i);
                    Assert.AreEqual(i, (int)typeof(ViiperOutDevice).GetField("lastInputDeviceIndex", fields).GetValue(output));
                    Assert.AreSame(hub.DS4Controllers[i] as DualSenseDevice,
                        typeof(ViiperOutDevice).GetField("publishedPhysicalControllerTargetDevice", fields).GetValue(output));
                    if (choice.Type == OutContType.ViiperGenericJoystick)
                    {
                        string id = (string)typeof(ViiperOutDevice).GetField("genericJoystickInstanceId", fields).GetValue(output);
                        Assert.IsFalse(string.IsNullOrWhiteSpace(id));
                        Assert.IsTrue(ids.Add(id));
                    }
                    Assert.AreEqual(OutContType.ViiperDualSense, Global.OutContType[i]);
                }
            }
        }

        static DS4Device InputShell(InputDeviceType input, bool edge, int slot)
        {
            var type = input switch
            {
                InputDeviceType.DS4 => typeof(DS4Device),
                InputDeviceType.DS3 => typeof(DS3Device),
                InputDeviceType.DualSense => typeof(DualSenseDevice),
                InputDeviceType.SwitchPro => typeof(SwitchProDevice),
                InputDeviceType.JoyConL or InputDeviceType.JoyConR or InputDeviceType.JoyConGrip => typeof(JoyConDevice),
                _ => typeof(Switch2RuntimeInputDevice)
            };
            var device = (DS4Device)RuntimeHelpers.GetUninitializedObject(type);
            typeof(DS4Device).GetField("deviceType", fields).SetValue(device, input);
            if (device is Switch2RuntimeInputDevice)
                type.GetField("profileLinkId", fields).SetValue(device, $"S2-test-{slot}");
            else
                typeof(DS4Device).GetField("Mac", fields).SetValue(device, $"02:11:22:33:44:{slot:X2}");
            if (edge) type.GetField("subType", fields).SetValue(device, DualSenseDevice.DeviceSubType.DSEdge);
            return device;
        }
    }

    [TestMethod]
    public void WarnOnlyOnCrossingXboxLimit()
    {
        var warning = new XInputCapacityWarning();
        foreach (var choice in OutputControllerChoice.All)
            Assert.AreEqual(choice.Type is OutContType.ViiperXboxOne or OutContType.ViiperX360,
                XInputCapacityWarning.IsXbox(choice.Type));
        Assert.IsFalse(warning.Update(4));
        Assert.IsTrue(warning.Update(5));
        Assert.IsFalse(warning.Update(8));
        Assert.IsFalse(warning.Update(5));
        Assert.IsFalse(warning.Update(4));
        Assert.IsTrue(warning.Update(6));
    }

    [TestMethod]
    public void SettingsPreserveEightProfilesAndFallBackOnInvalidOrMissingPreferences()
    {
        var serializer = new XmlSerializer(typeof(AppSettingsDTO));
        AppSettingsDTO Read(string xml) => (AppSettingsDTO)serializer.Deserialize(new StringReader(xml));
        Assert.IsFalse(Read("<Profile/>").MultiplayerEnabled);
        var invalid = Read("<Profile><ExtraMotionPort>70000</ExtraMotionPort><MultiplayerFirst>Unknown</MultiplayerFirst><MultiplayerSecond>DS4</MultiplayerSecond></Profile>");
        Assert.IsFalse(invalid.ExtraMotionServer);
        Assert.AreEqual(26761, invalid.ExtraMotionPort);
        Assert.AreEqual(OutContType.None, invalid.MultiplayerFirst);
        Assert.AreEqual(OutContType.ViiperDS4, invalid.MultiplayerSecond);
        var original = new BackingStore
        {
            multiplayerEnabled = true, multiplayerFirst = OutContType.ViiperX360,
            multiplayerSecond = OutContType.ViiperGenericJoystick, extraMotionServer = true, extraMotionPort = 27431
        };
        for (int i = 0; i < 8; i++) original.profilePath[i] = original.olderProfilePath[i] = $"Player {i}";
        var dto = new AppSettingsDTO();
        dto.MapFrom(original);
        using var writer = new StringWriter();
        serializer.Serialize(writer, dto);
        var restored = new BackingStore();
        Read(writer.ToString()).MapTo(restored);
        Assert.IsTrue(restored.multiplayerEnabled && restored.extraMotionServer);
        Assert.AreEqual(original.multiplayerFirst, restored.multiplayerFirst);
        Assert.AreEqual(original.multiplayerSecond, restored.multiplayerSecond);
        Assert.AreEqual(original.extraMotionPort, restored.extraMotionPort);
        for (int i = 0; i < 8; i++) Assert.AreEqual($"Player {i}", restored.profilePath[i]);
    }

    [TestMethod]
    public async Task RawTesterShowsEightDevicesAndSurvivesErrorsAndHotplug()
    {
        var model = new XInputDiagnosticsViewModel();
        var samples = Enumerable.Range(1, 8).Select(i => RawControllerDiagnostics.Format($"Pad {i}",
            [false, true], [0.375, 1], [GameControllerSwitchPosition.Up])).ToArray();
        await model.PollRawAsync(() => samples);
        Assert.AreEqual(8, model.RawDevices.Count);
        Assert.AreEqual("2", model.RawDevices[7].Buttons);
        StringAssert.Contains(model.RawDevices[7].Axes, "0.375");
        StringAssert.Contains(model.RawDevices[7].Hats, "Up");
        await model.PollRawAsync(() => throw new InvalidOperationException());
        Assert.AreEqual(0, model.RawDevices.Count);
        Assert.IsFalse(string.IsNullOrEmpty(model.RawStatus));
        await model.PollRawAsync(() => samples[7..]);
        Assert.AreEqual("Pad 8", model.RawDevices.Single().Name);
        Assert.AreEqual(4, model.Slots.Length);
        model.Close();
        await model.PollRawAsync(() => samples);
        Assert.AreEqual(1, model.RawDevices.Count);
    }
}
