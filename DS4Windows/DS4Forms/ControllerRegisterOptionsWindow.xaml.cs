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
using System.Collections.Specialized;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Navigation;
using DS4WinWPF.DS4Forms.ViewModels;
using DS4Windows;

namespace DS4WinWPF.DS4Forms
{
    /// <summary>
    /// Interaction logic for ControllerRegisterOptions.xaml
    /// </summary>
    public partial class ControllerRegisterOptionsWindow : Window
    {
        private readonly ControllerRegDeviceOptsViewModel deviceOptsVM;
        private readonly ControlService service;
        private readonly ControlServiceDeviceOptions deviceOptions;
        private readonly ControllerListViewModel controllerList;
        private readonly bool firstLaunch;
        private bool closed;

        public ControllerRegisterOptionsWindow(ControlServiceDeviceOptions deviceOptions, ControlService service,
            SettingsViewModel settings = null, ControllerListViewModel controllerList = null, bool firstLaunch = false)
        {
            this.service = service;
            this.deviceOptions = deviceOptions;
            this.controllerList = controllerList;
            this.firstLaunch = firstLaunch;
            InitializeComponent();

            deviceOptsVM = new ControllerRegDeviceOptsViewModel(deviceOptions, service);

            devOptionsDockPanel.DataContext = deviceOptsVM;
            if (firstLaunch)
            {
                Width = 540;
                MinWidth = 410;
                Title = DS4WinWPF.Translations.Strings.FirstLaunch_WinTitle;
                deviceOptionsHeading.Text = UiText.Get("Choose your controllers");
                deviceOptionsDescription.Text = UiText.Get("You can change these choices later in Device Options.");
                deviceOptionsSecondary.Visibility = Visibility.Collapsed;
                Grid.SetColumnSpan(controllerSupportCard, 2);
                dsHidMiniHelp.Visibility = Visibility.Visible;
                autoEnableControllerSupportCheckBox.IsChecked = deviceOptions.AutomaticallyEnableControllerSupport;
                autoEnableControllerSupportCheckBox.Click += (_, _) =>
                    deviceOptions.AutomaticallyEnableControllerSupport = autoEnableControllerSupportCheckBox.IsChecked == true;
                closeBtn.Content = UiText.Get("Continue");
                closeBtn.SetResourceReference(StyleProperty, "BridgePrimaryButtonStyle");
                closeBtn.IsDefault = true;
                return;
            }

            autoEnableControllerSupportCheckBox.DataContext = settings;
            viiperDebugLoggingCheckBox.DataContext = settings;
            controllerTimingCaptureCheckBox.IsChecked = ViiperLatencyHistogram.Enabled;
            deviceOptsVM.ControllerSelectedIndexChanged += ChangeActiveDeviceTab;
            if (controllerList != null)
                controllerList.ControllerCol.CollectionChanged += DetectedControllers_CollectionChanged;
            service.RunningChanged += ControllerService_RunningChanged;
            deviceOptions.SupportChanged += ControllerSupportChanged;
            RefreshDetectedControllers();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            Window target = Owner ?? this;
            var screen = System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(target).Handle);
            double height = screen.WorkingArea.Height / System.Windows.Media.VisualTreeHelper.GetDpi(target).DpiScaleY;
            MaxHeight = Math.Max(MinHeight, height - 40);
        }

        private void DetectedControllers_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e) =>
            Dispatcher.InvokeAsync(RefreshDetectedControllers);

        private void ControllerService_RunningChanged(object sender, EventArgs e) =>
            Dispatcher.InvokeAsync(RefreshDetectedControllers);

        private void ControllerSupportChanged(ControllerSupportFamily family) => Dispatcher.InvokeAsync(() =>
        {
            if (!closed)
                deviceOptsVM.RefreshSupportSetting(family);
        });

        internal void RefreshDetectedControllers()
        {
            if (closed)
                return;

            bool running = service.running;
            var stopped = OverviewConnectionStatus.FromProgress(new ControllerDiscoveryProgress(ControllerDiscoveryPhase.Stopped));
            noDetectedControllers.Text = running
                ? UiText.Get("No controllers detected. Connect a controller via USB or Bluetooth and make sure its type is enabled.")
                : $"{stopped.Title}. {stopped.Detail}";

            var selected = controllerListBox.SelectedItem as DeviceListItem;
            if (deviceOptsVM.RefreshInputDevices(running ? service.DS4Controllers : Array.Empty<DS4Device>()) ||
                controllerListBox.ItemsSource == null)
            {
                controllerListBox.ItemsSource = deviceOptsVM.CurrentInputDevices;
                controllerListBox.SelectedItem = selected;
            }
        }

        private void DeviceOptionsBody_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (firstLaunch) return;
            bool compact = e.NewSize.Width < 620;
            int row = compact ? 1 : 0;
            if (Grid.GetRow(deviceOptionsSecondary) == row)
                return;

            int columnSpan = compact ? 2 : 1;
            Grid.SetColumnSpan(controllerSupportCard, columnSpan);
            Grid.SetColumn(deviceOptionsSecondary, compact ? 0 : 1);
            Grid.SetRow(deviceOptionsSecondary, row);
            Grid.SetColumnSpan(deviceOptionsSecondary, columnSpan);
            deviceOptionsSecondary.Margin = compact ? new Thickness(0, 14, 0, 0) : new Thickness(14, 0, 0, 0);
        }

        private void DetectedDeviceRow_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is not ListBoxItem { IsSelected: true } row) return;
            row.Focus();
            controllerListBox.SetCurrentValue(ListBox.SelectedIndexProperty, -1);
            e.Handled = true;
        }

        private void ChangeActiveDeviceTab(object sender, EventArgs e)
        {
            TabItem currentTab = deviceSettingsTabControl.SelectedItem as TabItem;
            if (currentTab != null)
            {
                currentTab.DataContext = null;
            }

            int tabIdx = deviceOptsVM.FindTabOptionsIndex();
            if (tabIdx >= 0)
            {
                TabItem pendingTab = deviceSettingsTabControl.Items[tabIdx] as TabItem;
                deviceOptsVM.FindFittingDataContext();
                pendingTab.DataContext = deviceOptsVM.DataContextObject;
            }

            deviceOptsVM.CurrentTabSelectedIndex = tabIdx;
        }

        private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = e.Uri.AbsoluteUri,
                UseShellExecute = true
            });
            e.Handled = true;
        }

        private void CloseBtn_Click(object sender, RoutedEventArgs e) => Close();

        private void Window_Closed(object sender, EventArgs e)
        {
            closed = true;
            if (!firstLaunch)
            {
                service.RunningChanged -= ControllerService_RunningChanged;
                deviceOptions.SupportChanged -= ControllerSupportChanged;
                if (controllerList != null)
                    controllerList.ControllerCol.CollectionChanged -= DetectedControllers_CollectionChanged;
                deviceOptsVM.SaveControllerConfigs();
            }

            devOptionsDockPanel.DataContext = null;
        }

    }
}
