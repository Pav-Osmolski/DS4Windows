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
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Drawing;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Runtime.InteropServices;
using DS4Windows;
using static DS4Windows.Util;
using Microsoft.Win32;

namespace DS4WinWPF.DS4Forms.ViewModels
{
    public class SettingsViewModel
    {
        // Re-Enable Ex Mode
        public bool HideDS4Controller
        {
            get => DS4Windows.Global.UseExclusiveMode;
            set => DS4Windows.Global.UseExclusiveMode = value;
        }

        public IReadOnlyList<OutputControllerChoice> MultiplayerOutputs { get; } =
            OutputControllerChoice.All.Prepend(new OutputControllerChoice(OutContType.None)).ToArray();

        public bool MultiplayerEnabled
        {
            get => Global.MultiplayerEnabled;
            set => Global.MultiplayerEnabled = value;
        }

        public OutContType MultiplayerFirst
        {
            get => Global.MultiplayerFirst;
            set => Global.MultiplayerFirst = value;
        }

        public OutContType MultiplayerSecond
        {
            get => Global.MultiplayerSecond;
            set => Global.MultiplayerSecond = value;
        }

        public bool ExtraMotionServer
        {
            get => Global.ExtraMotionServer;
            set => Global.ExtraMotionServer = value;
        }

        public int ExtraMotionPort
        {
            get => Global.ExtraMotionPort;
            set => Global.ExtraMotionPort = value;
        }

        public string BluetoothPlaybackDepth
        {
            get => DS4Windows.InputDevices.DualSenseBluetoothPlayout.Format(Global.BluetoothPlaybackDepth);
            set
            {
                if (value == null) return;
                byte depth = DS4Windows.InputDevices.DualSenseBluetoothPlayout.Parse(value);
                if (depth == Global.BluetoothPlaybackDepth) return;
                Global.BluetoothPlaybackDepth = depth;
                Global.Save();
            }
        }

        public bool SkipDelayedControllerMedia
        {
            get => Global.SkipDelayedControllerMedia;
            set
            {
                if (value == Global.SkipDelayedControllerMedia) return;
                Global.SkipDelayedControllerMedia = value;
                Global.Save();
            }
        }

        public bool GameBarBluetoothInputRecovery
        {
            get => Global.GameBarBluetoothInputRecovery;
            set => Global.GameBarBluetoothInputRecovery = value;
        }

        public bool KeepControllersHiddenOnReconnect
        {
            get => DS4Windows.Global.KeepControllersHiddenOnReconnect;
            set => DS4Windows.Global.KeepControllersHiddenOnReconnect = value;
        }

        public bool ReclaimSteamInput
        {
            get => DS4Windows.Global.ReclaimSteamInput;
            set => DS4Windows.Global.ReclaimSteamInput = value;
        }

        public bool SwipeTouchSwitchProfile { get => DS4Windows.Global.SwipeProfiles;
            set => DS4Windows.Global.SwipeProfiles = value; }

        public bool AutomaticallyEnableControllerSupport => DS4Windows.Global.DeviceOptions.AutomaticallyEnableControllerSupport;

        public bool AutomaticJoyConPairing
        {
            get => DS4Windows.Global.DeviceOptions.JoyConDeviceOpts.
                AutomaticPairing;
            set
            {
                if (DS4Windows.Global.DeviceOptions.JoyConDeviceOpts.
                        AutomaticPairing == value)
                {
                    return;
                }
                DS4Windows.Global.DeviceOptions.JoyConDeviceOpts.
                    AutomaticPairing = value;
                DS4Windows.Global.Save();
            }
        }

        private bool runAtStartup;
        private bool changingStartupRegistration;
        private StartupRegistrationState startupRegistration;
        private readonly Func<StartupRegistrationState> readStartupRegistration;
        private readonly Action<StartupRegistrationMode> changeStartupRegistration;
        private readonly Action refreshViiperStartup;
        private readonly Action<string> reportStartupError;
        private readonly Action<string> logStartupDiagnostic;
        public bool RunAtStartup
        {
            get => runAtStartup;
            set
            {
                if (!CanChangeStartupPreference || changingStartupRegistration || runAtStartup == value) return;
                ApplyStartupRegistration(value ? StartupRegistrationMode.Program : StartupRegistrationMode.Disabled);
            }
        }
        public event EventHandler RunAtStartupChanged;

        private bool runStartProg;
        public bool RunStartProg
        {
            get => runStartProg;
            set
            {
                if (!CanChangeStartupMode || changingStartupRegistration || !runAtStartup || !value || runStartProg) return;
                ApplyStartupRegistration(StartupRegistrationMode.Program);
            }
        }
        public event EventHandler RunStartProgChanged;

        private bool runStartTask;
        public bool RunStartTask
        {
            get => runStartTask;
            set
            {
                if (!CanChangeStartupMode || changingStartupRegistration || !runAtStartup || !value || runStartTask) return;
                ApplyStartupRegistration(StartupRegistrationMode.Task);
            }
        }
        public event EventHandler RunStartTaskChanged;

        private bool canWriteTask;
        public bool CanWriteTask => canWriteTask && SystemIntegrationEnabled && !startupRegistration.TaskConflict;
        public event EventHandler CanWriteTaskChanged;
        public bool SystemIntegrationEnabled => !PortableLabContext.IsActive;
        public bool CanChangeStartupPreference => SystemIntegrationEnabled && startupRegistration.ReadError == null;
        public event EventHandler CanChangeStartupPreferenceChanged;
        public bool CanChangeStartupMode => CanChangeStartupPreference && !startupRegistration.SetupDeferred;
        public event EventHandler CanChangeStartupModeChanged;
        public string StartupStatusText => startupRegistration.StatusText;
        public event EventHandler StartupStatusTextChanged;
        public Visibility StartupStatusVisibility => string.IsNullOrEmpty(StartupStatusText)
            ? Visibility.Collapsed : Visibility.Visible;
        public event EventHandler StartupStatusVisibilityChanged;


        public ImageSource questionMarkSource;
        public ImageSource QuestionMarkSource { get => questionMarkSource; }

        private Visibility showRunStartPanel = Visibility.Collapsed;
        public Visibility ShowRunStartPanel {
            get => showRunStartPanel;
            set
            {
                if (showRunStartPanel == value) return;
                showRunStartPanel = value;
                ShowRunStartPanelChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public event EventHandler ShowRunStartPanelChanged;

        private Visibility _isProfileChangedCheckVisible;

        public Visibility IsProfileChangedCheckVisible
        {
            get => _isProfileChangedCheckVisible;
            private set
            {
                _isProfileChangedCheckVisible = value;
                IsProfileChangedCheckVisibleChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public event EventHandler IsProfileChangedCheckVisibleChanged;

        public bool ProfileChangedNotification
        {
            get => Global.ProfileChangedNotification;
            set => Global.ProfileChangedNotification = value;
        }

        public int ShowNotificationsIndex
        {
            get => DS4Windows.Global.Notifications;
            set
            {
                Global.Notifications = value;
                // display only when all notifications are on
                IsProfileChangedCheckVisible = value == 2 ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        public bool DisconnectBTStop { get => DS4Windows.Global.DCBTatStop; set => DS4Windows.Global.DCBTatStop = value; }
        public bool FlashHighLatency { get => DS4Windows.Global.FlashWhenLate; set => DS4Windows.Global.FlashWhenLate = value; }
        public int FlashHighLatencyAt { get => DS4Windows.Global.FlashWhenLateAt; set => DS4Windows.Global.FlashWhenLateAt = value; }
        public bool StartMinimize { get => DS4Windows.Global.StartMinimized; set => DS4Windows.Global.StartMinimized = value; }
        public bool MinimizeToTaskbar { get => DS4Windows.Global.MinToTaskbar; set => DS4Windows.Global.MinToTaskbar = value; }
        public bool CloseMinimizes { get => DS4Windows.Global.CloseMini; set => DS4Windows.Global.CloseMini = value; }
        public bool QuickCharge { get => DS4Windows.Global.QuickCharge; set => DS4Windows.Global.QuickCharge = value; }
        public bool ProfileEditorTimingLogging
        {
            get => DS4Windows.Global.ProfileEditorTimingLogging;
            set
            {
                if (DS4Windows.Global.ProfileEditorTimingLogging == value) return;
                DS4Windows.Global.ProfileEditorTimingLogging = value;
                DS4Windows.Global.Save();
            }
        }

        public bool VerboseStartupLogging
        {
            get => DS4Windows.Global.VerboseStartupLogging;
            set
            {
                if (DS4Windows.Global.VerboseStartupLogging == value)
                {
                    return;
                }

                DS4Windows.Global.VerboseStartupLogging = value;
                VerboseStartupLoggingChanged?.Invoke(this, EventArgs.Empty);
                DS4Windows.Global.Save();
            }
        }

        public bool ViiperDebugLogging
        {
            get => Global.ViiperDebugLogging;
            set
            {
                if (!SystemIntegrationEnabled || value == Global.ViiperDebugLogging) return;
                bool previous = Global.ViiperDebugLogging;
                try
                {
                    Global.ViiperDebugLogging = value;
                    if (!Global.Save()) throw new IOException(global::DS4Windows.UiText.Get("DS4Windows settings could not be saved."));
                }
                catch (Exception error)
                {
                    Global.ViiperDebugLogging = previous;
                    MessageBox.Show(global::DS4Windows.UiText.Get("The VIIPER logging preference could not be saved. ") + error.Message,
                        global::DS4Windows.UiText.Get("VIIPER debug logging"), MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                ViiperDebugLoggingChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler ViiperDebugLoggingChanged;

        public event EventHandler VerboseStartupLoggingChanged;
        public event EventHandler LogRetentionDaysChanged;
        public int[] LogRetentionChoices => StoredLogManager.RetentionChoices;
        public int LogRetentionDays
        {
            get => Global.LogRetentionDays;
            set
            {
                int normalized = StoredLogManager.NormalizeRetentionDays(value);
                if (Global.LogRetentionDays == normalized) return;
                Global.LogRetentionDays = normalized;
                Global.Save();
                LogRetentionDaysChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public bool PromptForViiperSetup
        {
            get => !DS4Windows.Global.SuppressViiperSetupPrompt;
            set
            {
                bool suppress = !value;
                if (DS4Windows.Global.SuppressViiperSetupPrompt == suppress)
                {
                    return;
                }

                DS4Windows.Global.SuppressViiperSetupPrompt = suppress;
                DS4Windows.Global.Save();
            }
        }

        public bool ShowViiperTrayIcon
        {
            get => Global.ShowViiperTrayIcon;
            set
            {
                if (!SystemIntegrationEnabled || value == Global.ShowViiperTrayIcon) return;
                bool previous = Global.ShowViiperTrayIcon;
                try
                {
                    ViiperTrayPreference.Apply(previous, value, visible =>
                    {
                        Global.ShowViiperTrayIcon = visible;
                        if (!Global.Save()) throw new IOException(global::DS4Windows.UiText.Get("DS4Windows settings could not be saved."));
                    }, visible => ViiperTrayPreference.WriteStartupPreference(visible));
                }
                catch (Exception error)
                {
                    Global.ShowViiperTrayIcon = previous;
                    string message = "The VIIPER tray preference could not be saved. " + error.Message;
                    DS4Windows.AppLogger.LogToGui(message, true);
                    MessageBox.Show(message, global::DS4Windows.UiText.Get("VIIPER tray icon"), MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                ShowViiperTrayIconChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler ShowViiperTrayIconChanged;

        public bool PreserveWindowsAudioOutput
        {
            get => Global.PreserveWindowsAudioOutput;
            set
            {
                if (value == Global.PreserveWindowsAudioOutput) return;
                Global.PreserveWindowsAudioOutput = value;
                Global.Save();
            }
        }

        public int IconChoiceIndex
        {
            get => (int)DS4Windows.Global.UseIconChoice;
            set
            {
                int temp = (int)DS4Windows.Global.UseIconChoice;
                if (temp == value) return;
                DS4Windows.Global.UseIconChoice = (DS4Windows.TrayIconChoice)value;
                IconChoiceIndexChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler IconChoiceIndexChanged;

        public bool ShowTooltips
        {
            get => Global.ShowTooltips;
            set
            {
                if (value == Global.ShowTooltips) return;
                Global.ShowTooltips = value;
                if (!value) AppToolTips.Dismiss();
                Global.Save();
            }
        }

        public IReadOnlyList<SidebarIconOption> SidebarIconChoices => SidebarIconCatalog.Choices;

        public int SidebarIconIndex
        {
            get => (int)Global.UseSidebarIcon;
            set
            {
                if (value < 0 || value >= SidebarIconChoices.Count || value == SidebarIconIndex) return;
                Global.UseSidebarIcon = SidebarIconChoices[value].Value;
                SidebarIconIndexChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler SidebarIconIndexChanged;

        public double SidebarIconHue
        {
            get => Global.SidebarIconHue;
            set
            {
                double hue = SidebarIconPolicy.NormalizeHue(value);
                if (hue == Global.SidebarIconHue) return;
                Global.SidebarIconHue = hue;
                SidebarIconHueChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler SidebarIconHueChanged;

        public int AppChoiceIndex
        {
            get => (int)DS4Windows.Global.UseCurrentTheme;
            set
            {
                if (value < 0 || value >= AppThemeChoices.Count) return;
                int temp = (int)DS4Windows.Global.UseCurrentTheme;
                if (temp == value) return;
                DS4Windows.Global.UseCurrentTheme = (DS4Windows.AppThemeChoice)value;
                AppChoiceIndexChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler AppChoiceIndexChanged;

        public IReadOnlyList<Themes.AppThemeItem> AppThemeChoices => Themes.AppThemeCatalog.Choices;
        private System.Collections.ObjectModel.ObservableCollection<Themes.AppAccentItem> appAccentChoices;
        public System.Collections.ObjectModel.ObservableCollection<Themes.AppAccentItem> AppAccentChoices =>
            appAccentChoices ??= new(Themes.AppThemeCatalog.AccentChoices(Global.AppAccent));
        public string AppAccent
        {
            get => Global.AppAccent;
            set
            {
                if (value == null) return; // Ignore a selector's transient empty state.
                string normal = Themes.AppThemeCatalog.NormalizeAccent(value);
                if (normal == Global.AppAccent) return;
                Global.AppAccent = normal;
                if (!AppAccentChoices.Any(item => item.Value == normal))
                    AppAccentChoices.Add(new(normal, "Custom colour", normal));
                AppAccentChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler AppAccentChanged;

        public bool CheckForUpdates
        {
            get => DS4Windows.Global.CheckWhen > 0;
            set
            {
                DS4Windows.Global.CheckWhen = value ? 24 : 0;
                CheckForNoUpdatesWhen();
            }
        }
        public event EventHandler CheckForUpdatesChanged;

        public bool ShowReopenAfterUpdate => SystemIntegrationEnabled && InstallationModeInfo.IsInstalled;

        public bool ReopenAfterUpdate
        {
            get => Global.ReopenAfterUpdate;
            set
            {
                if (value == Global.ReopenAfterUpdate) return;
                Global.ReopenAfterUpdate = value;
                Global.Save();
            }
        }

        public int CheckEvery
        {
            get
            {
                int temp = DS4Windows.Global.CheckWhen;
                if (temp > 23)
                {
                    temp = temp / 24;
                }
                return temp;
            }
            set
            {
                int temp;
                if (checkEveryUnitIdx == 0 && value < 24)
                {
                    temp = DS4Windows.Global.CheckWhen;
                    if (temp != value)
                    {
                        DS4Windows.Global.CheckWhen = value;
                        CheckForNoUpdatesWhen();
                    }
                }
                else if (checkEveryUnitIdx == 1)
                {
                    temp = DS4Windows.Global.CheckWhen / 24;
                    if (temp != value)
                    {
                        DS4Windows.Global.CheckWhen = value * 24;
                        CheckForNoUpdatesWhen();
                    }
                }
            }
        }
        public event EventHandler CheckEveryChanged;

        private int checkEveryUnitIdx = 1;
        public int CheckEveryUnit
        {
            get
            {
                return checkEveryUnitIdx;
            }
            set
            {
                if (checkEveryUnitIdx == value) return;
                checkEveryUnitIdx = value;
                CheckEveryUnitChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler CheckEveryUnitChanged;

        public bool UseOSCServer
        {
            get => DS4Windows.Global.isUsingOSCServer();
            set
            {
                if (DS4Windows.Global.isUsingOSCServer() == value) return;
                DS4Windows.Global.setUsingOSCServer(value);
                UseOSCServerChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler UseOSCServerChanged;
        public int OscPort { get => DS4Windows.Global.getOSCServerPortNum(); set => DS4Windows.Global.setOSCServerPort(value); }
        
        public bool InterpretingOscMonitoring { get => DS4Windows.Global.isInterpretingOscMonitoring(); set => DS4Windows.Global.setInterpretingOscMonitoring(value); }

        public bool UseOSCSender
        {
            get => DS4Windows.Global.isUsingOSCSender();
            set
            {
                if (DS4Windows.Global.isUsingOSCSender() == value) return;
                DS4Windows.Global.setUsingOSCSender(value);
                UseOSCSenderChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler UseOSCSenderChanged;
        public int OscSendPort { get => DS4Windows.Global.getOSCSenderPortNum(); set => DS4Windows.Global.setOSCSenderPort(value); }

        public string OscSenderAddress
        {
            get => DS4Windows.Global.getOSCSenderAddress();
            set => DS4Windows.Global.setOSCSenderAddress(value);
        }


        public bool UseUDPServer
        {
            get => DS4Windows.Global.isUsingUDPServer();
            set
            {
                if (DS4Windows.Global.isUsingUDPServer() == value) return;
                DS4Windows.Global.setUsingUDPServer(value);
                UseUDPServerChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler UseUDPServerChanged;

        public string UdpIpAddress { get => DS4Windows.Global.getUDPServerListenAddress();
            set => DS4Windows.Global.setUDPServerListenAddress(value); }
        public int UdpPort { get => DS4Windows.Global.getUDPServerPortNum(); set => DS4Windows.Global.setUDPServerPort(value); }

        // Keep edits local until Apply validates the entire endpoint. A failed
        // bind can retain a valid requested preference, but an invalid draft
        // must not silently enable the previous endpoint on the next Start.
        private bool useDSXUDPServer = DS4Windows.Global.IsUsingDSXUDPServer();
        public bool UseDSXUDPServer
        {
            get => useDSXUDPServer;
            set
            {
                if (useDSXUDPServer == value) return;
                useDSXUDPServer = value;
                UseDSXUDPServerChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler UseDSXUDPServerChanged;

        public string DSXUdpIpAddress { get; set; } = DS4Windows.Global.GetDSXUDPServerListenAddress();

        public int DSXUdpPort { get; set; } = DS4Windows.Global.GetDSXUDPServerPortNum();

        public bool UseUdpSmoothing
        {
            get => DS4Windows.Global.UseUDPSeverSmoothing;
            set
            {
                bool temp = DS4Windows.Global.UseUDPSeverSmoothing;
                if (temp == value) return;
                DS4Windows.Global.UseUDPSeverSmoothing = value;
                UseUdpSmoothingChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler UseUdpSmoothingChanged;

        public Visibility UdpServerOneEuroPanelVisibility
        {
            get => DS4Windows.Global.isUsingUDPServer() && DS4Windows.Global.UseUDPSeverSmoothing ? Visibility.Visible : Visibility.Collapsed;
        }
        public event EventHandler UdpServerOneEuroPanelVisibilityChanged;

        public double UdpSmoothMinCutoff
        {
            get => DS4Windows.Global.UDPServerSmoothingMincutoff;
            set
            {
                double temp = DS4Windows.Global.UDPServerSmoothingMincutoff;
                if (temp == value) return;
                DS4Windows.Global.UDPServerSmoothingMincutoff = value;
                UdpSmoothMinCutoffChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler UdpSmoothMinCutoffChanged;

        public double UdpSmoothBeta
        {
            get => DS4Windows.Global.UDPServerSmoothingBeta;
            set
            {
                double temp = DS4Windows.Global.UDPServerSmoothingBeta;
                if (temp == value) return;
                DS4Windows.Global.UDPServerSmoothingBeta = value;
                UdpSmoothBetaChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler UdpSmoothBetaChanged;

        public bool UseCustomSteamFolder
        {
            get => DS4Windows.Global.UseCustomSteamFolder;
            set
            {
                DS4Windows.Global.UseCustomSteamFolder = value;
                UseCustomSteamFolderChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler UseCustomSteamFolderChanged;

        public string CustomSteamFolder
        {
            get => DS4Windows.Global.CustomSteamFolder;
            set
            {
                string temp = DS4Windows.Global.CustomSteamFolder;
                if (temp == value) return;
                if (Directory.Exists(value) || value == string.Empty)
                {
                    DS4Windows.Global.CustomSteamFolder = value;
                }
            }
        }

        private bool viewEnabled = true;
        public bool ViewEnabled
        {
            get => viewEnabled;
            set
            {
                viewEnabled = value;
                ViewEnabledChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler ViewEnabledChanged;

        public string FakeExeName
        {
            get => DS4Windows.Global.FakeExeName;
            set
            {
                string temp = DS4Windows.Global.FakeExeName;
                if (temp == value) return;
                try
                {
                    if (!string.IsNullOrEmpty(value)) CreateFakeExe(value);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
                {
                    AppLogger.LogToGui("Could not create the executable alias: " + ex.Message, true);
                    MessageBox.Show(global::DS4Windows.UiText.Get("The executable name was not changed. ") + ex.Message,
                        global::DS4Windows.UiText.Get("Executable name"), MessageBoxButton.OK, MessageBoxImage.Warning);
                    FakeExeNameChanged?.Invoke(this, EventArgs.Empty);
                    return;
                }
                DS4Windows.Global.FakeExeName = value;
                if (!PortableLabContext.IsActive && !string.IsNullOrEmpty(temp))
                {
                    try
                    {
                        if (!ExecutableAliasFiles.RemoveOwned(DS4Windows.Global.exelocation, temp, ApplicationPaths.UsesPackagedRuntime))
                            AppLogger.LogToGui("Previous executable alias was left in place because it is in use or no longer matches this build.", false);
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
                    {
                        AppLogger.LogToGui("Previous executable alias was left in place: " + ex.Message, false);
                    }
                }
                FakeExeNameChanged?.Invoke(this, EventArgs.Empty);
                FakeExeNameChangeCompare?.Invoke(this, temp, value);
            }
        }
        public event EventHandler FakeExeNameChanged;
        public event FakeExeNameChangeHandler FakeExeNameChangeCompare;
        public delegate void FakeExeNameChangeHandler(SettingsViewModel sender,
            string oldvalue, string newvalue);


        public bool HidHideClientFound
        {
            get
            {
                bool result = DS4Windows.Global.hidHideInstalled &&
                    !string.IsNullOrEmpty(DS4Windows.Util.GetHidHideClientPath());

                return result;
            }
        }
        public event EventHandler HidHideClientFoundChanged;

        private List<MonitorChoiceListing> absMonitorChoices = new List<MonitorChoiceListing>();
        public List<MonitorChoiceListing> AbsMonitorChoices => absMonitorChoices;
        public event EventHandler AbsMonitorChoicesChanged;

        //private string absMonitorSettingEDID = string.Empty;
        public string AbsMonitorSettingEDID
        {
            get => Global.AbsoluteDisplayEDID;
            set => Global.AbsoluteDisplayEDID = value;
        }

        public int ProcessPriorityIndex
        {
            get => Global.ProcessPriority;
            set
            {
                Global.ProcessPriority = value;
                ProcessPriorityIndexChanged?.Invoke(this, EventArgs.Empty);
            }

        }

        public event EventHandler ProcessPriorityIndexChanged;

        public SettingsViewModel()
        {
            readStartupRegistration = StartupMethods.ReadRegistrationState;
            changeStartupRegistration = StartupMethods.SetRegistrationMode;
            refreshViiperStartup = ViiperSetupManager.RefreshSelectedStartupTaskAfterRunAtStartupChange;
            reportStartupError = ReportStartupChangeFailure;
            logStartupDiagnostic = error => DS4Windows.AppLogger.LogToGui(
                "Could not read Windows startup settings: " + error, true);
            checkEveryUnitIdx = 1;
            IsProfileChangedCheckVisible = Global.Notifications == 2 ? Visibility.Visible : Visibility.Collapsed;

            int checklapse = DS4Windows.Global.CheckWhen;
            if (checklapse < 24 && checklapse > 0)
            {
                checkEveryUnitIdx = 0;
            }

            Icon img = SystemIcons.Question;
            ImageSource wpfBitmap =
                 Imaging.CreateBitmapSourceFromHBitmap(
                      img.ToBitmap().GetHbitmap(), IntPtr.Zero, Int32Rect.Empty,
                      BitmapSizeOptions.FromEmptyOptions());
            questionMarkSource = wpfBitmap;

            canWriteTask = DS4Windows.Global.IsAdministrator();
            try
            {
                SetStartupDisplay(readStartupRegistration());
            }
            catch (Exception ex)
            {
                SetStartupDisplay(new(false, false, ReadError: ex.Message));
            }

            RefreshMonitorChoices();

            UseUdpSmoothingChanged += SettingsViewModel_UseUdpSmoothingChanged;
            UseUDPServerChanged += SettingsViewModel_UseUDPServerChanged;
            SystemEvents.DisplaySettingsChanged += SystemEvents_DisplaySettingsChanged;

            //CheckForUpdatesChanged += SettingsViewModel_CheckForUpdatesChanged;
        }

        private void SystemEvents_DisplaySettingsChanged(object sender, EventArgs e)
        {
            RefreshMonitorChoices();
        }

        private void SettingsViewModel_UseUDPServerChanged(object sender, EventArgs e)
        {
            UdpServerOneEuroPanelVisibilityChanged?.Invoke(this, EventArgs.Empty);
        }

        private void SettingsViewModel_UseUdpSmoothingChanged(object sender, EventArgs e)
        {
            UdpServerOneEuroPanelVisibilityChanged?.Invoke(this, EventArgs.Empty);
        }

        // The isolated constructor exercises the same setters with no Windows
        // discovery, monitor enumeration, icons, or real startup registrations.
        internal SettingsViewModel(Func<StartupRegistrationState> read,
            Action<StartupRegistrationMode> change, Action refresh,
            Action<string> reportError, Action<string> logDiagnostic = null)
        {
            readStartupRegistration = read ?? throw new ArgumentNullException(nameof(read));
            changeStartupRegistration = change ?? throw new ArgumentNullException(nameof(change));
            refreshViiperStartup = refresh ?? throw new ArgumentNullException(nameof(refresh));
            reportStartupError = reportError ?? throw new ArgumentNullException(nameof(reportError));
            logStartupDiagnostic = logDiagnostic;
            canWriteTask = true;
            SetStartupDisplay(readStartupRegistration());
        }

        private void ApplyStartupRegistration(StartupRegistrationMode mode)
        {
            changingStartupRegistration = true;
            try
            {
                StartupRegistrationChangeResult result = StartupRegistrationChange.Apply(
                    mode, startupRegistration, readStartupRegistration, changeStartupRegistration);
                SetStartupDisplay(result.State);
                if (!result.Success)
                {
                    reportStartupError(result.Error);
                    return;
                }
                try { refreshViiperStartup(); }
                catch (Exception error) { reportStartupError(error.Message); }
            }
            finally { changingStartupRegistration = false; }
        }

        private void SetStartupDisplay(StartupRegistrationState state)
        {
            if (state.ReadError != null && state.ReadError != startupRegistration.ReadError)
                logStartupDiagnostic?.Invoke(state.ReadError);
            startupRegistration = state;
            runAtStartup = state.RunAtStartupRequested;
            runStartTask = state.Task || state.Pending;
            runStartProg = !runStartTask;
            ShowRunStartPanel = runAtStartup ? Visibility.Visible : Visibility.Collapsed;
            RunAtStartupChanged?.Invoke(this, EventArgs.Empty);
            RunStartProgChanged?.Invoke(this, EventArgs.Empty);
            RunStartTaskChanged?.Invoke(this, EventArgs.Empty);
            CanChangeStartupPreferenceChanged?.Invoke(this, EventArgs.Empty);
            CanChangeStartupModeChanged?.Invoke(this, EventArgs.Empty);
            CanWriteTaskChanged?.Invoke(this, EventArgs.Empty);
            StartupStatusTextChanged?.Invoke(this, EventArgs.Empty);
            StartupStatusVisibilityChanged?.Invoke(this, EventArgs.Empty);
        }

        private static void ReportStartupChangeFailure(string error)
        {
            DS4Windows.AppLogger.LogToGui("The startup change could not be completed. " + error, true);
            const string message = "The startup change could not be completed. Check the status under Run at Startup in Settings, and see the Log tab for details. You can still open DS4Windows manually.";
            MessageBox.Show(message, global::DS4Windows.UiText.Get("Run at startup"), MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        private void SettingsViewModel_CheckForUpdatesChanged(object sender, EventArgs e)
        {
            if (!CheckForUpdates)
            {
                CheckEveryChanged?.Invoke(this, EventArgs.Empty);
                CheckEveryUnitChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        private void CheckForNoUpdatesWhen()
        {
            if (DS4Windows.Global.CheckWhen == 0)
            {
                checkEveryUnitIdx = 1;
            }

            CheckForUpdatesChanged?.Invoke(this, EventArgs.Empty);
            CheckEveryChanged?.Invoke(this, EventArgs.Empty);
            CheckEveryUnitChanged?.Invoke(this, EventArgs.Empty);
        }

        public void CreateFakeExe(string filename)
        {
            if (PortableLabContext.IsActive) return;
            ExecutableAliasFiles.Create(DS4Windows.Global.exelocation, filename, ApplicationPaths.UsesPackagedRuntime);
        }

        public void DriverCheckRefresh()
        {
            HidHideClientFoundChanged?.Invoke(this, EventArgs.Empty);
        }

        private void RefreshMonitorChoices()
        {
            absMonitorChoices.Clear();
            absMonitorChoices.Add(new MonitorChoiceListing()
            {
                DisplayName = global::DS4Windows.UiText.Get("All Monitors"),
                EDID = string.Empty,
                Index = 0,
            });

            int idx = 1;
            foreach(DISPLAY_DEVICE tempDis in Global.GrabCurrentMonitors())
            {
                absMonitorChoices.Add(new MonitorChoiceListing()
                {
                    DisplayName = tempDis.DeviceString,
                    EDID = tempDis.DeviceID,
                    Index = idx,
                });

                idx++;
            }

            AbsMonitorChoicesChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public struct MonitorChoiceListing
    {
        private int idx;
        public int Index
        {
            get => idx;
            set => idx = value;
        }

        private string edid;
        public string EDID
        {
            get => edid;
            set => edid = value;
        }

        private string displayName;
        public string DisplayName
        {
            get => displayName;
            set => displayName = value;
        }

        public string DisplayItemString
        {
            get => $"{idx}: {displayName}";
        }
    }
}
