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

using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using DS4Windows;
using DS4WinWPF.DS4Forms.ViewModels.Util;

namespace DS4WinWPF.DS4Forms.ViewModels.SpecialActions
{
    public enum MacroRetriggerMode { Parallel, Synchronized, IgnoreWhileRunning }

    public class MacroViewModel : NotifyDataErrorBase
    {
        private bool useScanCode;
        private bool runTriggerRelease;
        private bool keepKeyState;
        private bool repeatHeld;
        private List<int> macro = new List<int>(1);
        private string macrostring;

        public bool UseScanCode { get => useScanCode; set => useScanCode = value; }
        public bool RunTriggerRelease { get => runTriggerRelease; set => runTriggerRelease = value; }
        public MacroRetriggerMode RetriggerMode { get; set; }
        public bool SyncRun => RetriggerMode == MacroRetriggerMode.Synchronized;
        public bool IndependentTiming { get; set; }
        public bool CanUseIndependentTiming => !KeepKeyState &&
            (macro.Count == 0 || macro.Any(SpecialAction.IsDigitalMacroButton));
        public bool KeepKeyState
        {
            get => keepKeyState;
            set
            {
                keepKeyState = value;
                RefreshTimingOptions();
            }
        }
        public string TimingWarning => MacroTimingWarnings.Describe(macro, KeepKeyState);
        public bool RepeatHeld { get => repeatHeld; set => repeatHeld = value; }
        public List<int> Macro { get => macro; set => macro = value; }
        public string Macrostring { get => macrostring;
            set
            {
                macrostring = value;
                MacrostringChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public event EventHandler MacrostringChanged;
        public event EventHandler UseScanCodeChanged;
        public event EventHandler RepeatHeldChanged;
        public event EventHandler TimingWarningChanged;
        public event EventHandler CanUseIndependentTimingChanged;

        private void RefreshTimingOptions()
        {
            TimingWarningChanged?.Invoke(this, EventArgs.Empty);
            CanUseIndependentTimingChanged?.Invoke(this, EventArgs.Empty);
        }

        public void LoadAction(SpecialAction action)
        {
            // A nested recorder save only edits the draft. Cancel must leave
            // the action currently used by the mapping thread untouched.
            macro = new List<int>(action.macro);

            useScanCode = action.keyType.HasFlag(DS4KeyType.ScanCode);
            runTriggerRelease = action.pressRelease;
            RetriggerMode = action.synchronized ? MacroRetriggerMode.Synchronized :
                action.ignoreWhileRunning ? MacroRetriggerMode.IgnoreWhileRunning : MacroRetriggerMode.Parallel;
            IndependentTiming = action.independentTiming;
            keepKeyState = action.keepKeyState;
            repeatHeld = action.keyType.HasFlag(DS4KeyType.RepeatMacro);
            UpdateMacroString();
        }

        public DS4ControlSettings PrepareSettings()
        {
            DS4ControlSettings settings = new DS4ControlSettings(DS4Controls.None);
            settings.action.actionMacro = macro.ToArray();
            settings.actionType = DS4ControlSettings.ActionType.Macro;
            settings.keyType = DS4KeyType.Macro;
            // Special Actions persist RepeatMacro, but the binding recorder
            // uses HoldMacro for its "Repeat while held" choice.
            if (repeatHeld)
            {
                settings.keyType |= DS4KeyType.HoldMacro;
            }
            if (useScanCode)
            {
                settings.keyType |= DS4KeyType.ScanCode;
            }

            return settings;
        }

        internal void ApplyRecording(DS4ControlSettings settings)
        {
            macro = new List<int>((int[])settings.action.actionMacro);
            repeatHeld = settings.keyType.HasFlag(DS4KeyType.HoldMacro);
            useScanCode = settings.keyType.HasFlag(DS4KeyType.ScanCode);
            RepeatHeldChanged?.Invoke(this, EventArgs.Empty);
            UseScanCodeChanged?.Invoke(this, EventArgs.Empty);
            UpdateMacroString();
        }

        public void SaveAction(SpecialAction action, bool edit = false)
        {
            Global.SaveAction(action.name, action.controls, 1, string.Join("/", macro), edit, extras: BuildExtras());
        }

        internal string BuildExtras()
        {
            List<string> extrasList = new List<string>();
            extrasList.Add(useScanCode ? "Scan Code" : null);
            extrasList.Add(runTriggerRelease ? "RunOnRelease" : null);
            extrasList.Add(SyncRun ? "Sync" : null);
            extrasList.Add(RetriggerMode == MacroRetriggerMode.IgnoreWhileRunning ? "IgnoreWhileRunning" : null);
            extrasList.Add(IndependentTiming ? "IndependentTiming" : null);
            extrasList.Add(keepKeyState ? "KeepKeyState" : null);
            extrasList.Add(repeatHeld ? "Repeat" : null);
            return string.Join("/", extrasList.Where(s => !string.IsNullOrEmpty(s)));
        }

        public void UpdateMacroString()
        {
            string temp = "";
            if (macro.Count > 0)
            {
                MacroParser macroParser = new MacroParser(macro.ToArray());
                macroParser.LoadMacro();
                temp = string.Join(", ", macroParser.GetMacroStrings());
            }

            Macrostring = temp;
            RefreshTimingOptions();
        }

        public override bool IsValid(SpecialAction action)
        {
            ClearOldErrors();

            bool valid = true;
            List<string> macroErrors = new List<string>();

            if (macro.Count == 0)
            {
                valid = false;
                macroErrors.Add("No macro defined");
                errors["Macro"] = macroErrors;
                RaiseErrorsChanged("Macro");
            }

            return valid;
        }

        public override void ClearOldErrors()
        {
            if (errors.Count > 0)
            {
                errors.Clear();
                RaiseErrorsChanged("Macro");
            }
        }
    }
}
