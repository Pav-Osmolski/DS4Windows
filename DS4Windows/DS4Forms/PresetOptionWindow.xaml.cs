using System;
using System.Windows;
using DS4WinWPF.DS4Forms.ViewModels;

namespace DS4WinWPF.DS4Forms
{
    public partial class PresetOptionWindow : Window
    {
        private readonly PresetOptionViewModel presetOptionVM = new();
        private int deviceIndex;

        public MessageBoxResult Result { get; private set; } = MessageBoxResult.Cancel;
        public bool DelayPresetApply { get; set; }

        public PresetOptionWindow()
        {
            InitializeComponent();
        }

        public void SetupData(int index)
        {
            deviceIndex = index;
            presetOptionsPanel.DataContext = presetOptionVM;
        }

        public void ToPresetsScreen()
        {
            presetIntroPanel.Visibility = Visibility.Collapsed;
            presetOptionsPanel.Visibility = Visibility.Visible;
        }

        public void ApplyPreset()
        {
            presetOptionVM.ApplyPreset(deviceIndex);
        }

        private void NoPresetBtn_Click(object sender, RoutedEventArgs e) => Close();

        private void YesPresetBtn_Click(object sender, RoutedEventArgs e)
        {
            ToPresetsScreen();
            presetComboBox.Focus();
        }

        private void PresetCancelBtn_Click(object sender, RoutedEventArgs e) => Close();

        private void PresetApplyBtn_Click(object sender, RoutedEventArgs e)
        {
            if (!DelayPresetApply)
            {
                ApplyPreset();
            }

            Result = MessageBoxResult.OK;
            Close();
        }

        private void Window_Closed(object sender, EventArgs e)
        {
            presetOptionsPanel.DataContext = null;
        }
    }
}
