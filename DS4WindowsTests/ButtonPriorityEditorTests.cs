using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using DS4Windows;
using DS4WinWPF.DS4Forms.ViewModels;

namespace DS4WindowsTests;

[TestClass]
[DoNotParallelize]
public sealed class ButtonPriorityEditorTests
{
    [TestMethod]
    [DataRow("DarkTheme", 480d)]
    [DataRow("DefaultTheme", 980d)]
    public void InputCardEditsOneDistinctPairAndKeepsItWhenDisabled(string theme, double width)
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            const int slot = Global.TEST_PROFILE_INDEX;
            var previous = Global.GetButtonPriority(slot);
            try
            {
                Global.SetButtonPriority(slot, new ButtonPrioritySettings());
                // Avoid endpoint discovery and editor-wide subscriptions in a headless test.
                var editor = (ProfileSettingsViewModel)RuntimeHelpers.GetUninitializedObject(typeof(ProfileSettingsViewModel));
                typeof(ProfileSettingsViewModel).GetField("device", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(editor, slot);
                var root = ProfileAdvancedLayoutTests.Load(theme);
                var card = (Border)root.FindName("buttonPriorityCard");
                var enabled = (CheckBox)root.FindName("buttonPriorityEnabled");
                var first = (ComboBox)root.FindName("buttonPriorityFirst");
                var second = (ComboBox)root.FindName("buttonPrioritySecond");
                card.DataContext = editor;
                ((RadioButton)root.FindName("profileAdvancedInputNav")).IsChecked = true;
                ProfileAdvancedLayoutTests.Layout(root, width);

                Assert.IsFalse(enabled.IsChecked == true);
                foreach (var selector in new[] { first, second })
                {
                    Assert.IsFalse(selector.IsEnabled);
                    Assert.IsNotNull(AutomationProperties.GetLabeledBy(selector));
                    Assert.AreEqual(ButtonPrioritySettings.SupportedControls.Count, selector.Items.Count);
                    Assert.IsTrue(selector.ActualWidth > 0);
                    Assert.IsTrue(selector.TranslatePoint(new Point(selector.ActualWidth, 0), card).X <= card.ActualWidth);
                }
                Assert.AreEqual(width < 500, second.TranslatePoint(new Point(), card).Y > first.TranslatePoint(new Point(), card).Y);
                enabled.SetCurrentValue(CheckBox.IsCheckedProperty, true);
                ProfileAdvancedLayoutTests.Layout(root, width);
                Assert.IsTrue(first.IsEnabled && second.IsEnabled);
                ProfileAdvancedLayoutTests.SaveLayout(root, $"ButtonPriority-{theme}-{width}");
                first.SetCurrentValue(ComboBox.SelectedValueProperty, DS4Controls.BRP);
                second.SetCurrentValue(ComboBox.SelectedValueProperty, DS4Controls.BRP);
                ProfileAdvancedLayoutTests.Layout(root, width);
                Assert.AreEqual(DS4Controls.Circle, (DS4Controls)first.SelectedValue);
                Assert.AreEqual(new ButtonPrioritySettings(true, DS4Controls.Circle, DS4Controls.BRP),
                    Global.GetButtonPriority(slot));

                first.SetCurrentValue(ComboBox.SelectedValueProperty, DS4Controls.BRP);
                enabled.SetCurrentValue(CheckBox.IsCheckedProperty, false);
                ProfileAdvancedLayoutTests.Layout(root, width);
                Assert.AreEqual(DS4Controls.Circle, (DS4Controls)second.SelectedValue);
                Assert.AreEqual(new ButtonPrioritySettings(false, DS4Controls.BRP, DS4Controls.Circle),
                    Global.GetButtonPriority(slot));
                Assert.IsFalse(first.IsEnabled || second.IsEnabled);
            }
            finally { Global.SetButtonPriority(slot, previous); }
        });
    }
}
