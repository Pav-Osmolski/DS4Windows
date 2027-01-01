using DS4Windows;

namespace DS4WindowsTests;

[TestClass]
[DoNotParallelize]
public sealed class MacroButtonOutputTests
{
    private const int Slot = 7;
    private const int Cross = 1, Square = 1 << 2;

    [TestInitialize]
    public void Initialize() => MacroButtonOutput.Reset(Slot);

    [TestCleanup]
    public void Cleanup() => MacroButtonOutput.Reset(Slot);

    [TestMethod]
    public void OnlyEnabledIndependentDigitalActionsNeedOutputSnapshots()
    {
        var store = new BackingStore();
        store.actions.Add(new SpecialAction("Tap", "L1", "Macro", "263/320/263", extras: "IndependentTiming"));
        store.actions.Add(new SpecialAction("Legacy", "L1", "Macro", "263/320/263"));
        store.actions.Add(new SpecialAction("Trigger", "L1", "Macro", "274/320/274", extras: "IndependentTiming"));
        store.actions.Add(new SpecialAction("Held", "L1", "Macro", "261", extras: "IndependentTiming/KeepKeyState"));
        store.profileActions[Slot].Clear();
        store.profileActions[Slot].AddRange(["Legacy", "Trigger", "Held"]);
        store.CalculateProfileActionDicts(Slot);
        Assert.IsFalse(store.HasIndependentMacroTiming(Slot));
        store.profileActions[Slot].Add("Tap");
        store.CalculateProfileActionDicts(Slot);
        Assert.IsTrue(store.HasIndependentMacroTiming(Slot));
        store.profileActions[Slot].Remove("Tap");
        store.CalculateProfileActionDicts(Slot);
        Assert.IsFalse(store.HasIndependentMacroTiming(Slot));
    }

    [TestMethod]
    public void TimedEdgesPreserveTheLatestMappedAxesMotionAndPhysicalButtons()
    {
        var reports = new List<(bool Cross, bool Square, byte X, int Yaw)>();
        void Send(DS4State state, MacroControllerReportProgress.Publication publication)
        {
            reports.Add((state.Cross, state.Square, state.LX, state.Motion.gyroYaw));
            publication.Complete();
        }

        var physical = new DS4State { Square = true, LX = 29 };
        physical.Motion.gyroYaw = 8;
        MacroButtonOutput.Submit(Slot, physical, Send);
        physical.Motion.gyroYaw = 17;
        physical.LX = 201;
        physical.Square = false;
        Assert.IsTrue(MacroButtonOutput.TrySetMask(Slot, Cross, out var press));
        Assert.IsFalse(press.HasPending);
        MacroButtonOutput.Submit(Slot, physical, Send);
        Assert.IsFalse(physical.Cross, "The timed overlay must not leak into the next real input.");
        Assert.IsTrue(MacroButtonOutput.TrySetMask(Slot, 0, out var release));
        Assert.IsFalse(release.HasPending);
        CollectionAssert.AreEqual(new (bool, bool, byte, int)[]
        {
            (false, true, 29, 8), (true, true, 29, 8), (true, false, 201, 17), (false, false, 201, 17)
        }, reports);
    }

    [TestMethod]
    public void PhysicalHoldsMaskEdgesButDoNotLoseTimedOwnership()
    {
        var reports = new List<bool>();
        void Send(DS4State state, MacroControllerReportProgress.Publication _) => reports.Add(state.Cross);

        MacroButtonOutput.Submit(Slot, new DS4State { Cross = true }, Send);
        Assert.IsTrue(MacroButtonOutput.TrySetMask(Slot, Cross, out var press));
        Assert.IsNull(press);
        MacroButtonOutput.Submit(Slot, new DS4State(), Send);
        MacroButtonOutput.Submit(Slot, new DS4State { Cross = true }, Send);
        Assert.IsTrue(MacroButtonOutput.TrySetMask(Slot, 0, out var release));
        Assert.IsNull(release);
        MacroButtonOutput.Submit(Slot, new DS4State(), Send);
        CollectionAssert.AreEqual(new[] { true, true, true, false }, reports);
    }

    [TestMethod]
    public void EachEdgeWaitsForItsOwnDualShockWriteEvenWithoutAnotherInput()
    {
        var queue = new ViiperDualShock4InputQueue();
        void Send(DS4State state, MacroControllerReportProgress.Publication publication) =>
            queue.Publish(ViiperStatePacketBuilder.Build(ViiperVirtualDeviceType.DualShock4, state, -1),
                0, publication);

        MacroButtonOutput.Submit(Slot, new DS4State(), Send);
        queue.Commit(queue.Peek(0, out _));
        Assert.IsTrue(MacroButtonOutput.TrySetMask(Slot, Cross, out var first));
        Assert.IsTrue(MacroButtonOutput.TrySetMask(Slot, Cross | Square, out var second));
        Assert.IsTrue(first.HasPending);
        Assert.IsTrue(second.HasPending);
        queue.Commit(queue.Peek(0, out _));
        Assert.IsFalse(first.HasPending);
        Assert.IsTrue(second.HasPending);
        queue.Commit(queue.Peek(0, out _));
        Assert.IsFalse(second.HasPending);
    }

    [TestMethod]
    public void RetiredWritersCannotInheritOrClearAReplacementMask()
    {
        int retired = 0;
        bool current = true;
        var reports = new List<bool>();
        void Old(DS4State _, MacroControllerReportProgress.Publication __) => retired++;
        void New(DS4State state, MacroControllerReportProgress.Publication _) => reports.Add(state.Cross);
        Assert.IsFalse(MacroButtonOutput.TrySetMask(Slot, Cross, out _));
        MacroButtonOutput.Submit(Slot, new DS4State(), Old, isCurrent: () => current);
        Assert.IsTrue(MacroButtonOutput.TrySetMask(Slot, Cross, out _));
        current = false;
        Assert.IsFalse(MacroButtonOutput.TrySetMask(Slot, 0, out _));
        MacroButtonOutput.Submit(Slot, new DS4State(), New);
        Assert.IsTrue(MacroButtonOutput.TrySetMask(Slot, Cross, out _));
        MacroButtonOutput.Submit(Slot, new DS4State(), Old, isCurrent: () => current);
        MacroButtonOutput.Retire(Slot, Old);
        Assert.IsTrue(MacroButtonOutput.TrySetMask(Slot, 0, out _));
        MacroButtonOutput.Reset(Slot);
        Assert.IsFalse(MacroButtonOutput.TrySetMask(Slot, Square, out _));
        Assert.AreEqual(2, retired);
        CollectionAssert.AreEqual(new[] { false, true, false }, reports);
    }

    [TestMethod]
    public void OnlySupportedDigitalCodesReachIndependentOutput()
    {
        string[] names =
        [
            "Cross", "Circle", "Square", "Triangle", "Options", "Share", "DpadUp", "DpadDown",
            "DpadLeft", "DpadRight", "PS", "L1", "R1", null, null, "L3", "R3"
        ];
        var pressed = new List<string>();
        MacroButtonOutput.Submit(Slot, new DS4State(), (state, _) =>
        {
            foreach (string name in names)
                if (name != null && (bool)typeof(DS4State).GetField(name)!.GetValue(state)!)
                    pressed.Add(name);
        });
        for (int bit = 0; bit < 26; bit++)
        {
            bool supported = bit < names.Length && names[bit] != null;
            Assert.AreEqual(supported, MacroButtonOutput.TrySetMask(Slot, 1 << bit, out _));
        }
        CollectionAssert.AreEqual(names.Where(name => name != null).ToArray(), pressed);
    }
}
