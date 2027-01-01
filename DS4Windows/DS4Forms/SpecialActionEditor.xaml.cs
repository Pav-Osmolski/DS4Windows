/*
DS4Windows
Copyright (C) 2023  Travis Nickles

This program is free software: you can redistribute it and/or modify
it under the terms of the GNU General Public License as published by
the Free Software Foundation, either version 3 of the License, or
(at your option) any later version.

This program is distributed in the hope that it will be useful,
but WITHOUT ANY WARRANTY; without even the implied warranty of
MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
GNU General Public License for more details.

You should have received a copy of the GNU General Public License
along with this program.  If not, see <https://www.gnu.org/licenses/>.
*/

using DS4WinWPF.DS4Forms.ViewModels;
using DS4WinWPF.DS4Forms.ViewModels.SpecialActions;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using DS4Windows;
using System.Windows.Media;

namespace DS4WinWPF.DS4Forms
{
    /// <summary>
    /// Interaction logic for SpecialActionEditor.xaml
    /// </summary>
    public partial class SpecialActionEditor : UserControl
    {
        private List<CheckBox> triggerBoxes;
        private List<CheckBox> unloadTriggerBoxes;
        private readonly HashSet<string> expandedTriggerSections = new(StringComparer.Ordinal);
        private readonly SettingsStorage settingsStorage;

        private SpecialActEditorViewModel specialActVM;
        private MacroViewModel macroActVM;
        private LaunchProgramViewModel launchProgVM;
        private LoadProfileViewModel loadProfileVM;
        private PressKeyViewModel pressKeyVM;
        private SpecialActionViewModel disconnectBtVM;
        private CheckBatteryViewModel checkBatteryVM;
        private MultiActButtonViewModel multiActButtonVM;
        private SpecialActionViewModel saSteeringWheelVM;
        private SpecialActionViewModel calibrateGyroVM;

        public event EventHandler Cancel;
        public delegate void SaveHandler(object sender, string actionName);
        public event SaveHandler Saved;
        internal MacroRecordingSource RecordingSource { get; init; }

        public SpecialActionEditor(int deviceNum, ProfileList profileList,
            DS4Windows.SpecialAction specialAction = null)
            : this(deviceNum, profileList, specialAction, SettingsStorage.Current)
        {
        }

        internal SpecialActionEditor(int deviceNum, ProfileList profileList,
            DS4Windows.SpecialAction specialAction, SettingsStorage settingsStorage)
        {
            this.settingsStorage = settingsStorage;
            InitializeComponent();

            try { expandedTriggerSections.UnionWith(settingsStorage.ExpandedSpecialActionSections); }
            catch (Exception error) { NLog.LogManager.GetCurrentClassLogger().Warn(error, "Could not load Special Action section preferences."); }

            triggerBoxes = BuildTriggerChecklist(triggerPanel, "Trigger", ControlTriggerCheckBox_Click);
            unloadTriggerBoxes = BuildTriggerChecklist(unloadTriggerPanel, "Unload", ControlUnloadTriggerCheckBox_Click);

            specialActVM = new SpecialActEditorViewModel(deviceNum, specialAction);
            RecordingSource = MacroRecordingSource.Capture(deviceNum);
            macroActVM = new MacroViewModel();
            launchProgVM = new LaunchProgramViewModel();
            loadProfileVM = new LoadProfileViewModel(profileList);
            pressKeyVM = new PressKeyViewModel();
            disconnectBtVM = new SpecialActionViewModel(5);
            checkBatteryVM = new CheckBatteryViewModel();
            multiActButtonVM = new MultiActButtonViewModel();
            saSteeringWheelVM = new SpecialActionViewModel(8);
            calibrateGyroVM = new SpecialActionViewModel(9);

            // Hide tab headers. Tab content will still be visible
            blankActTab.Visibility = Visibility.Collapsed;
            macroActTab.Visibility = Visibility.Collapsed;
            launchProgActTab.Visibility = Visibility.Collapsed;
            loadProfileTab.Visibility = Visibility.Collapsed;
            pressKetActTab.Visibility = Visibility.Collapsed;
            disconnectBTTab.Visibility = Visibility.Collapsed;
            checkBatteryTab.Visibility = Visibility.Collapsed;
            multiActTab.Visibility = Visibility.Collapsed;
            sixaxisWheelCalibrateTab.Visibility = Visibility.Collapsed;
            gyroCalibrateTab.Visibility = Visibility.Collapsed;

            if (specialAction != null)
            {
                LoadAction(specialAction);
            }

            actionTypeTabControl.DataContext = specialActVM;
            actionTypeCombo.DataContext = specialActVM;
            actionNameTxt.DataContext = specialActVM;
            triggersListView.DataContext = specialActVM;

            macroActTab.DataContext = macroActVM;
            launchProgActTab.DataContext = launchProgVM;
            loadProfileTab.DataContext = loadProfileVM;
            pressKetActTab.DataContext = pressKeyVM;
            disconnectBTTab.DataContext = disconnectBtVM;
            checkBatteryTab.DataContext = checkBatteryVM;
            multiActTab.DataContext = multiActButtonVM;
            sixaxisWheelCalibrateTab.DataContext = saSteeringWheelVM;
            gyroCalibrateTab.DataContext = calibrateGyroVM;

            SetupLateEvents();
            saveBtn.IsEnabled = specialActVM.ActionTypeIndex > 0;
        }

        private void SetupLateEvents()
        {
            actionTypeCombo.SelectionChanged += ActionTypeCombo_SelectionChanged;
        }

        private List<CheckBox> BuildTriggerChecklist(StackPanel panel, string checklist, RoutedEventHandler clicked)
        {
            var boxes = new List<CheckBox>();
            foreach (var group in SpecialActionTriggerCatalog.Entries.GroupBy(entry => entry.Group)
                .OrderBy(group => group.Key == "Standard buttons" ? 0 : 1))
            {
                var entries = group.Select(entry =>
                    CreateTriggerCheckBox(entry.Tag, entry.Label, entry.Detail, clicked)).ToArray();
                Panel items = group.Key is "Touchpad" or "Stick directions" or "Swipe and tilt"
                    ? CreateTriggerGrid(2, 126)
                    : new StackPanel();
                foreach (CheckBox box in entries) items.Children.Add(box);
                AddTriggerSection(panel, checklist, group.Key, items, entries);
                boxes.AddRange(entries);
            }

            var keys = new List<CheckBox>();
            var keyboard = new StackPanel();
            var help = new TextBlock
            {
                Text = UiText.Get("Keyboard-only shortcuts apply to the first connected controller. Combine a key with a controller button to target that controller."),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 4),
            };
            help.SetResourceReference(TextBlock.ForegroundProperty, "MutedForegroundColor");
            keyboard.Children.Add(help);

            foreach (var group in KeyboardSpecialActionKeys.Entries.GroupBy(entry => entry.Group)
                .OrderBy(group => group.Key == "Function keys" ? 0 : group.Key == "Other keys" ? 2 : 1))
            {
                AddTriggerHeading(keyboard, UiText.Get(group.Key));
                var keyGrid = CreateTriggerGrid(3, 100);
                foreach (var entry in group)
                {
                    var key = CreateTriggerCheckBox(entry.Tag, UiText.Get(entry.Label), null, clicked);
                    keyGrid.Children.Add(key);
                    keys.Add(key);
                }
                keyboard.Children.Add(keyGrid);
            }

            AddTriggerSection(panel, checklist, "Keyboard", keyboard, keys);
            boxes.AddRange(keys);
            return boxes;
        }

        private static UniformGrid CreateTriggerGrid(int maximumColumns, double minimumColumnWidth)
        {
            var grid = new UniformGrid { Columns = 1 };
            grid.SizeChanged += (_, args) =>
            {
                if (!args.WidthChanged) return;
                grid.Columns = Math.Clamp((int)(args.NewSize.Width / minimumColumnWidth), 1, maximumColumns);
            };
            return grid;
        }

        private void AddTriggerSection(StackPanel panel, string checklist, string heading, Panel content,
            IReadOnlyList<CheckBox> entries)
        {
            string id = $"{checklist}/{heading}";
            string label = UiText.Get(heading);
            var section = new Expander
            {
                Header = label, Content = content, Margin = new Thickness(0, 3, 0, 3),
                IsExpanded = expandedTriggerSections.Contains(id),
            };
            section.SetResourceReference(StyleProperty, "AppExpanderStyle");

            void RememberSection(object sender, RoutedEventArgs args)
            {
                if (!ReferenceEquals(args.OriginalSource, section)) return;
                bool changed = section.IsExpanded ? expandedTriggerSections.Add(id) : expandedTriggerSections.Remove(id);
                if (!changed) return;
                try { settingsStorage.SetExpandedSpecialActionSections(expandedTriggerSections.ToArray()); }
                catch (Exception error) { NLog.LogManager.GetCurrentClassLogger().Warn(error, "Could not save Special Action section preferences."); }
            }

            void UpdateHeader(object sender, RoutedEventArgs args)
            {
                int count = entries.Count(box => box.IsChecked == true);
                section.Header = count == 0 ? label : $"{label} ({count})";
            }

            foreach (CheckBox entry in entries)
            {
                entry.Checked += UpdateHeader;
                entry.Unchecked += UpdateHeader;
            }
            section.Expanded += RememberSection;
            section.Collapsed += RememberSection;
            panel.Children.Add(section);
        }

        private static void AddTriggerHeading(StackPanel panel, string heading)
        {
            var text = new TextBlock
            {
                Text = heading, FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 12, 0, 6), TextWrapping = TextWrapping.Wrap,
            };
            text.SetResourceReference(TextBlock.ForegroundProperty, "ForegroundColor");
            panel.Children.Add(text);
        }

        private static CheckBox CreateTriggerCheckBox(string tag, string label,
            string detail, RoutedEventHandler clicked)
        {
            var content = new StackPanel();
            var title = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap };
            title.SetResourceReference(TextBlock.ForegroundProperty, "ForegroundColor");
            content.Children.Add(title);
            if (!string.IsNullOrEmpty(detail))
            {
                var subtitle = new TextBlock
                {
                    Text = detail, TextWrapping = TextWrapping.Wrap, FontSize = 11,
                    Margin = new Thickness(0, 2, 0, 0),
                };
                subtitle.SetResourceReference(TextBlock.ForegroundProperty, "MutedForegroundColor");
                content.Children.Add(subtitle);
            }

            var box = new CheckBox
            {
                Tag = tag, Content = content, Margin = new Thickness(0, 4, 0, 6),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Center,
            };
            box.SetResourceReference(Control.ForegroundProperty, "ForegroundColor");
            System.Windows.Automation.AutomationProperties.SetName(box,
                string.IsNullOrEmpty(detail) ? label : $"{label}, {detail}");
            box.Click += clicked;
            return box;
        }

        private static void RestoreTriggerSelection(StackPanel panel, List<CheckBox> boxes,
            List<string> selected, RoutedEventHandler clicked)
        {
            bool addedUnknownHeading = false;
            foreach (string tag in selected)
            {
                CheckBox box = boxes.Find(candidate => string.Equals(candidate.Tag as string, tag,
                    StringComparison.Ordinal));
                if (box == null)
                {
                    // Never silently remove an older/newer saved token when opening an action.
                    // Unknown tokens remain inert in the runtime parser and can be removed explicitly.
                    if (!addedUnknownHeading)
                    {
                        AddTriggerHeading(panel, "Other saved triggers");
                        addedUnknownHeading = true;
                    }
                    box = CreateTriggerCheckBox(tag, $"Unrecognized: {tag}",
                        "Kept as saved. Uncheck to remove.", clicked);
                    boxes.Add(box);
                    panel.Children.Add(box);
                }
                box.IsChecked = true;
            }
        }

        internal IReadOnlyList<CheckBox> TriggerCheckBoxes => triggerBoxes;
        internal IReadOnlyList<CheckBox> UnloadTriggerCheckBoxes => unloadTriggerBoxes;
        internal SpecialActEditorViewModel EditorViewModel => specialActVM;

        private void UnregisterDataContext()
        {
            actionTypeTabControl.DataContext = null;
            actionTypeCombo.DataContext = null;
            actionNameTxt.DataContext = null;
            triggersListView.DataContext = null;

            macroActTab.DataContext = null;
            launchProgActTab.DataContext = null;
            loadProfileTab.DataContext = null;
            pressKetActTab.DataContext = null;
            disconnectBTTab.DataContext = null;
            checkBatteryTab.DataContext = null;
            multiActTab.DataContext = null;
            sixaxisWheelCalibrateTab.DataContext = null;
            gyroCalibrateTab.DataContext = null;
        }

        private void LoadAction(DS4Windows.SpecialAction specialAction)
        {
            specialActVM.LoadAction(specialAction);
            RestoreTriggerSelection(triggerPanel, triggerBoxes, specialActVM.ControlTriggerList,
                ControlTriggerCheckBox_Click);
            RestoreTriggerSelection(unloadTriggerPanel, unloadTriggerBoxes, specialActVM.ControlUnloadTriggerList,
                ControlUnloadTriggerCheckBox_Click);

            switch (specialAction.typeID)
            {
                case DS4Windows.SpecialAction.ActionTypeId.Macro:
                    macroActVM.LoadAction(specialAction);
                    break;
                case DS4Windows.SpecialAction.ActionTypeId.Program:
                    launchProgVM.LoadAction(specialAction);
                    break;
                case DS4Windows.SpecialAction.ActionTypeId.Profile:
                    loadProfileVM.LoadAction(specialAction);
                    break;
                case DS4Windows.SpecialAction.ActionTypeId.Key:
                    pressKeyVM.LoadAction(specialAction);
                    break;
                case DS4Windows.SpecialAction.ActionTypeId.DisconnectBT:
                    disconnectBtVM.LoadAction(specialAction);
                    break;
                case DS4Windows.SpecialAction.ActionTypeId.BatteryCheck:
                    checkBatteryVM.LoadAction(specialAction);
                    break;
                case DS4Windows.SpecialAction.ActionTypeId.MultiAction:
                    multiActButtonVM.LoadAction(specialAction);
                    break;
                case DS4Windows.SpecialAction.ActionTypeId.SASteeringWheelEmulationCalibrate:
                    saSteeringWheelVM.LoadAction(specialAction);
                    break;
                case DS4Windows.SpecialAction.ActionTypeId.GyroCalibrate:
                    calibrateGyroVM.LoadAction(specialAction);
                    break;
            }
        }

        private void ActionTypeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (specialActVM.ActionTypeIndex <= 0)
            {
                saveBtn.IsEnabled = false;
            }
            else
            {
                saveBtn.IsEnabled = true;
            }

            triggersListView.Visibility = Visibility.Visible;
            unloadTriggersListView.Visibility = Visibility.Collapsed;
        }

        private void CancelBtn_Click(object sender, RoutedEventArgs e)
        {
            UnregisterDataContext();

            Cancel?.Invoke(this, EventArgs.Empty);
        }

        private void SaveBtn_Click(object sender, RoutedEventArgs e)
        {
            DS4Windows.SpecialAction.ActionTypeId typeId = specialActVM.TypeAssoc[specialActVM.ActionTypeIndex];
            DS4Windows.SpecialAction tempAct = new DS4Windows.SpecialAction("null", "null", "null", "null");
            bool valid = specialActVM.IsValid(tempAct);
            if (valid)
            {
                specialActVM.SetAction(tempAct);
                valid = CheckActionValid(tempAct, typeId);
            }
            else if (specialActVM.ExistingName)
            {
                MessageBox.Show(Properties.Resources.ActionExists);
            }

            UnregisterDataContext();
            if (valid)
            {
                bool editMode = specialActVM.EditMode;
                if (editMode && specialActVM.SavedAction.name != specialActVM.ActionName)
                {
                    DS4Windows.Global.RemoveAction(specialActVM.SavedAction.name);
                    editMode = false;
                }

                switch (typeId)
                {
                    case DS4Windows.SpecialAction.ActionTypeId.Macro:
                        macroActVM.SaveAction(tempAct, editMode);
                        break;
                    case DS4Windows.SpecialAction.ActionTypeId.Program:
                        launchProgVM.SaveAction(tempAct, editMode);
                        break;
                    case DS4Windows.SpecialAction.ActionTypeId.Profile:
                        loadProfileVM.SaveAction(tempAct, editMode);
                        break;
                    case DS4Windows.SpecialAction.ActionTypeId.Key:
                        pressKeyVM.SaveAction(tempAct, editMode);
                        break;
                    case DS4Windows.SpecialAction.ActionTypeId.DisconnectBT:
                        disconnectBtVM.SaveAction(tempAct, editMode);
                        break;
                    case DS4Windows.SpecialAction.ActionTypeId.BatteryCheck:
                        checkBatteryVM.SaveAction(tempAct, editMode);
                        break;
                    case DS4Windows.SpecialAction.ActionTypeId.MultiAction:
                        multiActButtonVM.SaveAction(tempAct, editMode);
                        break;
                    case DS4Windows.SpecialAction.ActionTypeId.SASteeringWheelEmulationCalibrate:
                        saSteeringWheelVM.SaveAction(tempAct, editMode);
                        break;
                    case DS4Windows.SpecialAction.ActionTypeId.GyroCalibrate:
                        calibrateGyroVM.SaveAction(tempAct, editMode);
                        break;
                }

                Saved?.Invoke(this, tempAct.name);
            }
        }

        private bool CheckActionValid(DS4Windows.SpecialAction action,
            DS4Windows.SpecialAction.ActionTypeId typeId)
        {
            bool valid = false;
            switch (typeId)
            {
                case DS4Windows.SpecialAction.ActionTypeId.Macro:
                    valid = macroActVM.IsValid(action);
                    break;
                case DS4Windows.SpecialAction.ActionTypeId.Program:
                    valid = launchProgVM.IsValid(action);
                    break;
                case DS4Windows.SpecialAction.ActionTypeId.Profile:
                    valid = loadProfileVM.IsValid(action);
                    break;
                case DS4Windows.SpecialAction.ActionTypeId.Key:
                    valid = pressKeyVM.IsValid(action);
                    break;
                case DS4Windows.SpecialAction.ActionTypeId.DisconnectBT:
                    valid = disconnectBtVM.IsValid(action);
                    break;
                case DS4Windows.SpecialAction.ActionTypeId.BatteryCheck:
                    valid = checkBatteryVM.IsValid(action);
                    break;
                case DS4Windows.SpecialAction.ActionTypeId.MultiAction:
                    valid = multiActButtonVM.IsValid(action);
                    break;
                case DS4Windows.SpecialAction.ActionTypeId.SASteeringWheelEmulationCalibrate:
                    valid = saSteeringWheelVM.IsValid(action);
                    break;
                case DS4Windows.SpecialAction.ActionTypeId.GyroCalibrate:
                    valid = calibrateGyroVM.IsValid(action);
                    break;
            }

            return valid;
        }

        private void ControlTriggerCheckBox_Click(object sender, RoutedEventArgs e)
        {
            CheckBox check = sender as CheckBox;
            string name = check.Tag.ToString();
            if (check.IsChecked == true)
            {
                if (!specialActVM.ControlTriggerList.Contains(name))
                    specialActVM.ControlTriggerList.Add(name);
            }
            else
            {
                specialActVM.ControlTriggerList.RemoveAll(value => value == name);
            }
        }

        private void ControlUnloadTriggerCheckBox_Click(object sender, RoutedEventArgs e)
        {
            CheckBox check = sender as CheckBox;
            string name = check.Tag.ToString();
            if (check.IsChecked == true)
            {
                if (!specialActVM.ControlUnloadTriggerList.Contains(name))
                    specialActVM.ControlUnloadTriggerList.Add(name);
            }
            else
            {
                specialActVM.ControlUnloadTriggerList.RemoveAll(value => value == name);
            }
        }

        private RecordBoxWindow CreateRecorder(DS4ControlSettings settings, bool repeatable = true, bool keepKeyState = false) =>
            new(specialActVM.DeviceNum, settings, repeatable)
            {
                RecordingSource = RecordingSource,
                KeepKeyState = keepKeyState,
                Owner = Window.GetWindow(this),
            };

        private void RecordMacroBtn_Click(object sender, RoutedEventArgs e)
        {
            DS4Windows.DS4ControlSettings settings = macroActVM.PrepareSettings();
            RecordBoxWindow recordWin = CreateRecorder(settings, keepKeyState: macroActVM.KeepKeyState);
            recordWin.Saved += (_, _) => macroActVM.ApplyRecording(settings);

            recordWin.ShowDialog();
        }

        private void PressKeyToggleTriggerBtn_Click(object sender, RoutedEventArgs e)
        {
            bool normalTrigger = pressKeyVM.NormalTrigger = !pressKeyVM.NormalTrigger;
            if (normalTrigger)
            {
                pressKeyToggleTriggerBtn.Content = "Set Unload Trigger";
                triggersListView.Visibility = Visibility.Visible;
                unloadTriggersListView.Visibility = Visibility.Collapsed;
            }
            else
            {
                pressKeyToggleTriggerBtn.Content = "Set Regular Trigger";
                triggersListView.Visibility = Visibility.Collapsed;
                unloadTriggersListView.Visibility = Visibility.Visible;
            }
        }

        private void LoadProfUnloadBtn_Click(object sender, RoutedEventArgs e)
        {
            bool normalTrigger = loadProfileVM.NormalTrigger = !loadProfileVM.NormalTrigger;
            if (normalTrigger)
            {
                loadProfUnloadBtn.Content = "Set Unload Trigger";
                triggersListView.Visibility = Visibility.Visible;
                unloadTriggersListView.Visibility = Visibility.Collapsed;
            }
            else
            {
                loadProfUnloadBtn.Content = "Set Regular Trigger";
                triggersListView.Visibility = Visibility.Collapsed;
                unloadTriggersListView.Visibility = Visibility.Visible;
            }
        }

        private void BatteryEmptyColorBtn_Click(object sender, RoutedEventArgs e)
        {
            ColorPickerWindow dialog = new ColorPickerWindow();
            dialog.Owner = Application.Current.MainWindow;
            Color tempcolor = checkBatteryVM.EmptyColor;
            dialog.colorPicker.SelectedColor = tempcolor;
            checkBatteryVM.StartForcedColor(tempcolor, specialActVM.DeviceNum);
            dialog.ColorChanged += (sender2, color) =>
            {
                checkBatteryVM.UpdateForcedColor(color, specialActVM.DeviceNum);
            };
            dialog.ShowDialog();
            checkBatteryVM.EndForcedColor(specialActVM.DeviceNum);
            checkBatteryVM.EmptyColor = dialog.colorPicker.SelectedColor.GetValueOrDefault();
        }

        private void BatteryFullColorBtn_Click(object sender, RoutedEventArgs e)
        {
            ColorPickerWindow dialog = new ColorPickerWindow();
            dialog.Owner = Application.Current.MainWindow;
            Color tempcolor = checkBatteryVM.FullColor;
            dialog.colorPicker.SelectedColor = tempcolor;
            checkBatteryVM.StartForcedColor(tempcolor, specialActVM.DeviceNum);
            dialog.ColorChanged += (sender2, color) =>
            {
                checkBatteryVM.UpdateForcedColor(color, specialActVM.DeviceNum);
            };
            dialog.ShowDialog();
            checkBatteryVM.EndForcedColor(specialActVM.DeviceNum);
            checkBatteryVM.FullColor = dialog.colorPicker.SelectedColor.GetValueOrDefault();
        }

        private void MultiTapTrigBtn_Click(object sender, RoutedEventArgs e)
        {
            DS4Windows.DS4ControlSettings settings = multiActButtonVM.PrepareTapSettings();
            RecordBoxWindow recordWin = CreateRecorder(settings, false);
            recordWin.Saved += (sender2, args) =>
            {
                multiActButtonVM.TapMacro.Clear();
                multiActButtonVM.TapMacro.AddRange((int[])settings.action.actionMacro);
                multiActButtonVM.UpdateTapDisplayText();
            };

            recordWin.ShowDialog();
        }

        private void MultiHoldTapTrigBtn_Click(object sender, RoutedEventArgs e)
        {
            DS4Windows.DS4ControlSettings settings = multiActButtonVM.PrepareHoldSettings();
            RecordBoxWindow recordWin = CreateRecorder(settings, false);
            recordWin.Saved += (sender2, args) =>
            {
                multiActButtonVM.HoldMacro.Clear();
                multiActButtonVM.HoldMacro.AddRange((int[])settings.action.actionMacro);
                multiActButtonVM.UpdateHoldDisplayText();
            };

            recordWin.ShowDialog();
        }

        private void MultiTripleTapTrigBtn_Click(object sender, RoutedEventArgs e)
        {
            var settings = multiActButtonVM.PrepareTripleTapSettings();
            var window = CreateRecorder(settings, false);
            window.Saved += (_, _) =>
            {
                multiActButtonVM.TripleTapMacro.Clear();
                multiActButtonVM.TripleTapMacro.AddRange((int[])settings.action.actionMacro);
                multiActButtonVM.UpdateTripleTapDisplayText();
            };
            window.ShowDialog();
        }

        private void MultiDoubleTapTrigBtn_Click(object sender, RoutedEventArgs e)
        {
            DS4Windows.DS4ControlSettings settings = multiActButtonVM.PrepareDoubleTapSettings();
            RecordBoxWindow recordWin = CreateRecorder(settings, false);
            recordWin.Saved += (sender2, args) =>
            {
                multiActButtonVM.DoubleTapMacro.Clear();
                multiActButtonVM.DoubleTapMacro.AddRange((int[])settings.action.actionMacro);
                multiActButtonVM.UpdateDoubleTapDisplayText();
            };

            recordWin.ShowDialog();
        }

        private void LaunchProgBrowseBtn_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog dialog = new OpenFileDialog();
            dialog.Multiselect = false;
            dialog.AddExtension = true;
            dialog.DefaultExt = ".exe";
            dialog.Filter = global::DS4Windows.UiText.FileFilter("Exe (*.exe)|*.exe|Scripts (*.bat,*.cmd,*.ps1)|*.bat;*.cmd;*.ps1|All Files (*.*)|*.*");
            dialog.Title = global::DS4Windows.UiText.Get("Select Program");

            dialog.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            if (dialog.ShowDialog() == true)
            {
                launchProgVM.Filepath = dialog.FileName;
            }
        }

        private void PressKeySelectBtn_Click(object sender, RoutedEventArgs e)
        {
            DS4Windows.DS4ControlSettings settings = pressKeyVM.PrepareSettings();
            BindingWindow window = new BindingWindow(specialActVM.DeviceNum, settings,
                BindingWindow.ExposeMode.Keyboard);
            window.Owner = App.Current.MainWindow;
            window.ShowDialog();
            pressKeyVM.ReadSettings(settings);
            pressKeyVM.UpdateDescribeText();
            pressKeyVM.UpdateToggleControls();
        }
    }
}
