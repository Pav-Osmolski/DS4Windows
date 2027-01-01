using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using DS4Windows;
using DS4WinWPF;
using DS4WinWPF.DS4Forms;
using DS4WinWPF.DS4Forms.ViewModels.SpecialActions;
using DS4WinWPF.Translations;

namespace DS4WindowsTests;

[TestClass]
[DoNotParallelize]
public sealed class MacroTimingEditorTests
{
    [TestMethod]
    [DataRow("", MacroRetriggerMode.Parallel, false)]
    [DataRow("Scan Code/RunOnRelease/Sync/KeepKeyState/Repeat", MacroRetriggerMode.Synchronized, false)]
    [DataRow("Sync/IndependentTiming", MacroRetriggerMode.Synchronized, true)]
    [DataRow("IndependentTiming", MacroRetriggerMode.Parallel, true)]
    [DataRow("Scan Code/RunOnRelease/IgnoreWhileRunning/IndependentTiming/Repeat", MacroRetriggerMode.IgnoreWhileRunning, true)]
    public void MacroOptionsSurviveNestedRecordingAndActionsXml(string extras, MacroRetriggerMode mode, bool independent)
    {
        var action = new SpecialAction("Test", "L1", "Macro", "263/320/263", extras: extras);
        var draft = new MacroViewModel();
        draft.LoadAction(action);
        draft.ApplyRecording(draft.PrepareSettings());
        Assert.AreEqual(mode, draft.RetriggerMode);
        Assert.AreEqual(independent, draft.IndependentTiming);
        Assert.AreEqual(extras, draft.BuildExtras());

        var saved = new SpecialAction(action.name, action.controls, action.type, string.Join("/", draft.Macro),
            extras: draft.BuildExtras());
        using var xml = new MemoryStream(SpecialActionImport.Serialize([saved]));
        var restored = SpecialActionImport.Read(xml).Single();
        Assert.AreEqual(mode == MacroRetriggerMode.Synchronized, restored.synchronized);
        Assert.AreEqual(mode == MacroRetriggerMode.IgnoreWhileRunning, restored.ignoreWhileRunning);
        Assert.AreEqual(independent, restored.independentTiming);
        Assert.AreEqual(action.keyType, restored.keyType);
        Assert.AreEqual(action.keepKeyState, restored.keepKeyState);
        Assert.AreEqual(action.pressRelease, restored.pressRelease);
        CollectionAssert.AreEqual(action.macro, restored.macro);
    }

    [TestMethod]
    public void NewOptionsNeedExactTokensAndCannotOverrideLegacySynchronization()
    {
        var old = new SpecialAction("Test", "L1", "Macro", "261/261",
            extras: "SkipIndependentTiming/IgnoreWhileRunningDisabled");
        Assert.IsFalse(old.ignoreWhileRunning || old.independentTiming);
        var conflict = new SpecialAction("Test", "L1", "Macro", "261/261",
            extras: "IgnoreWhileRunning/Sync/IndependentTiming");
        Assert.IsTrue(conflict.synchronized && conflict.independentTiming);
        Assert.IsFalse(conflict.ignoreWhileRunning);
        var draft = new MacroViewModel();
        draft.LoadAction(conflict);
        Assert.AreEqual("Sync/IndependentTiming", draft.BuildExtras());
        draft.RetriggerMode = MacroRetriggerMode.Parallel;
        Assert.AreEqual("IndependentTiming", draft.BuildExtras());
    }

    [TestMethod]
    public void TimingWarningsTrackEachButtonAcrossWaitsEffectsAndOverlappingPresses()
    {
        int[] steps = [261, 310, 272, 1_000_000, 308, 261, 1_000_000_000, 308, 272, 65];
        var shortPress = string.Format(Strings.ResourceManager.GetString("RecordBox.ShortPress"),
            3, MacroParser.macroInputNames[272], 16);
        var release = string.Format(Strings.ResourceManager.GetString("RecordBox.MissingRelease"), 10, "A");
        Assert.AreEqual(shortPress + Environment.NewLine + release, MacroTimingWarnings.Describe(steps, false));
        Assert.AreEqual(shortPress, MacroTimingWarnings.Describe(steps, true));
        steps[7] = 309;
        Assert.AreEqual(release, MacroTimingWarnings.Describe(steps, false));
        Assert.AreEqual("", MacroTimingWarnings.Describe(steps, true));
    }

    [TestMethod]
    public void ZeroWaitAndUnmatchedStepsAreAdvisoryAndOnlyDigitalGamepadTapsGetTimingAdvice()
    {
        var draft = new MacroViewModel();
        var action = new SpecialAction("Tap", "L1", "Macro", "261/261/261");
        draft.LoadAction(action);
        Assert.AreEqual(2, draft.TimingWarning.Split(Environment.NewLine).Length);
        Assert.IsTrue(draft.IsValid(action));
        CollectionAssert.AreEqual(new[] { 261, 261, 261 }, draft.Macro);
        draft.ApplyRecording(new DS4ControlSettings(DS4Controls.None)
        {
            action = { actionMacro = new[] { 18, 9, 9, 18, 256, 256, 274, 274, 278, 278, 287, 288 } }
        });
        Assert.IsFalse(draft.CanUseIndependentTiming);
        Assert.AreEqual("", draft.TimingWarning);
        Assert.AreEqual("", MacroTimingWarnings.Describe([], false));
    }

    [TestMethod]
    public void EditorSwitchesPolicyWithoutMutatingLiveActionAndUpdatesAdviceAfterEdits()
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            var original = new SpecialAction("Test", "L1", "Macro", "263", extras: "Sync");
            var editor = new SpecialActionEditor(Global.TEST_PROFILE_INDEX, new ProfileList(), original);
            var draft = (MacroViewModel)((TabItem)editor.FindName("macroActTab")).DataContext;
            var combo = (ComboBox)editor.FindName("retriggerCombo");
            var timing = (CheckBox)editor.FindName("independentTiming");
            var warning = (TextBlock)editor.FindName("macroTimingWarning");
            void Flush() => editor.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
            Flush();
            Assert.AreEqual(MacroRetriggerMode.Synchronized, (MacroRetriggerMode)combo.SelectedValue);
            Assert.AreEqual(Visibility.Visible, warning.Visibility);
            combo.SelectedValue = MacroRetriggerMode.IgnoreWhileRunning;
            timing.IsChecked = true;
            Flush();
            Assert.AreEqual("IgnoreWhileRunning/IndependentTiming", draft.BuildExtras());
            draft.KeepKeyState = true;
            Flush();
            Assert.AreEqual(Visibility.Collapsed, warning.Visibility);
            Assert.IsFalse(timing.IsEnabled);
            draft.KeepKeyState = false;
            var recording = draft.PrepareSettings();
            recording.action.actionMacro = new[] { 276, 320, 276 };
            draft.ApplyRecording(recording);
            Flush();
            Assert.AreEqual(Visibility.Collapsed, warning.Visibility);
            Assert.IsTrue(timing.IsEnabled);
            Assert.AreEqual("IgnoreWhileRunning/IndependentTiming", draft.BuildExtras());
            Assert.IsTrue(original.synchronized);
            Assert.IsFalse(original.ignoreWhileRunning || original.independentTiming);
        });
    }
}
