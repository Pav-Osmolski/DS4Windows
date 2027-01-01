using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using DS4Windows;
using DS4Windows.InputDevices;
using DS4WinWPF;
using DS4WinWPF.DS4Forms;
using DS4WinWPF.DS4Forms.ViewModels.SpecialActions;

namespace DS4WindowsTests;

[TestClass]
[DoNotParallelize]
public sealed class MacroRecordingTests
{
    [TestMethod]
    public void RecorderTracksThePhysicalPadAndTouchpadEvenWhenEditingADetachedProfile()
    {
        using var first = new FakePad();
        using var second = new FakePad();
        var hub = (ControlService)RuntimeHelpers.GetUninitializedObject(typeof(ControlService));
        hub.DS4Controllers = [first, second];
        hub.touchPad = [null, (Mouse)RuntimeHelpers.GetUninitializedObject(typeof(Mouse))];
        hub.touchPad[1].leftDown = true;
        first.getCurrentStateRef().Cross = true;
        second.getCurrentStateRef().Square = true;

        var source = new MacroRecordingSource(ProfileEditor.ResolveReadingsDeviceIndex(
            Global.TEST_PROFILE_INDEX, 1), second);
        Assert.IsTrue(source.TryRead(hub, out var state, out var touchPad));
        Assert.IsTrue(state.Square);
        Assert.IsFalse(state.Cross);
        Assert.AreSame(hub.touchPad[1], touchPad);
        Assert.IsTrue(Mapping.GetBoolMappingExternal(source.Index, DS4Controls.TouchLeft, state, null, touchPad));

        second.IsRemoving = true;
        Assert.IsFalse(source.TryRead(hub, out _, out _));
        second.IsRemoving = false;
        hub.DS4Controllers[1] = null;
        Assert.IsFalse(source.TryRead(hub, out _, out _));
        hub.DS4Controllers[1] = first;
        Assert.IsFalse(source.TryRead(hub, out _, out _));
        Assert.IsFalse(new MacroRecordingSource(-1, first).TryRead(hub, out _, out _));
        Assert.IsFalse(new MacroRecordingSource(Global.TEST_PROFILE_INDEX, first).TryRead(hub, out _, out _));
        Assert.IsFalse(new MacroRecordingSource(0, null).TryRead(hub, out _, out _));
        Assert.IsFalse(source.TryRead(null, out _, out _));
    }

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    public void NestedRecordingRoundTripsOptionsWithoutChangingTheLiveAction(bool repeat, bool scan)
    {
        var original = new SpecialAction("Test", "L1", "Macro", "263/450/263",
            extras: "Sync/RunOnRelease/KeepKeyState" + (repeat ? "/Repeat" : "") + (scan ? "/Scan Code" : ""));
        var draft = new MacroViewModel();
        draft.LoadAction(original);
        Assert.AreNotSame(original.macro, draft.Macro);
        var recording = draft.PrepareSettings();
        Assert.AreEqual(repeat, recording.keyType.HasFlag(DS4KeyType.HoldMacro));
        Assert.AreEqual(scan, recording.keyType.HasFlag(DS4KeyType.ScanCode));
        Assert.IsFalse(recording.keyType.HasFlag(DS4KeyType.RepeatMacro));
        CollectionAssert.AreEqual(original.macro, (int[])recording.action.actionMacro);

        recording.action.actionMacro = new[] { 261, 500, 261 };
        recording.keyType ^= DS4KeyType.HoldMacro | DS4KeyType.ScanCode;
        draft.ApplyRecording(recording);
        Assert.AreEqual(!repeat, draft.RepeatHeld);
        Assert.AreEqual(!scan, draft.UseScanCode);
        Assert.IsTrue(draft.RunTriggerRelease && draft.SyncRun && draft.KeepKeyState);
        CollectionAssert.AreEqual(new[] { 261, 500, 261 }, draft.Macro);
        CollectionAssert.AreEqual(new[] { 263, 450, 263 }, original.macro);
        Assert.AreEqual(recording.keyType, draft.PrepareSettings().keyType);
    }

    [TestMethod]
    public void RecorderShowsTheSelectedControllerOrOnlyKeyboardAndMouseWhenUnbound()
    {
        using var pad = new FakePad();
        string keyboard = DS4WinWPF.Translations.Strings.BindingWin_KeyboardAndMouse;
        Assert.AreEqual(keyboard, default(MacroRecordingSource).DisplayName);
        Assert.AreEqual(keyboard + " · " + UiText.Format("Controller {0}", 2),
            new MacroRecordingSource(1, pad).DisplayName);
    }

    [TestMethod]
    public void EditorReflectsNestedOptionsAndCancelDiscardsAnEmptyRecording()
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            var original = new SpecialAction("Test", "L1", "Macro", "263/450/263", extras: "Repeat");
            var editor = new SpecialActionEditor(Global.TEST_PROFILE_INDEX, new ProfileList(), original);
            var tab = (TabItem)editor.FindName("macroActTab");
            var draft = (MacroViewModel)tab.DataContext;
            var panel = (StackPanel)((ScrollViewer)tab.Content).Content;
            CheckBox Option(string property) => panel.Children.OfType<CheckBox>().Single(box =>
                box.GetBindingExpression(ToggleButton.IsCheckedProperty)?.ParentBinding.Path.Path == property);
            var recording = draft.PrepareSettings();
            recording.action.actionMacro = Array.Empty<int>();
            recording.keyType = DS4KeyType.Macro | DS4KeyType.ScanCode;
            draft.ApplyRecording(recording);
            editor.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
            Assert.IsTrue(Option(nameof(draft.UseScanCode)).IsChecked == true);
            Assert.IsTrue(Option(nameof(draft.RepeatHeld)).IsChecked == false);
            Assert.AreEqual(0, draft.Macro.Count);
            ((Button)editor.FindName("cancelBtn")).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            CollectionAssert.AreEqual(new[] { 263, 450, 263 }, original.macro);
            Assert.IsTrue(original.keyType.HasFlag(DS4KeyType.RepeatMacro));
            Assert.IsFalse(original.keyType.HasFlag(DS4KeyType.ScanCode));
        });
    }

    private sealed class FakePad : DS4Device, IDisposable
    {
        internal FakePad() : base("Macro test", InputDeviceType.DS4, ConnectionType.BT) => ReadWaitEv.Set();
        public void Dispose() => ReadWaitEv.Dispose();
    }
}
