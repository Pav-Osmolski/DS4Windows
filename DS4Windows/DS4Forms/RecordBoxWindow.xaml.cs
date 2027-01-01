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
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using DS4Windows;
using DS4Windows.Switch2;
using DS4WinWPF.DS4Control;

namespace DS4WinWPF.DS4Forms
{
    /// <summary>
    /// Interaction logic for RecordBoxWindow.xaml
    /// </summary>
    public partial class RecordBoxWindow : Window
    {
        public event EventHandler Saved;
        private readonly RecordBox box;
        internal MacroRecordingSource RecordingSource
        {
            init => box.RecordBoxVM.RecordingSource = value;
        }
        internal bool KeepKeyState
        {
            init => box.KeepKeyState = value;
        }

        public RecordBoxWindow(int deviceNum, DS4ControlSettings settings, bool repeatable = true,
            bool shift = false, Switch2ModeShiftScope? modeShiftScope = null)
        {
            InitializeComponent();

            box = new RecordBox(deviceNum, settings, shift, repeatable: repeatable,
                modeShiftScope: modeShiftScope);
            Closed += (_, _) => box.EndRecordingSession();
            mainPanel.Children.Add(box);

            box.Save += RecordBox_Save;
            box.Cancel += Box_Cancel;
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            WindowPlacementHelper.RestoreMacroEditorBounds(this, Global.MacroEditorBounds);
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            base.OnClosing(e);
            if (!e.Cancel && WindowPlacementHelper.ReadMacroEditorBounds(this) is { } bounds)
                Global.MacroEditorBounds = bounds;
        }

        private void Box_Cancel(object sender, EventArgs e)
        {
            Close();
        }

        private void RecordBox_Save(object sender, EventArgs e)
        {
            Saved?.Invoke(this, EventArgs.Empty);
            DialogResult = true;
        }
    }
}
