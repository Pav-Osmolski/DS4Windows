using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Shapes;
using System.Windows.Threading;
using DS4Windows;
using DS4Windows.InputDevices;
using DS4WinWPF.DS4Forms.ViewModels;

namespace DS4WinWPF.DS4Forms;

public partial class ControllerOverviewControl
{
    private readonly MappingLiveInputSnapshot overviewInput = new(new MappingLiveInputSource());
    private DispatcherTimer overviewReadingsTimer;
    private DS4Device readingsDevice;
    private int readingsSlot = -1;
    private bool refreshingQuickSettings;
    private (CompositeDeviceModel Controller, string Profile)? hapticsGainDrag;
    private CompositeDeviceModel profilePickerController;
    private ProfileEntity profilePickerChoice;
    private string profilePickerInitialProfile;

    public event EventHandler<int> ProfileSectionRequested;
    public event EventHandler<int> ProfileSelectionRequested;
    public event EventHandler<ProfileFeatureSettingsChangedEventArgs> QuickProfileSettingsChanged;

    private CompositeDeviceModel QuickController => (DataContext as MainWindowsViewModel)?.SelectedController;
    private bool HasQuickProfile => (DataContext as MainWindowsViewModel)?.HasSelectedProfile == true;

    private void InitializeQuickSettings()
    {
        overviewReadingsTimer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(50)
        };
        overviewReadingsTimer.Tick += (_, _) => ReadOverviewInputs();
        overviewReadingsCard.IsVisibleChanged += (_, _) => UpdateReadingsTimer();
        Unloaded += (_, _) => overviewReadingsTimer.Stop();
    }

    private void RefreshQuickSettings()
    {
        if (overviewReadingsTimer == null || refreshingQuickSettings) return;

        refreshingQuickSettings = true;
        try
        {
            var controller = QuickController;
            int slot = controller?.DevIndex ?? -1;
            bool hasController = (uint)slot < Global.MAX_DS4_CONTROLLER_COUNT && controller.Device != null;
            bool hasProfile = hasController && HasQuickProfile;
            bool temporary = hasProfile && Global.useTempProfile[slot];

            bool showPicker = Layout.ShowProfilePicker && hasController &&
                controller.PrimaryDevice && controller.ProfileListCol.Count > 0;
            overviewProfilePicker.Visibility = VisibleWhen(showPicker);
            if (profilePickerController != null && (!showPicker ||
                !ReferenceEquals(profilePickerController, controller) ||
                profilePickerInitialProfile != controller.SelectedProfile))
            {
                profilePickerChoice = null;
                overviewProfilePicker.IsDropDownOpen = false;
            }

            bool automatic = temporary && ProfileSwipePolicy.IsAutoProfile(slot, controller.SelectedProfile);
            overviewProfileStatus.Visibility = temporary
                ? (showPicker ? Visibility.Visible : Visibility.Hidden)
                : Visibility.Collapsed;
            overviewProfileStatus.Text = temporary
                ? UiText.Format(automatic ? "Auto Profile: {0}" : "Temporary profile: {0}", controller.SelectedProfile)
                : string.Empty;

            bool showHaptics = Layout.ShowAudioHaptics && hasProfile && AudioHapticsService.SupportsDevice(controller.Device);
            overviewAudioHapticsCard.Visibility = VisibleWhen(showHaptics);
            if (showHaptics)
            {
                var settings = Global.store.audioHapticsSettings[slot];
                overviewHapticsSource.Text = AudioHapticsControl.SourceDisplayName(settings);
                if (hapticsGainDrag != (controller, controller.SelectedProfile))
                    overviewHapticsGain.Value = settings.GainPercent;
                overviewHapticsMode.SelectedIndex = settings.Mode == AudioHapticsMode.Replace ? 1 : 0;
                overviewHapticsEditor.IsEnabled = !temporary;
                overviewHapticsGain.ToolTip = overviewHapticsMode.ToolTip = temporary
                    ? UiText.Get("Open the active profile in the editor to change these settings.")
                    : null;
            }

            bool showGyro = Layout.ShowGyro && hasProfile && SupportsQuickGyro(controller.Device);
            overviewGyroCard.Visibility = VisibleWhen(showGyro);
            if (showGyro) ShowGyroSettings(slot, temporary);

            DS4Device inputDevice = hasController ? controller.Device : null;
            if (!ReferenceEquals(readingsDevice, inputDevice) || slot != readingsSlot)
            {
                readingsDevice = inputDevice;
                readingsSlot = slot;
                overviewInput.UseDevice(slot, inputDevice);
                ShowReadingsStatus(MappingLiveInputStatus.Waiting);
            }
            overviewReadingsCard.Visibility = VisibleWhen(Layout.ShowControllerReadings && hasController);
            UpdateReadingsTimer();
        }
        finally { refreshingQuickSettings = false; }
        ArrangeOverviewCards();
    }

    private static Visibility VisibleWhen(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

    private static bool SupportsQuickGyro(DS4Device device) =>
        device.DeviceType != InputDeviceType.DS3 &&
        (device.DeviceType != InputDeviceType.DS4 || (device.FeatureSet & VidPidFeatureSet.NoGyroCalib) == 0);

    private void OverviewProfilePicker_Opened(object sender, EventArgs e)
    {
        profilePickerController = QuickController;
        profilePickerInitialProfile = profilePickerController?.SelectedProfile;
        profilePickerChoice = null;
    }

    private void OverviewProfilePicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (overviewProfilePicker?.IsDropDownOpen == true && !refreshingQuickSettings &&
            ReferenceEquals(profilePickerController, QuickController))
            profilePickerChoice = overviewProfilePicker.SelectedItem as ProfileEntity;
    }

    private void OverviewProfilePicker_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
            profilePickerChoice = null;
        else if (!overviewProfilePicker.IsDropDownOpen && e.Key is Key.Up or Key.Down or Key.Home or Key.End)
            overviewProfilePicker.IsDropDownOpen = true;
    }

    private void OverviewProfilePicker_Closed(object sender, EventArgs e)
    {
        var controller = profilePickerController;
        var selected = profilePickerChoice;
        string initialProfile = profilePickerInitialProfile;
        profilePickerController = null;
        profilePickerInitialProfile = null;
        profilePickerChoice = null;
        if (controller != null && selected != null &&
            ReferenceEquals(controller, QuickController) && controller.SelectedProfile == initialProfile && IsVisible)
        {
            int index = controller.ProfileListCol.IndexOf(selected);
            if (index >= 0 && index != controller.SelectedIndex)
                ProfileSelectionRequested?.Invoke(this, index);
        }
        overviewProfilePicker.GetBindingExpression(ComboBox.SelectedIndexProperty)?.UpdateTarget();
    }

    private void OpenQuickEditor_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tag } && int.TryParse(tag, out int section) && HasQuickProfile)
            ProfileSectionRequested?.Invoke(this, section);
    }

    private void OverviewHapticsGain_DragStarted(object sender, DragStartedEventArgs e)
    {
        if (QuickController is { } controller)
            hapticsGainDrag = (controller, controller.SelectedProfile);
    }

    private void OverviewHapticsGain_DragCompleted(object sender, DragCompletedEventArgs e)
    {
        var drag = hapticsGainDrag;
        hapticsGainDrag = null;
        if (!e.Canceled && overviewHapticsGain.IsVisible && overviewHapticsGain.IsEnabled &&
            QuickController is { } controller && drag == (controller, controller.SelectedProfile))
            CommitHapticsGain(overviewHapticsGain.Value);
        else
            RefreshQuickSettings();
    }

    private void OverviewHapticsGain_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (overviewHapticsGain?.IsVisible == true && overviewHapticsGain.IsEnabled && hapticsGainDrag == null)
            CommitHapticsGain(e.NewValue);
    }

    private void CommitHapticsGain(double gain) =>
        UpdateQuickProfile(slot => Global.store.audioHapticsSettings[slot].GainPercent = (int)Math.Round(gain));

    private void OverviewHapticsMode_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (overviewAudioHapticsCard?.IsVisible != true || overviewHapticsMode.SelectedIndex < 0) return;
        UpdateQuickProfile(slot => Global.store.audioHapticsSettings[slot].Mode =
            overviewHapticsMode.SelectedIndex == 1 ? AudioHapticsMode.Replace : AudioHapticsMode.Mix);
    }

    private void ShowGyroSettings(int slot, bool temporary)
    {
        GyroOutMode mode = Global.GyroOutputMode[slot];
        if (overviewGyroMode.Items.Cast<ComboBoxItem>().Any(item => Equals(item.Tag, mode)))
            overviewGyroMode.SelectedValue = mode;
        else
            overviewGyroMode.SelectedIndex = 0;
        overviewGyroProfileControls.IsEnabled = !temporary;
        overviewGyroMode.ToolTip = overviewGyroSensitivity.ToolTip = temporary
            ? UiText.Get("Open the active profile in the editor to change these settings.")
            : null;
        var (triggers, all, activates) = mode switch
        {
            GyroOutMode.Mouse => (Global.SATriggers[slot], Global.SATriggerCond[slot], Global.GyroTriggerTurns[slot]),
            GyroOutMode.MouseJoystick => (Global.SAMousestickTriggers[slot], Global.SAMouseStickTriggerCond[slot], Global.GyroMouseStickTriggerTurns[slot]),
            GyroOutMode.Controls => (Global.GyroControlsInf[slot].triggers, Global.GyroControlsInf[slot].triggerCond, Global.GyroControlsInf[slot].triggerTurns),
            GyroOutMode.DirectionalSwipe => (Global.GyroSwipeInf[slot].triggers, Global.GyroSwipeInf[slot].triggerCond, Global.GyroSwipeInf[slot].triggerTurns),
            _ => (null, false, true)
        };
        overviewGyroActivation.Visibility = VisibleWhen(triggers != null);
        if (triggers != null)
        {
            string conditions = string.Join(all ? " + " : " / ", triggers.Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(token => int.TryParse(token, out int id)
                    ? ProfileSettingsViewModel.DescribeGyroTrigger(id)
                    : UiText.Get("Unsupported trigger")));
            if (conditions.Length == 0) conditions = UiText.Get("None");
            overviewGyroActivation.Text = UiText.Format("Activation: {0}",
                activates ? conditions : UiText.Format("Off while {0}", conditions));
        }

        bool mouse = mode == GyroOutMode.Mouse;
        overviewGyroEditor.Visibility = VisibleWhen(mouse || mode == GyroOutMode.MouseJoystick);
        if (overviewGyroEditor.Visibility == Visibility.Visible)
        {
            overviewGyroSensitivityLabel.Text = UiText.Get(mouse ? "Mouse sensitivity" : "Gyro stick max zone");
            overviewGyroSensitivity.Minimum = mouse ? 0 : 1;
            overviewGyroSensitivity.Maximum = mouse ? 500 : int.MaxValue;
            overviewGyroSensitivity.Increment = mouse ? 10 : 1;
            overviewGyroSensitivity.Value = mouse ? Global.GyroSensitivity[slot] : Global.GyroMouseStickInf[slot].maxZone;
        }
    }

    private void OverviewGyroMode_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (refreshingQuickSettings || overviewGyroMode?.IsVisible != true ||
            !overviewGyroMode.IsEnabled || overviewGyroMode.SelectedValue is not GyroOutMode mode) return;
        UpdateQuickProfile(slot =>
        {
            // Match the profile editor's mode transition and clear the previous gyro state.
            App.rootHub?.touchPad[slot]?.Reset();
            Global.GyroOutputMode[slot] = mode;
            Global.CacheProfileCustomsFlags(slot);
        });
        RefreshQuickSettings();
    }

    private void OverviewGyroSensitivity_Changed(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (overviewGyroEditor?.IsVisible != true || e.NewValue is not int value) return;
        UpdateQuickProfile(slot =>
        {
            if (Global.GyroOutputMode[slot] == GyroOutMode.Mouse)
                Global.GyroSensitivity[slot] = value;
            else if (Global.GyroOutputMode[slot] == GyroOutMode.MouseJoystick)
                Global.GyroMouseStickInf[slot].maxZone = value;
        });
    }

    private void UpdateQuickProfile(Action<int> update)
    {
        if (refreshingQuickSettings || !IsLoaded || !HasQuickProfile || QuickController is not { } controller) return;
        int slot = controller.DevIndex;
        string profile = controller.SelectedProfile;
        Mapping.ExecuteSerializedProfileMutation(slot, () =>
        {
            if (Global.useTempProfile[slot] || Global.ProfilePath[slot] != profile) return;
            update(slot);
            // Save the committed value while the active profile still owns the slot.
            QuickProfileSettingsChanged?.Invoke(this, new ProfileFeatureSettingsChangedEventArgs(slot));
        });
    }

    private void UpdateReadingsTimer()
    {
        if (overviewReadingsTimer == null) return;
        if (IsLoaded && overviewReadingsCard.IsVisible && readingsDevice != null)
        {
            if (!overviewReadingsTimer.IsEnabled)
            {
                overviewInput.Reset();
                ReadOverviewInputs();
                overviewReadingsTimer.Start();
            }
        }
        else
        {
            overviewReadingsTimer.Stop();
        }
    }

    private void ReadOverviewInputs()
    {
        var status = overviewInput.Read(Environment.TickCount64);
        ShowReadingsStatus(status);
        if (status != MappingLiveInputStatus.Live) return;

        var state = overviewInput.Raw;
        SetStickDot(overviewLeftStick, state.LX, state.LY);
        SetStickDot(overviewRightStick, state.RX, state.RY);
        overviewLeftTrigger.Value = state.L2;
        overviewRightTrigger.Value = state.R2;
    }

    private void ShowReadingsStatus(MappingLiveInputStatus status)
    {
        bool live = status == MappingLiveInputStatus.Live;
        overviewReadingsValues.Visibility = VisibleWhen(live);
        overviewReadingsStatus.Visibility = VisibleWhen(!live);
        if (!live)
            overviewReadingsStatus.Text = UiText.Get(status == MappingLiveInputStatus.Waiting
                ? "Waiting for controller input…" : "Live input is unavailable");
    }

    private static void SetStickDot(Ellipse dot, byte x, byte y)
    {
        var canvas = (Canvas)dot.Parent;
        Canvas.SetLeft(dot, x / 255.0 * (canvas.Width - dot.Width));
        Canvas.SetTop(dot, y / 255.0 * (canvas.Height - dot.Height));
    }
}
