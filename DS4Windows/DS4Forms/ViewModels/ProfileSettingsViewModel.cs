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
using System.Collections.ObjectModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using DS4Windows;
using DS4Windows.StickModifiers;
using DS4WinWPF.DS4Forms.ViewModels.Util;
using DS4Windows.InputDevices;
using DS4Windows.Switch2;
using Switch2CemuhookYawPolicy =
    DS4Windows.Switch2.Switch2CemuhookYawSensitivity;

namespace DS4WinWPF.DS4Forms.ViewModels
{
    public class ProfileSettingsViewModel
    {
        private volatile bool editorRetired;
        private bool discoveryStarted;
        private readonly string discoveryControllerPath;
        private readonly int? discoveryVendorId, discoveryProductId;
        // Background discovery may finish after Cancel, Save or controller
        // replacement. It must never publish into a retired editing session.
        internal void RetireEditor() => editorRetired = true;
        private static readonly IReadOnlyList<FlickCalibrationTriggerChoice> flickCalibrationTriggerChoices =
            Array.AsReadOnly(new[]
            {
                new FlickCalibrationTriggerChoice(DS4Controls.None, global::DS4Windows.UiText.Get("Not assigned")),
            }.Concat(SpecialActionTriggerCatalog.Entries
                // Deliberate button/touch presses keep the test independent of
                // the stick and gyro movement that the user is calibrating.
                .Where(entry => entry.Group != "Stick directions" && entry.Group != "Swipe and tilt")
                .Select(entry => new FlickCalibrationTriggerChoice(entry.Control, entry.Label)))
                .ToArray());

        public IReadOnlyList<FlickCalibrationTriggerChoice> FlickCalibrationTriggerChoices =>
            flickCalibrationTriggerChoices;

        private static readonly List<string> gyroTriggerItems = new()
        {
            "Cross", "Circle", "Square", "Triangle",
            "L1", "L2", "R1", "R2",
            "Up", "Down", "Left", "Right",
            "L3", "R3", "Finger on Touchpad", "2 Fingers on Touchpad",
            "Options", "Share", "PS", "Touchpad Click",
            "Mute", "Side L", "Side R",
            // START Extra buttons for DualSense Edge controller
            "Function Left", "Function Right", "Bottom Left Paddle", "Bottom Right Paddle",
            // END Extra buttons for DualSense Edge controller
            // Append-only: profiles persist the numeric trigger indices.
            "Switch 2 Joy-Con Left IR Sensor",
            "Switch 2 Joy-Con Right IR Sensor",
            "Always On",
            "Switch 2 C / Chat",
            "Switch 2 Joy-Con Left SL",
            "Switch 2 Joy-Con Left SR",
            "Switch 2 Joy-Con Right SL",
            "Switch 2 Joy-Con Right SR",
        };

        private static readonly (Switch2JoyConProfileButton Button,
            string Label)[] switch2IrGyroButtonChoices =
        {
            (Switch2JoyConProfileButton.FaceWest, "X / West"),
            (Switch2JoyConProfileButton.FaceNorth, "Y / North"),
            (Switch2JoyConProfileButton.FaceSouth, "A / South"),
            (Switch2JoyConProfileButton.FaceEast, "B / East"),
            (Switch2JoyConProfileButton.Back, "Minus / Back"),
            (Switch2JoyConProfileButton.Start, "Plus / Start"),
            (Switch2JoyConProfileButton.Guide, "Home"),
            (Switch2JoyConProfileButton.Capture, "Capture"),
            (Switch2JoyConProfileButton.LeftStick, "Left Stick"),
            (Switch2JoyConProfileButton.RightStick, "Right Stick"),
            (Switch2JoyConProfileButton.LeftShoulder, "L"),
            (Switch2JoyConProfileButton.RightShoulder, "R"),
            (Switch2JoyConProfileButton.LeftTrigger, "ZL"),
            (Switch2JoyConProfileButton.RightTrigger, "ZR"),
            (Switch2JoyConProfileButton.DpadDown, "Down"),
            (Switch2JoyConProfileButton.DpadUp, "Up"),
            (Switch2JoyConProfileButton.DpadRight, "Right"),
            (Switch2JoyConProfileButton.DpadLeft, "Left"),
            (Switch2JoyConProfileButton.C, "C / Chat"),
            (Switch2JoyConProfileButton.LeftPaddle1, "GL 1"),
            (Switch2JoyConProfileButton.LeftPaddle2, "GL 2"),
            (Switch2JoyConProfileButton.RightPaddle1, "GR 1"),
            (Switch2JoyConProfileButton.RightPaddle2, "GR 2"),
            (Switch2JoyConProfileButton.LeftRailSL, "Left SL (rail)"),
            (Switch2JoyConProfileButton.LeftRailSR, "Left SR (rail)"),
            (Switch2JoyConProfileButton.RightRailSL, "Right SL (rail)"),
            (Switch2JoyConProfileButton.RightRailSR, "Right SR (rail)"),
        };

        private static readonly (Switch2JoyConProfileButton Button,
            string Label)[] switch2ModeShiftButtonChoices =
            switch2IrGyroButtonChoices.Concat(new[]
            {
                (Switch2JoyConProfileButton.LeftIrSensor,
                    "Left IR sensor"),
                (Switch2JoyConProfileButton.RightIrSensor,
                    "Right IR sensor"),
            }).ToArray();

        private int device;
        public int Device { get => device; }

        private int funcDevNum;
        public int FuncDevNum { get => funcDevNum; }

        private readonly ControllerUiCapabilities controllerUiCapabilities;

        public string PhysicalControllerName =>
            controllerUiCapabilities.ControllerName;

        public bool ShowControllerAudioSettings =>
            controllerUiCapabilities.ShowControllerAudioSettings;

        public bool CanConfigureBluetoothPolling =>
            controllerUiCapabilities.CanConfigureBluetoothPolling;

        public string BluetoothPollingDescription =>
            controllerUiCapabilities.BluetoothPollingDescription;

        public bool ShowUsbPollingDetails =>
            controllerUiCapabilities.ConnectionType == ConnectionType.USB;

        private string usbPollingDescription = global::DS4Windows.UiText.Get("USB endpoint intervals: not available.");
        public string UsbPollingDescription => usbPollingDescription;
        public event EventHandler UsbPollingDescriptionChanged;

        private async System.Threading.Tasks.Task RefreshUsbPollingAsync(
            string path, int? vendorId, int? productId)
        {
            if (editorRetired || !ShowUsbPollingDetails || string.IsNullOrEmpty(path) ||
                vendorId == null || productId == null) return;
            usbPollingDescription = global::DS4Windows.UiText.Get("Reading advertised USB endpoint intervals...");
            var timings = await System.Threading.Tasks.Task.Run(() =>
                UsbEndpointTimingProbe.Detect(path, vendorId.Value,
                    productId.Value)).ConfigureAwait(false);
            string details = timings.Count == 0 ?
                "USB endpoint intervals: unknown. Windows did not provide an unambiguous HID descriptor; no rate has been assumed." :
                "Advertised USB intervals: " + string.Join("; ", timings.Select(t =>
                    $"{((t.Address & 0x80) != 0 ? "input" : "output")} {1000 / t.Interval.TotalMilliseconds:0.##} Hz ({t.Interval.TotalMilliseconds:0.###} ms)")) +
                ". Input and output are independent; actual delivery timing may vary.";
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher == null || dispatcher.HasShutdownStarted) return;
            await dispatcher.InvokeAsync(() =>
            {
                if (editorRetired) return;
                usbPollingDescription = details;
                UsbPollingDescriptionChanged?.Invoke(this, EventArgs.Empty);
            });
        }

        public bool ShowDualSenseHardwareControls =>
            controllerUiCapabilities.ShowDualSenseHardwareControls;

        public bool ShowPlayStationControllerSettings =>
            controllerUiCapabilities.ShowPlayStationControllerSettings;

        // Profiles are universal. Keep Nintendo settings editable regardless
        // of the controller currently supplying the live preview; each input
        // backend applies only the features it can actually support.
        public bool ShowSwitch2Controls => true;

        public bool ShowSwitch2StandaloneJoyConControls => true;
        public bool ShowSwitch2JoyConControls => true;
        public bool ShowSwitch2UsbHeadsetHelp => true;

        public bool SupportsAdaptiveTriggers =>
            controllerUiCapabilities.SupportsAdaptiveTriggers;

        public bool ShowUsbDualSenseSpeakerSelector =>
            controllerUiCapabilities.ShowUsbDualSenseSpeakerSelector;

        public bool ShowLegacyMicrophoneRouting =>
            controllerUiCapabilities.ShowLegacyMicrophoneRouting;

        public string ControllerAudioHeader =>
            controllerUiCapabilities.AudioHeader;

        public string ControllerAudioDescription =>
            controllerUiCapabilities.AudioDescription;

        public string ControllerMicrophoneToggleLabel =>
            controllerUiCapabilities.MicrophoneToggleLabel;

        public string ControllerMicrophoneDescription =>
            controllerUiCapabilities.MicrophoneDescription;

        private ControllerMicrophoneUiState ControllerMicrophoneUiState =>
            controllerUiCapabilities.GetMicrophoneUiState(TempConType,
                activeStreamSupportsMicrophone: true,
                requireActiveStream: false);

        public bool CanChangeControllerMicrophoneInput =>
            ControllerMicrophoneUiState.CanChange(
                DualSenseEnableMicrophonePassthrough);

        public bool ControllerMicrophoneLevelControlsEnabled =>
            ControllerMicrophoneUiState.CanAdjustLevel(
                DualSenseEnableMicrophonePassthrough);

        public string ControllerMicrophoneAvailabilityText =>
            ControllerMicrophoneUiState.Message;

        public bool ShowControllerMicrophoneAvailabilityMessage =>
            ControllerMicrophoneUiState.ShowMessage;

        public event EventHandler CanChangeControllerMicrophoneInputChanged;
        public event EventHandler ControllerMicrophoneLevelControlsEnabledChanged;
        public event EventHandler ControllerMicrophoneAvailabilityTextChanged;
        public event EventHandler ShowControllerMicrophoneAvailabilityMessageChanged;

        private ImageBrush lightbarImgBrush = new ImageBrush();
        private SolidColorBrush lightbarColBrush = new SolidColorBrush();

        public int PlayerIndicatorsIndex
        {
            get => (int)ProfileIndicatorSettings.Normalize(Global.LightbarSettingsInfo[device].PlayerIndicators);
            set => Global.LightbarSettingsInfo[device].PlayerIndicators =
                ProfileIndicatorSettings.Normalize((ProfilePlayerIndicators)value);
        }

        public int MicrophoneIndicatorIndex
        {
            get => (int)ProfileIndicatorSettings.Normalize(Global.LightbarSettingsInfo[device].MicrophoneIndicator);
            set => Global.LightbarSettingsInfo[device].MicrophoneIndicator =
                ProfileIndicatorSettings.Normalize((ProfileMicrophoneIndicator)value);
        }

        public int LightbarModeIndex
        {
            get
            {
                int index = 0;
                switch(Global.LightbarSettingsInfo[device].Mode)
                {
                    case LightbarMode.DS4Win:
                        index = 0; break;
                    case LightbarMode.Passthru:
                        index = 1; break;
                    default: break;
                }

                return index;
            }
            set
            {
                LightbarMode temp = LightbarMode.DS4Win;
                switch(value)
                {
                    case 0:
                        temp = LightbarMode.DS4Win; break;
                    case 1:
                        temp = LightbarMode.Passthru; break;
                    default: break;
                }

                Global.LightbarSettingsInfo[device].Mode = temp;
                LightbarModeIndexChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler LightbarModeIndexChanged;

        public System.Windows.Media.Brush LightbarBrush
        {
            get
            {
                System.Windows.Media.Brush tempBrush;
                ref DS4Color color = ref Global.LightbarSettingsInfo[device].ds4winSettings.m_Led;
                if (!RainbowExists)
                {
                    lightbarColBrush.Color = new System.Windows.Media.Color()
                    {
                        A = 255,
                        R = color.red,
                        G = color.green,
                        B = color.blue
                    };
                    tempBrush = lightbarColBrush as System.Windows.Media.Brush;
                }
                else
                {
                    tempBrush = lightbarImgBrush as System.Windows.Media.Brush;
                }

                return tempBrush;
            }
        }
        public event EventHandler LightbarBrushChanged;

        public System.Windows.Media.Color MainColor
        {
            get
            {
                ref DS4Color color = ref Global.LightbarSettingsInfo[device].ds4winSettings.m_Led; //ref Global.MainColor[device];
                return new System.Windows.Media.Color()
                {
                    A = 255,
                    R = color.red,
                    G = color.green,
                    B = color.blue
                };
            }
        }
        public event EventHandler MainColorChanged;
        internal event EventHandler MainColorEdited;

        public string MainColorString
        {
            get
            {
                ref DS4Color color = ref Global.LightbarSettingsInfo[device].ds4winSettings.m_Led; //ref Global.MainColor[device];
                return $"#FF{color.red.ToString("X2")}{color.green.ToString("X2")}{color.blue.ToString("X2")}";
                /*return new System.Windows.Media.Color()
                {
                    A = 255,
                    R = color.red,
                    G = color.green,
                    B = color.blue
                }.ToString();
                */
            }
        }
        public event EventHandler MainColorStringChanged;

        public int MainColorR
        {
            get => Global.LightbarSettingsInfo[device].ds4winSettings.m_Led.red;
            set
            {
                SetMainColorChannel(ref Global.LightbarSettingsInfo[device].ds4winSettings.m_Led.red,
                    (byte)value, MainColorRChanged);
            }
        }
        public event EventHandler MainColorRChanged;

        public string MainColorRString
        {
            get => $"#{ Global.LightbarSettingsInfo[device].ds4winSettings.m_Led.red.ToString("X2")}FF0000";
        }
        public event EventHandler MainColorRStringChanged;

        public int MainColorG
        {
            get => Global.LightbarSettingsInfo[device].ds4winSettings.m_Led.green;
            set
            {
                SetMainColorChannel(ref Global.LightbarSettingsInfo[device].ds4winSettings.m_Led.green,
                    (byte)value, MainColorGChanged);
            }
        }
        public event EventHandler MainColorGChanged;

        public string MainColorGString
        {
            get => $"#{ Global.LightbarSettingsInfo[device].ds4winSettings.m_Led.green.ToString("X2")}00FF00";
        }
        public event EventHandler MainColorGStringChanged;

        public int MainColorB
        {
            get => Global.LightbarSettingsInfo[device].ds4winSettings.m_Led.blue;
            set
            {
                SetMainColorChannel(ref Global.LightbarSettingsInfo[device].ds4winSettings.m_Led.blue,
                    (byte)value, MainColorBChanged);
            }
        }
        public event EventHandler MainColorBChanged;

        public string MainColorBString
        {
            get => $"#{ Global.LightbarSettingsInfo[device].ds4winSettings.m_Led.blue.ToString("X2")}0000FF";
        }
        public event EventHandler MainColorBStringChanged;

        private void SetMainColorChannel(ref byte channel, byte value, EventHandler changed)
        {
            if (channel == value) return;
            channel = value;
            changed?.Invoke(this, EventArgs.Empty);
            MainColorEdited?.Invoke(this, EventArgs.Empty);
        }

        public string LowColor
        {
            get
            {
                ref DS4Color color = ref Global.LightbarSettingsInfo[device].ds4winSettings.m_LowLed; //ref Global.LowColor[device];
                return $"#FF{color.red.ToString("X2")}{color.green.ToString("X2")}{color.blue.ToString("X2")}";
            }
        }
        public event EventHandler LowColorChanged;

        public int LowColorR
        {
            get => Global.LightbarSettingsInfo[device].ds4winSettings.m_LowLed.red;
            set
            {
                Global.LightbarSettingsInfo[device].ds4winSettings.m_LowLed.red = (byte)value;
                LowColorRChanged?.Invoke(this, EventArgs.Empty);
                LowColorRStringChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler LowColorRChanged;

        public string LowColorRString
        {
            get => $"#{ Global.LightbarSettingsInfo[device].ds4winSettings.m_LowLed.red.ToString("X2")}FF0000";
        }
        public event EventHandler LowColorRStringChanged;

        public int LowColorG
        {
            get => Global.LightbarSettingsInfo[device].ds4winSettings.m_LowLed.green;
            set
            {
                Global.LightbarSettingsInfo[device].ds4winSettings.m_LowLed.green = (byte)value;
                LowColorGChanged?.Invoke(this, EventArgs.Empty);
                LowColorGStringChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler LowColorGChanged;

        public string LowColorGString
        {
            get => $"#{ Global.LightbarSettingsInfo[device].ds4winSettings.m_LowLed.green.ToString("X2")}00FF00";
        }
        public event EventHandler LowColorGStringChanged;

        public int LowColorB
        {
            get => Global.LightbarSettingsInfo[device].ds4winSettings.m_LowLed.blue;
            set
            {
                Global.LightbarSettingsInfo[device].ds4winSettings.m_LowLed.blue = (byte)value;
                LowColorBChanged?.Invoke(this, EventArgs.Empty);
                LowColorBStringChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler LowColorBChanged;

        public string LowColorBString
        {
            get => $"#{ Global.LightbarSettingsInfo[device].ds4winSettings.m_LowLed.blue.ToString("X2")}0000FF";
        }
        public event EventHandler LowColorBStringChanged;

        public System.Windows.Media.Color LowColorMedia
        {
            get
            {
                ref DS4Color color = ref Global.LightbarSettingsInfo[device].ds4winSettings.m_LowLed;
                return new System.Windows.Media.Color()
                {
                    A = 255,
                    R = color.red,
                    B = color.blue,
                    G = color.green
                };
            }
        }

        public int FlashTypeIndex
        {
            get => Global.LightbarSettingsInfo[device].ds4winSettings.flashType; //Global.FlashType[device];
            set => Global.LightbarSettingsInfo[device].ds4winSettings.flashType = (byte)value;
        }

        public bool LightbarBatteryAlertEnabled
        {
            get => Global.LightbarSettingsInfo[device].ds4winSettings.BatteryAlertEnabled;
            set => Global.LightbarSettingsInfo[device].ds4winSettings.BatteryAlertEnabled = value;
        }

        public int FlashAt
        {
            get => Global.LightbarSettingsInfo[device].ds4winSettings.FlashThreshold;
            set => Global.LightbarSettingsInfo[device].ds4winSettings.FlashThreshold = value;
        }

        public string FlashColor
        {
            get
            {
                ref DS4Color color = ref Global.LightbarSettingsInfo[device].ds4winSettings.m_FlashLed;
                if (color.red == 0 && color.green == 0 && color.blue == 0)
                {
                    color = ref Global.LightbarSettingsInfo[device].ds4winSettings.m_Led;
                }

                return $"#FF{color.red.ToString("X2")}{color.green.ToString("X2")}{color.blue.ToString("X2")}";
            }
        }
        public event EventHandler FlashColorChanged;

        public System.Windows.Media.Color FlashColorMedia
        {
            get
            {
                ref DS4Color color = ref Global.LightbarSettingsInfo[device].ds4winSettings.m_FlashLed;
                if (color.red == 0 && color.green == 0 && color.blue == 0)
                {
                    color = ref Global.LightbarSettingsInfo[device].ds4winSettings.m_Led;
                }

                return new System.Windows.Media.Color()
                {
                    A = 255,
                    R = color.red,
                    B = color.blue,
                    G = color.green
                };
            }
        }

        public int ChargingType
        {
            get => Global.LightbarSettingsInfo[device].ds4winSettings.chargingType;
            set
            {
                Global.LightbarSettingsInfo[device].ds4winSettings.chargingType = value;
                ChargingColorVisibleChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public bool ColorBatteryPercent
        {
            get => Global.LightbarSettingsInfo[device].ds4winSettings.ledAsBattery;
            set
            {
                Global.LightbarSettingsInfo[device].ds4winSettings.ledAsBattery = value;
            }
        }

        public string ChargingColor
        {
            get
            {
                ref DS4Color color = ref Global.LightbarSettingsInfo[device].ds4winSettings.m_ChargingLed;
                return $"#FF{color.red.ToString("X2")}{color.green.ToString("X2")}{color.blue.ToString("X2")}";
            }
        }
        public event EventHandler ChargingColorChanged;

        public System.Windows.Media.Color ChargingColorMedia
        {
            get
            {
                ref DS4Color color = ref Global.LightbarSettingsInfo[device].ds4winSettings.m_ChargingLed;
                return new System.Windows.Media.Color()
                {
                    A = 255,
                    R = color.red,
                    B = color.blue,
                    G = color.green
                };
            }
        }

        public Visibility ChargingColorVisible
        {
            get => Global.LightbarSettingsInfo[device].ds4winSettings.chargingType == 3 ? Visibility.Visible : Visibility.Hidden;
        }
        public event EventHandler ChargingColorVisibleChanged;

        public double Rainbow
        {
            get => Global.LightbarSettingsInfo[device].ds4winSettings.rainbow;
            set
            {
                Global.LightbarSettingsInfo[device].ds4winSettings.rainbow = value;
                RainbowChanged?.Invoke(this, EventArgs.Empty);
                RainbowExistsChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler RainbowChanged;

        public bool RainbowExists
        {
            get => Global.LightbarSettingsInfo[device].ds4winSettings.rainbow != 0.0;
        }

        public event EventHandler RainbowExistsChanged;

        public double MaxSatRainbow
        {
            get => Global.LightbarSettingsInfo[device].ds4winSettings.maxRainbowSat * 100.0;
            set => Global.LightbarSettingsInfo[device].ds4winSettings.maxRainbowSat = value / 100.0;
        }

        public sbyte LeftStickDriftXAxis
        {
            get => Global.LeftStickDriftXAxis[device];
            set
            {
                Global.LeftStickDriftXAxis[device] = value;
                LeftStickDriftXAxisChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public event EventHandler LeftStickDriftXAxisChanged;

        public sbyte LeftStickDriftYAxis
        {
            get => Global.LeftStickDriftYAxis[device];
            set
            {
                Global.LeftStickDriftYAxis[device] = value;
                LeftStickDriftYAxisChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public event EventHandler LeftStickDriftYAxisChanged;

        public sbyte RightStickDriftXAxis
        {
            get => Global.RightStickDriftXAxis[device];
            set
            {
                Global.RightStickDriftXAxis[device] = value;
                RightStickDriftXAxisChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public event EventHandler RightStickDriftXAxisChanged;

        public sbyte RightStickDriftYAxis
        {
            get => Global.RightStickDriftYAxis[device];
            set
            {
                Global.RightStickDriftYAxis[device] = value;
                RightStickDriftYAxisChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public event EventHandler RightStickDriftYAxisChanged;

        private static readonly IReadOnlyList<ButtonPriorityChoice> buttonPriorityChoices =
            Array.AsReadOnly(ButtonPrioritySettings.SupportedControls
                .Select(control => new ButtonPriorityChoice(control,
                    SpecialActionTriggerCatalog.Entries.Single(entry => entry.Control == control).Label))
                .ToArray());

        public IReadOnlyList<ButtonPriorityChoice> ButtonPriorityChoices => buttonPriorityChoices;

        public bool ButtonPriorityEnabled
        {
            get => Global.GetButtonPriority(device).Enabled;
            set
            {
                if (editorRetired || value == ButtonPriorityEnabled) return;
                Global.SetButtonPriority(device, Global.GetButtonPriority(device) with { Enabled = value });
                ButtonPriorityEnabledChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public DS4Controls ButtonPriorityFirst
        {
            get => Global.GetButtonPriority(device).First;
            set => SetPriorityButton(value, first: true);
        }

        public DS4Controls ButtonPrioritySecond
        {
            get => Global.GetButtonPriority(device).Second;
            set => SetPriorityButton(value, first: false);
        }

        private void SetPriorityButton(DS4Controls value, bool first)
        {
            if (editorRetired || !ButtonPrioritySettings.IsSupported(value)) return;
            var current = Global.GetButtonPriority(device);
            if (value == (first ? current.First : current.Second)) return;

            // Choosing the other button swaps the pair in a single update.
            var next = first
                ? current with { First = value, Second = value == current.Second ? current.First : current.Second }
                : current with { Second = value, First = value == current.First ? current.Second : current.First };
            Global.SetButtonPriority(device, next);
            if (current.First != next.First) ButtonPriorityFirstChanged?.Invoke(this, EventArgs.Empty);
            if (current.Second != next.Second) ButtonPrioritySecondChanged?.Invoke(this, EventArgs.Empty);
        }

        public event EventHandler ButtonPriorityEnabledChanged;
        public event EventHandler ButtonPriorityFirstChanged;
        public event EventHandler ButtonPrioritySecondChanged;

        public int DebouncingMs
        {
            get => Global.DebouncingMs[device];
            set
            {
                Global.DebouncingMs[device] = value;
                DebouncingMsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public event EventHandler DebouncingMsChanged;

        public int Ds3MotionSmoothingMs
        {
            get => Global.Ds3MotionSmoothingMs[device];
            set
            {
                int clamped = Math.Clamp(value, 0, DS3PitchRollEstimator.MaxSmoothingMs);
                if (clamped == Ds3MotionSmoothingMs) return;
                Global.Ds3MotionSmoothingMs[device] = clamped;
                Ds3MotionSmoothingMsChanged?.Invoke(this, EventArgs.Empty);
                CanAdaptDs3SmoothingChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public event EventHandler Ds3MotionSmoothingMsChanged;
        public bool CanAdaptDs3Smoothing => Ds3MotionSmoothingMs > DS3PitchRollEstimator.FastWindowMs;
        public event EventHandler CanAdaptDs3SmoothingChanged;

        public bool Ds3AdaptiveSmoothing
        {
            get => Global.Ds3AdaptiveSmoothing[device];
            set => Global.Ds3AdaptiveSmoothing[device] = value;
        }

        public bool UseDs3PitchRollSim
        {
            get => Global.UseDs3PitchRollSim[device];
            set => Global.UseDs3PitchRollSim[device] = value;
        }

        public int LSVerticalAssist
        {
            get => Global.LSModInfo[device].VerticalAssist;
            set => Global.LSModInfo[device].VerticalAssist = value;
        }

        public int RSVerticalAssist
        {
            get => Global.RSModInfo[device].VerticalAssist;
            set => Global.RSModInfo[device].VerticalAssist = value;
        }

        public bool LSHighPrecisionCustomCurve
        {
            get => Global.LSModInfo[device].highPrecisionCustomCurve;
            set => Global.LSModInfo[device].highPrecisionCustomCurve = value;
        }

        public bool RSHighPrecisionCustomCurve
        {
            get => Global.RSModInfo[device].highPrecisionCustomCurve;
            set => Global.RSModInfo[device].highPrecisionCustomCurve = value;
        }

        public int RumbleLift
        {
            get => Global.RumbleResponse[device].Lift;
            set => Global.RumbleResponse[device] = Global.RumbleResponse[device] with { Lift = value };
        }

        public int RumbleMinimumMs
        {
            get => Global.RumbleResponse[device].MinimumMs;
            set => Global.RumbleResponse[device] = Global.RumbleResponse[device] with { MinimumMs = value };
        }

        public int RumbleFadeMs
        {
            get => Global.RumbleResponse[device].FadeMs;
            set => Global.RumbleResponse[device] = Global.RumbleResponse[device] with { FadeMs = value };
        }

        public int RumbleBoost
        {
            get => Global.RumbleBoost[device];
            set
            {
                if (Global.RumbleBoost[device] == value) return;
                Global.RumbleBoost[device] = (byte)value;
                RumbleBoostChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public event EventHandler RumbleBoostChanged;

        public int RumbleAutostopTime
        {
            // RumbleAutostopTime value is in milliseconds in XML config file, but GUI uses just seconds
            get => Global.getRumbleAutostopTime(device) / 1000;
            set => Global.setRumbleAutostopTime(device, value * 1000);
        }

        private bool heavyRumbleActive;
        public bool HeavyRumbleActive
        {
            get => heavyRumbleActive;
            set
            {
                heavyRumbleActive = value;
                HeavyRumbleActiveChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler HeavyRumbleActiveChanged;

        private bool lightRumbleActive;
        public bool LightRumbleActive
        {
            get => lightRumbleActive;
            set
            {
                lightRumbleActive = value;
                LightRumbleActiveChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler LightRumbleActiveChanged;

        public bool UseControllerReadout
        {
            get => Global.DS4Mapping;
            set => Global.DS4Mapping = value;
        }

        public int ButtonMouseSensitivity
        {
            get => Global.ButtonMouseInfos[device].buttonSensitivity;
            set
            {
                int temp = Global.ButtonMouseInfos[device].buttonSensitivity;
                if (temp == value) return;
                Global.ButtonMouseInfos[device].ButtonSensitivity = value;
                ButtonMouseSensitivityChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler ButtonMouseSensitivityChanged;

        public int ButtonMouseVerticalScale
        {
            get => Convert.ToInt32(Global.ButtonMouseInfos[device].buttonVerticalScale * 100.0);
            set
            {
                double temp = Global.ButtonMouseInfos[device].buttonVerticalScale;
                double attemptValue = value * 0.01;
                if (temp == attemptValue) return;
                Global.ButtonMouseInfos[device].buttonVerticalScale = attemptValue;
                ButtonMouseVerticalScaleChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler ButtonMouseVerticalScaleChanged;

        private double RawButtonMouseOffset
        {
            get => Global.ButtonMouseInfos[device].mouseVelocityOffset;
        }

        public double ButtonMouseOffset
        {
            get => Global.ButtonMouseInfos[device].mouseVelocityOffset * 100.0;
            set
            {
                double temp = Global.ButtonMouseInfos[device].mouseVelocityOffset * 100.0;
                if (temp == value) return;
                Global.ButtonMouseInfos[device].mouseVelocityOffset = value * 0.01;
                ButtonMouseOffsetChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler ButtonMouseOffsetChanged;

        private int outputMouseSpeed;
        public int OutputMouseSpeed
        {
            get => outputMouseSpeed;
            set
            {
                if (value == outputMouseSpeed) return;
                outputMouseSpeed = value;
                OutputMouseSpeedChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler OutputMouseSpeedChanged;

        private double mouseOffsetSpeed;
        public double MouseOffsetSpeed
        {
            get => mouseOffsetSpeed;
            set
            {
                if (mouseOffsetSpeed == value) return;
                mouseOffsetSpeed = value;
                MouseOffsetSpeedChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler MouseOffsetSpeedChanged;

        public bool MouseAcceleration
        {
            get => Global.ButtonMouseInfos[device].mouseAccel;
            set => Global.ButtonMouseInfos[device].mouseAccel = value;
        }

        public double AbsWidth
        {
            get => Global.ButtonAbsMouseInfos[device].width;
            set
            {
                ButtonAbsMouseInfo tempAbsInfo = Global.ButtonAbsMouseInfos[device];
                if (value == tempAbsInfo.width) return;

                tempAbsInfo.width = value;
            }
        }

        public double AbsHeight
        {
            get => Global.ButtonAbsMouseInfos[device].height;
            set
            {
                ButtonAbsMouseInfo tempAbsInfo = Global.ButtonAbsMouseInfos[device];
                if (value == tempAbsInfo.height) return;

                tempAbsInfo.height = value;
            }
        }

        public double AbsXCenter
        {
            get => Global.ButtonAbsMouseInfos[device].xcenter;
            set
            {
                ButtonAbsMouseInfo tempAbsInfo = Global.ButtonAbsMouseInfos[device];
                if (value == tempAbsInfo.xcenter) return;

                tempAbsInfo.xcenter = value;
            }
        }

        public double AbsYCenter
        {
            get => Global.ButtonAbsMouseInfos[device].ycenter;
            set
            {
                ButtonAbsMouseInfo tempAbsInfo = Global.ButtonAbsMouseInfos[device];
                if (value == tempAbsInfo.ycenter) return;

                tempAbsInfo.ycenter = value;
            }
        }

        public bool AbsSnapCenter
        {
            get => Global.ButtonAbsMouseInfos[device].snapToCenter;
            set
            {
                ButtonAbsMouseInfo tempAbsInfo = Global.ButtonAbsMouseInfos[device];
                if (value == tempAbsInfo.snapToCenter) return;

                tempAbsInfo.snapToCenter = value;
            }
        }

        public double AbsAntiRadius
        {
            get => Global.ButtonAbsMouseInfos[device].antiRadius;
            set
            {
                ButtonAbsMouseInfo tempAbsInfo = Global.ButtonAbsMouseInfos[device];
                if (tempAbsInfo.antiRadius == value) return;

                tempAbsInfo.antiRadius = value;
            }
        }

        public bool EnableTouchpadToggle
        {
            get => Global.EnableTouchToggle[device];
            set => Global.EnableTouchToggle[device] = value;
        }

        public bool EnableOutputDataToDS4
        {
            get => Global.EnableOutputDataToDS4[device];
            set
            {
                System.Threading.Volatile.Write(ref Global.EnableOutputDataToDS4[device], value);
                RefreshSwitch2DualSenseConversionPolicy();
                QueueXboxFeedbackPolicyRefresh();
            }
        }

        public bool GameBarControllerCompatibility
        {
            get => Global.GameBarControllerCompatibility[device];
            set => Global.GameBarControllerCompatibility[device] = value;
        }

        public bool DualSenseMuteButtonLightEnabled
        {
            get => Global.DualSenseMuteButtonLightEnabled[device];
            set => Global.DualSenseMuteButtonLightEnabled[device] = value;
        }

        public bool DualSenseMuteButtonMutesInputOutput
        {
            get => Global.DualSenseMuteButtonMutesInputOutput[device];
            set
            {
                bool changed = false;
                bool profileSwitchChanged = false;
                void Mutate()
                {
                    if (Global.DualSenseMuteButtonMutesInputOutput[device] !=
                        value)
                    {
                        Global.DualSenseMuteButtonMutesInputOutput[device] =
                            value;
                        changed = true;
                    }

                    if (value &&
                        Global.DualSenseMuteButtonSwitchesProfiles[device])
                    {
                        Global.DualSenseMuteButtonSwitchesProfiles[device] =
                            false;
                        profileSwitchChanged = true;
                    }

                    if (changed || profileSwitchChanged)
                    {
                        Global.AdvanceDualSenseMuteButtonModeEpoch(device);
                    }
                }

                if (device >= 0 &&
                    device < Global.MAX_DS4_CONTROLLER_COUNT)
                {
                    Mapping.ExecuteSerializedProfileMutation(device, Mutate);
                }
                else
                {
                    // The offline/new-profile editor uses the extra backing
                    // store slot, which has no runtime mutation worker.
                    Mutate();
                }

                if (!changed && !profileSwitchChanged)
                {
                    return;
                }

                if (profileSwitchChanged)
                {
                    DualSenseMuteButtonSwitchesProfilesChanged?.Invoke(this,
                        EventArgs.Empty);
                }

                if (changed)
                {
                    DualSenseMuteButtonMutesInputOutputChanged?.Invoke(this,
                        EventArgs.Empty);
                }
            }
        }

        public event EventHandler DualSenseMuteButtonMutesInputOutputChanged;

        public bool DualSenseMuteButtonMutesMicrophone
        {
            get => Global.DualSenseMuteButtonMutesMicrophone[device];
            set => Global.DualSenseMuteButtonMutesMicrophone[device] = value;
        }

        public bool DualSenseMuteButtonMutesSpeaker
        {
            get => Global.DualSenseMuteButtonMutesSpeaker[device];
            set => Global.DualSenseMuteButtonMutesSpeaker[device] = value;
        }

        public bool DualSenseMuteButtonSwitchesProfiles
        {
            get => Global.DualSenseMuteButtonSwitchesProfiles[device];
            set
            {
                bool changed = false;
                void Mutate()
                {
                    bool normalized = value &&
                        !Global.DualSenseMuteButtonMutesInputOutput[device];
                    if (Global.DualSenseMuteButtonSwitchesProfiles[device] ==
                        normalized)
                    {
                        return;
                    }

                    Global.DualSenseMuteButtonSwitchesProfiles[device] =
                        normalized;
                    changed = true;
                    Global.AdvanceDualSenseMuteButtonModeEpoch(device);
                }

                if (device >= 0 &&
                    device < Global.MAX_DS4_CONTROLLER_COUNT)
                {
                    Mapping.ExecuteSerializedProfileMutation(device, Mutate);
                }
                else
                {
                    Mutate();
                }

                if (!changed)
                {
                    return;
                }

                DualSenseMuteButtonSwitchesProfilesChanged?.Invoke(this,
                    EventArgs.Empty);
            }
        }

        public event EventHandler DualSenseMuteButtonSwitchesProfilesChanged;

        public string DualSenseMuteOnProfileName
        {
            get => Global.DualSenseMuteOnProfileName[device];
            set => Global.DualSenseMuteOnProfileName[device] = value ?? string.Empty;
        }

        public string DualSenseMuteOffProfileName
        {
            get => Global.DualSenseMuteOffProfileName[device];
            set => Global.DualSenseMuteOffProfileName[device] = value ?? string.Empty;
        }

        public List<string> OptionalProfileChoices
        {
            get => GetProfileChoices(true);
        }

        private static List<string> GetProfileChoices(bool includeEmpty)
        {
            List<string> choices = new List<string>();
            if (includeEmpty)
            {
                choices.Add(string.Empty);
            }

            string profilesDir = Path.Combine(Global.appdatapath, "Profiles");
            if (Directory.Exists(profilesDir))
            {
                foreach (string file in Directory.GetFiles(profilesDir, "*.xml"))
                {
                    choices.Add(Path.GetFileNameWithoutExtension(file));
                }
            }

            choices.Sort(StringComparer.CurrentCultureIgnoreCase);
            return choices;
        }

        public bool LaunchProgramExists
        {
            get => !string.IsNullOrEmpty(Global.LaunchProgram[device]);
            set
            {
                if (!value) ResetLauchProgram();
            }
        }
        public event EventHandler LaunchProgramExistsChanged;

        public string LaunchProgram
        {
            get => Global.LaunchProgram[device];
        }
        public event EventHandler LaunchProgramChanged;

        public string LaunchProgramName
        {
            get
            {
                string temp = Global.LaunchProgram[device];
                if (!string.IsNullOrEmpty(temp))
                {
                    temp = Path.GetFileNameWithoutExtension(temp);
                }
                else
                {
                    temp = "Browse";
                }

                return temp;
            }
        }
        public event EventHandler LaunchProgramNameChanged;

        public ImageSource LaunchProgramIcon
        {
            get
            {
                ImageSource exeicon = null;
                string path = Global.LaunchProgram[device];
                if (File.Exists(path) && Path.GetExtension(path).ToLower() == ".exe")
                {
                    using (Icon ico = Icon.ExtractAssociatedIcon(path))
                    {
                        exeicon = Imaging.CreateBitmapSourceFromHIcon(ico.Handle, Int32Rect.Empty,
                            BitmapSizeOptions.FromEmptyOptions());
                        exeicon.Freeze();
                    }
                }

                return exeicon;
            }
        }
        public event EventHandler LaunchProgramIconChanged;

        public bool DInputOnly
        {
            get => Global.DinputOnly[device];
            set
            {
                bool temp = Global.DinputOnly[device];
                if (temp == value) return;

                Global.DinputOnly[device] = value;
                DInputOnlyChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public EventHandler DInputOnlyChanged;

        public bool VirtualTriggerButtons
        {
            get => Global.OutputVirtualTriggerButton[device];
            set
            {
                bool temp = Global.OutputVirtualTriggerButton[device];
                if (temp == value) return;

                Global.OutputVirtualTriggerButton[device] = value;
                VirtualTriggerButtonsChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler VirtualTriggerButtonsChanged;

        private List<EnumChoiceSelection<DS4TriggerOutputMode>> outputDS4TriggerModeOptions =
            new List<EnumChoiceSelection<DS4TriggerOutputMode>>
            {
                new EnumChoiceSelection<DS4TriggerOutputMode>(Translations.Strings.DS4OutputTriggersDefault, DS4TriggerOutputMode.Default),
                new EnumChoiceSelection<DS4TriggerOutputMode>(Translations.Strings.Analog, DS4TriggerOutputMode.Analog),
                new EnumChoiceSelection<DS4TriggerOutputMode>(Translations.Strings.Buttons, DS4TriggerOutputMode.Buttons),
            };

        public List<EnumChoiceSelection<DS4TriggerOutputMode>> OutputDS4TriggerModeOptions => outputDS4TriggerModeOptions;

        public DS4TriggerOutputMode OutputDS4TriggerMode
        {
            get => Global.OutputDS4TriggerMode[device];
            set
            {
                DS4TriggerOutputMode temp = Global.OutputDS4TriggerMode[device];
                if (temp == value) return;

                Global.OutputDS4TriggerMode[device] = value;
                OutputDS4TriggerModeChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler OutputDS4TriggerModeChanged;

        public bool UsesGlobalBluetoothIdleShutdown => Global.DeviceOptions.BluetoothIdleShutdown.UseGlobal;

        public bool IdleDisconnectExists
        {
            get => Global.IdleDisconnectTimeout[device] != 0;
            set
            {
                // If enabling Idle Disconnect, set default time.
                // Otherwise, set time to 0 to mean disabled
                Global.IdleDisconnectTimeout[device] = value ?
                    BackingStore.DEFAULT_ENABLE_IDLE_DISCONN_MINS * 60 : 0;

                IdleDisconnectChanged?.Invoke(this, EventArgs.Empty);
                IdleDisconnectExistsChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler IdleDisconnectExistsChanged;

        public int IdleDisconnect
        {
            get => Global.IdleDisconnectTimeout[device] / 60;
            set
            {
                int temp = Global.IdleDisconnectTimeout[device] / 60;
                if (temp == value) return;
                Global.IdleDisconnectTimeout[device] = value * 60;
                IdleDisconnectChanged?.Invoke(this, EventArgs.Empty);
                IdleDisconnectExistsChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler IdleDisconnectChanged;

        private bool tempAutomaticBTPollRate;
        public bool TempAutomaticBTPollRate
        {
            get => tempAutomaticBTPollRate;
            set
            {
                if (tempAutomaticBTPollRate == value) return;
                tempAutomaticBTPollRate = value;
                TempAutomaticBTPollRateChanged?.Invoke(this, EventArgs.Empty);
                CanEditManualBTPollRateChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler TempAutomaticBTPollRateChanged;
        public bool CanEditManualBTPollRate => !tempAutomaticBTPollRate;
        public event EventHandler CanEditManualBTPollRateChanged;

        private int tempBtPollRate;
        public int TempBTPollRateIndex
        {
            get => tempBtPollRate;
            set => tempBtPollRate = value;
        }

        public IReadOnlyList<OutputControllerChoice> OutputControllerChoices => OutputControllerChoice.All;

        private OutContType StoredOutputController
        {
            get
            {
                OutContType type = ContType.Normalize();
                return ViiperSetupManager.IsViiperOutputType(type) ? type : OutContType.ViiperDS4;
            }
        }

        private OutContType tempConType;
        public OutContType TempConType
        {
            get => tempConType;
            set
            {
                OutContType type = value.Normalize();
                if (tempConType == type || !ViiperSetupManager.IsViiperOutputType(type))
                    return;

                tempConType = type;
                Global.outDevTypeTemp[device] = type;
                RaiseControllerMicrophoneUiStateChanged();
                ShowDualSenseGyroDeadbandChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        private System.Collections.Generic.IReadOnlyList<JoystickButtonAssignment> joystickButtonAssignments;
        public System.Collections.Generic.IReadOnlyList<JoystickButtonAssignment> JoystickButtonAssignments =>
            joystickButtonAssignments ??= Enumerable.Range(0, 16).Select(index =>
                new JoystickButtonAssignment(index, () => JoystickOptions, SetJoystickOptions)).ToArray();
        private GenericJoystickOptions JoystickOptions => Global.GenericJoystickSettings[device].Options;
        private void SetJoystickOptions(GenericJoystickOptions value)
        {
            value.Validate();
            var settings = Global.GenericJoystickSettings[device];
            if (settings.Valid && settings.Options == value) return;
            settings.Options = value; settings.Valid = true;
            if (joystickButtonAssignments != null)
                foreach (var assignment in joystickButtonAssignments) assignment.Refresh();
            JoystickLayoutIndexChanged?.Invoke(this, EventArgs.Empty);
            JoystickTriggerModeIndexChanged?.Invoke(this, EventArgs.Empty);
            JoystickAxisHintChanged?.Invoke(this, EventArgs.Empty);
            JoystickTriggerHintChanged?.Invoke(this, EventArgs.Empty);
            JoystickSeparateTriggersChanged?.Invoke(this, EventArgs.Empty);
            JoystickCombinedTriggersChanged?.Invoke(this, EventArgs.Empty);
            JoystickButtonTriggersChanged?.Invoke(this, EventArgs.Empty);
            JoystickInvertLeftChanged?.Invoke(this, EventArgs.Empty);
            JoystickInvertRightChanged?.Invoke(this, EventArgs.Empty);
            JoystickInvertCombinedChanged?.Invoke(this, EventArgs.Empty);
            JoystickButtonThresholdChanged?.Invoke(this, EventArgs.Empty);
        }
        public int JoystickLayoutIndex { get => (int)JoystickOptions.Layout; set => SetJoystickOptions(JoystickOptions with { Layout = (GenericJoystickLayout)value }); }
        public int JoystickTriggerModeIndex
        {
            get => (int)JoystickOptions.TriggerMode;
            set => SetJoystickOptions(JoystickOptions with { TriggerMode = (GenericJoystickTriggerMode)value,
                InvertLeftTrigger = value == 2 ? false : JoystickOptions.InvertLeftTrigger,
                InvertRightTrigger = value == 2 ? false : JoystickOptions.InvertRightTrigger });
        }
        public int JoystickButtonThreshold { get => JoystickOptions.ButtonThreshold; set => SetJoystickOptions(JoystickOptions with { ButtonThreshold = value }); }
        public bool JoystickInvertLeft { get => JoystickOptions.InvertLeftTrigger; set => SetJoystickOptions(JoystickOptions with { InvertLeftTrigger = value }); }
        public bool JoystickInvertRight { get => JoystickOptions.InvertRightTrigger; set => SetJoystickOptions(JoystickOptions with { InvertRightTrigger = value }); }
        public bool JoystickInvertCombined { get => JoystickOptions.InvertCombinedAxis; set => SetJoystickOptions(JoystickOptions with { InvertCombinedAxis = value }); }
        public bool JoystickSeparateTriggers => JoystickOptions.TriggerMode is GenericJoystickTriggerMode.Centred or GenericJoystickTriggerMode.FullRange;
        public bool JoystickCombinedTriggers => JoystickOptions.TriggerMode == GenericJoystickTriggerMode.Combined;
        public bool JoystickButtonTriggers => JoystickOptions.TriggerMode == GenericJoystickTriggerMode.Buttons;
        public string JoystickAxisHint => JoystickOptions.Layout == GenericJoystickLayout.Legacy
            ? "Left stick: X / Y. Right stick: Z / Rz. Triggers: Rx / Ry."
            : "Left stick: X / Y. Right stick: Rx / Ry. Triggers: Z / Rz.";
        public string JoystickTriggerHint => JoystickOptions.TriggerMode switch
        {
            GenericJoystickTriggerMode.Centred => "Recommended first for older games: each trigger rests at the centre and moves in one direction.",
            GenericJoystickTriggerMode.FullRange => "Each trigger uses its full axis range. Released triggers rest at an endpoint; bind and calibrate them in the game.",
            GenericJoystickTriggerMode.Combined => "Both triggers share the first trigger axis. Equal presses cancel; the second trigger axis stays centred.",
            _ => "Triggers become buttons 7 and 8. Their analogue axes stay centred. The threshold sets how far you must press."
        };
        public event EventHandler JoystickLayoutIndexChanged, JoystickTriggerModeIndexChanged,
            JoystickAxisHintChanged, JoystickTriggerHintChanged, JoystickSeparateTriggersChanged,
            JoystickCombinedTriggersChanged, JoystickButtonTriggersChanged, JoystickInvertLeftChanged, JoystickInvertRightChanged,
            JoystickInvertCombinedChanged, JoystickButtonThresholdChanged;

        public bool ShowDualSenseGyroDeadband => TempConType == OutContType.ViiperDualSense;

        internal DualShock3PressureRule[] DualShock3PressureRules
        {
            get => Global.store.ds3PressureSettings[device].OutputRules;
            set => Global.store.ds3PressureSettings[device].OutputRules = value;
        }
        public event EventHandler ShowDualSenseGyroDeadbandChanged;

        public int DualSenseGyroDeadband
        {
            get => Global.DualSenseGyroDeadbands[device];
            set => Global.DualSenseGyroDeadbands[device] = BackingStore.NormalizeDualSenseGyroDeadband(value);
        }

        public int GyroStickActivationIndex
        {
            get => (int)Global.GyroStickModes[device];
            set => Global.GyroStickModes[device] = (GyroStickActivationMode)Math.Clamp(value, 0, 2);
        }
        public int GyroActivationStickIndex
        {
            get => (int)Global.GyroActivationSticks[device];
            set => Global.GyroActivationSticks[device] = (GyroActivationStick)Math.Clamp(value, 0, 2);
        }
        public int GyroStickThreshold
        {
            get => Global.GyroStickThresholds[device];
            set => Global.GyroStickThresholds[device] = Math.Clamp(value, 1, 95);
        }

        public int GyroOutModeIndex
        {
            get
            {
                int index = 0;
                switch (Global.GyroOutputMode[device])
                {
                    case GyroOutMode.Controls:
                        index = 0; break;
                    case GyroOutMode.Mouse:
                        index = 1; break;
                    case GyroOutMode.MouseJoystick:
                        index = 2; break;
                    case GyroOutMode.DirectionalSwipe:
                        index = 3; break;
                    case GyroOutMode.Passthru:
                        index = 4; break;
                    default: break;
                }

                return index;
            }
            set
            {
                GyroOutMode temp = GyroOutMode.Controls;
                switch(value)
                {
                    case 0: break;
                    case 1:
                        temp = GyroOutMode.Mouse; break;
                    case 2:
                        temp = GyroOutMode.MouseJoystick; break;
                    case 3:
                        temp = GyroOutMode.DirectionalSwipe; break;
                    case 4:
                        temp = GyroOutMode.Passthru; break;
                    default: break;
                }

                GyroOutMode current = Global.GyroOutputMode[device];
                if (temp == current) return;
                //GyroOutModeIndexChanging?.Invoke(this, EventArgs.Empty);
                GyroOutModeIndexChanging?.Invoke(this, current, temp);
                Global.GyroOutputMode[device] = temp;
                GyroOutModeIndexChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        //public event EventHandler GyroOutModeIndexChanging;
        public event PropertyChangingHandler<GyroOutMode> GyroOutModeIndexChanging;
        public event EventHandler GyroOutModeIndexChanged;

        public OutContType ContType
        {
            get => Global.OutContType[device];
        }

        public int SASteeringWheelEmulationAxisIndex
        {
            get => (int)Global.SASteeringWheelEmulationAxis[device];
            set
            {
                int temp = (int)Global.SASteeringWheelEmulationAxis[device];
                if (temp == value) return;

                Global.SASteeringWheelEmulationAxis[device] = (SASteeringWheelEmulationAxisType)value;
                SASteeringWheelEmulationAxisIndexChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler SASteeringWheelEmulationAxisIndexChanged;

        private int[] saSteeringRangeValues =
            new int[9] { 90, 180, 270, 360, 450, 720, 900, 1080, 1440 };
        public int SASteeringWheelEmulationRangeIndex
        {
            get
            {
                int index = 360;
                switch(Global.SASteeringWheelEmulationRange[device])
                {
                    case 90:
                        index = 0; break;
                    case 180:
                        index = 1; break;
                    case 270:
                        index = 2; break;
                    case 360:
                        index = 3; break;
                    case 450:
                        index = 4; break;
                    case 720:
                        index = 5; break;
                    case 900:
                        index = 6; break;
                    case 1080:
                        index = 7; break;
                    case 1440:
                        index = 8; break;
                    default: break;
                }

                return index;
            }
            set
            {
                int temp = saSteeringRangeValues[value];
                Global.SASteeringWheelEmulationRange[device] = temp;
            }
        }

        public int SASteeringWheelEmulationRange
        {
            get => Global.SASteeringWheelEmulationRange[device];
            set => Global.SASteeringWheelEmulationRange[device] = value;
        }

        public int SASteeringWheelFuzz
        {
            get => Global.SAWheelFuzzValues[device];
            set => Global.SAWheelFuzzValues[device] = value;
        }

        public bool SASteeringWheelUseSmoothing
        {
            get => Global.WheelSmoothInfo[device].Enabled;
            set
            {
                bool temp = Global.WheelSmoothInfo[device].Enabled;
                if (temp == value) return;
                Global.WheelSmoothInfo[device].Enabled = value;
                SASteeringWheelUseSmoothingChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler SASteeringWheelUseSmoothingChanged;

        public double SASteeringWheelSmoothMinCutoff
        {
            get => Global.WheelSmoothInfo[device].MinCutoff;
            set => Global.WheelSmoothInfo[device].MinCutoff = value;
        }

        public double SASteeringWheelSmoothBeta
        {
            get => Global.WheelSmoothInfo[device].Beta;
            set => Global.WheelSmoothInfo[device].Beta = value;
        }

        public double LSDeadZone
        {
            get => Math.Round(Global.LSModInfo[device].deadZone / 127d, 2);
            set
            {
                double temp = Math.Round(Global.LSModInfo[device].deadZone / 127d, 2);
                if (temp == value) return;
                Global.LSModInfo[device].deadZone = (int)Math.Round(value * 127d);
                LSDeadZoneChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler LSDeadZoneChanged;

        public double RSDeadZone
        {
            get => Math.Round(Global.RSModInfo[device].deadZone / 127d, 2);
            set
            {
                double temp = Math.Round(Global.RSModInfo[device].deadZone / 127d, 2);
                if (temp == value) return;
                Global.RSModInfo[device].deadZone = (int)Math.Round(value * 127d);
                RSDeadZoneChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler RSDeadZoneChanged;

        public double LSMaxZone
        {
            get => Global.LSModInfo[device].maxZone / 100.0;
            set => Global.LSModInfo[device].maxZone = (int)(value * 100.0);
        }

        public double RSMaxZone
        {
            get => Global.RSModInfo[device].maxZone / 100.0;
            set => Global.RSModInfo[device].maxZone = (int)(value * 100.0);
        }

        public double LSAntiDeadZone
        {
            get => Global.LSModInfo[device].antiDeadZone / 100.0;
            set => Global.LSModInfo[device].antiDeadZone = (int)(value * 100.0);
        }

        public double RSAntiDeadZone
        {
            get => Global.RSModInfo[device].antiDeadZone / 100.0;
            set => Global.RSModInfo[device].antiDeadZone = (int)(value * 100.0);
        }

        public double LSVerticalScale
        {
            get => Global.LSModInfo[device].verticalScale / 100.0;
            set => Global.LSModInfo[device].verticalScale = value * 100.0;
        }

        public double LSMaxOutput
        {
            get => Global.LSModInfo[device].maxOutput / 100.0;
            set => Global.LSModInfo[device].maxOutput = value * 100.0;
        }

        public bool LSMaxOutputForce
        {
            get => Global.LSModInfo[device].maxOutputForce;
            set => Global.LSModInfo[device].maxOutputForce = value;
        }

        public double RSVerticalScale
        {
            get => Global.RSModInfo[device].verticalScale / 100.0;
            set => Global.RSModInfo[device].verticalScale = value * 100.0;
        }

        public double RSMaxOutput
        {
            get => Global.RSModInfo[device].maxOutput / 100.0;
            set => Global.RSModInfo[device].maxOutput = value * 100.0;
        }

        public bool RSMaxOutputForce
        {
            get => Global.RSModInfo[device].maxOutputForce;
            set => Global.RSModInfo[device].maxOutputForce = value;
        }

        public int LSDeadTypeIndex
        {
            get
            {
                int index = 0;
                switch(Global.LSModInfo[device].deadzoneType)
                {
                    case StickDeadZoneInfo.DeadZoneType.Radial:
                        break;
                    case StickDeadZoneInfo.DeadZoneType.Axial:
                        index = 1; break;
                    default: break;
                }

                return index;
            }
            set
            {
                StickDeadZoneInfo.DeadZoneType temp = StickDeadZoneInfo.DeadZoneType.Radial;
                switch(value)
                {
                    case 0: break;
                    case 1:
                        temp = StickDeadZoneInfo.DeadZoneType.Axial;
                        break;
                    default: break;
                }

                StickDeadZoneInfo.DeadZoneType current = Global.LSModInfo[device].deadzoneType;
                if (temp == current) return;
                Global.LSModInfo[device].deadzoneType = temp;
            }
        }

        public int RSDeadTypeIndex
        {
            get
            {
                int index = 0;
                switch (Global.RSModInfo[device].deadzoneType)
                {
                    case StickDeadZoneInfo.DeadZoneType.Radial:
                        break;
                    case StickDeadZoneInfo.DeadZoneType.Axial:
                        index = 1; break;
                    default: break;
                }

                return index;
            }
            set
            {
                StickDeadZoneInfo.DeadZoneType temp = StickDeadZoneInfo.DeadZoneType.Radial;
                switch (value)
                {
                    case 0: break;
                    case 1:
                        temp = StickDeadZoneInfo.DeadZoneType.Axial;
                        break;
                    default: break;
                }

                StickDeadZoneInfo.DeadZoneType current = Global.RSModInfo[device].deadzoneType;
                if (temp == current) return;
                Global.RSModInfo[device].deadzoneType = temp;
            }
        }

        public double LSSens
        {
            get => Global.LSSens[device];
            set => Global.LSSens[device] = value;
        }

        public double RSSens
        {
            get => Global.RSSens[device];
            set => Global.RSSens[device] = value;
        }

        public bool LSSquareStick
        {
            get => Global.SquStickInfo[device].lsMode;
            set => Global.SquStickInfo[device].lsMode = value;
        }

        public bool RSSquareStick
        {
            get => Global.SquStickInfo[device].rsMode;
            set => Global.SquStickInfo[device].rsMode = value;
        }

        public double LSSquareRoundness
        {
            get => Global.SquStickInfo[device].lsRoundness;
            set => Global.SquStickInfo[device].lsRoundness = value;
        }

        public double RSSquareRoundness
        {
            get => Global.SquStickInfo[device].rsRoundness;
            set => Global.SquStickInfo[device].rsRoundness = value;
        }

        public int LSOutputCurveIndex
        {
            get => Global.getLsOutCurveMode(device);
            set
            {
                Global.setLsOutCurveMode(device, value);
                LSCustomCurveSelectedChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public int RSOutputCurveIndex
        {
            get => Global.getRsOutCurveMode(device);
            set
            {
                Global.setRsOutCurveMode(device, value);
                RSCustomCurveSelectedChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public double LSRotation
        {
            get => Global.LSRotation[device] * 180.0 / Math.PI;
            set => Global.LSRotation[device] = value * Math.PI / 180.0;
        }

        public double RSRotation
        {
            get => Global.RSRotation[device] * 180.0 / Math.PI;
            set => Global.RSRotation[device] = value * Math.PI / 180.0;
        }

        public bool LSCustomCurveSelected
        {
            get => Global.getLsOutCurveMode(device) == 6;
        }
        public event EventHandler LSCustomCurveSelectedChanged;

        public bool RSCustomCurveSelected
        {
            get => Global.getRsOutCurveMode(device) == 6;
        }
        public event EventHandler RSCustomCurveSelectedChanged;

        public string LSCustomCurve
        {
            get => Global.lsOutBezierCurveObj[device].CustomDefinition;
            set => Global.lsOutBezierCurveObj[device].InitBezierCurve(value, BezierCurve.AxisType.LSRS, true);
        }

        public string RSCustomCurve
        {
            get => Global.rsOutBezierCurveObj[device].CustomDefinition;
            set => Global.rsOutBezierCurveObj[device].InitBezierCurve(value, BezierCurve.AxisType.LSRS, true);
        }

        public int LSFuzz
        {
            get => Global.LSModInfo[device].fuzz;
            set => Global.LSModInfo[device].fuzz = value;
        }

        public int RSFuzz
        {
            get => Global.RSModInfo[device].fuzz;
            set => Global.RSModInfo[device].fuzz = value;
        }

        public bool LSAntiSnapback
        {
            get => Global.LSAntiSnapbackInfo[device].enabled;
            set => Global.LSAntiSnapbackInfo[device].enabled = value;
        }

        public bool RSAntiSnapback
        {
            get => Global.RSAntiSnapbackInfo[device].enabled;
            set => Global.RSAntiSnapbackInfo[device].enabled = value;
        }

        public double LSAntiSnapbackDelta
        {
            get => Global.LSAntiSnapbackInfo[device].delta;
            set => Global.LSAntiSnapbackInfo[device].delta = value;
        }

        public double RSAntiSnapbackDelta
        {
            get => Global.RSAntiSnapbackInfo[device].delta;
            set => Global.RSAntiSnapbackInfo[device].delta = value;
        }
        public int LSAntiSnapbackTimeout
        {
            get => Global.LSAntiSnapbackInfo[device].timeout;
            set => Global.LSAntiSnapbackInfo[device].timeout = value;
        }

        public int RSAntiSnapbackTimeout
        {
            get => Global.RSAntiSnapbackInfo[device].timeout;
            set => Global.RSAntiSnapbackInfo[device].timeout = value;
        }

        public bool LSOuterBindInvert
        {
            get => Global.LSModInfo[device].outerBindInvert;
            set => Global.LSModInfo[device].outerBindInvert = value;
        }

        public bool RSOuterBindInvert
        {
            get => Global.RSModInfo[device].outerBindInvert;
            set => Global.RSModInfo[device].outerBindInvert = value;
        }

        public double LSOuterBindDead
        {
            get => Global.LSModInfo[device].outerBindDeadZone / 100.0;
            set => Global.LSModInfo[device].outerBindDeadZone = value * 100.0;
        }

        public double RSOuterBindDead
        {
            get => Global.RSModInfo[device].outerBindDeadZone / 100.0;
            set => Global.RSModInfo[device].outerBindDeadZone = value * 100.0;
        }

        public bool LSDeltaAccelEnabled
        {
            get => Global.LSOutputSettings[device].outputSettings.controlSettings.deltaAccelSettings.enabled;
            set
            {
                bool temp = Global.LSOutputSettings[device].outputSettings.controlSettings.deltaAccelSettings.enabled;
                if (temp == value) return;

                Global.LSOutputSettings[device].outputSettings.controlSettings.deltaAccelSettings.enabled = value;
                LSDeltaAccelEnabledChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler LSDeltaAccelEnabledChanged;

        public double LSDeltaMultiplier
        {
            get => Global.LSOutputSettings[device].outputSettings.controlSettings.deltaAccelSettings.multiplier;
            set
            {
                Global.LSOutputSettings[device].outputSettings.controlSettings.deltaAccelSettings.multiplier = value;
            }
        }

        public double LSDeltaMaxTravel
        {
            get => Global.LSOutputSettings[device].outputSettings.controlSettings.deltaAccelSettings.maxTravel;
            set
            {
                Global.LSOutputSettings[device].outputSettings.controlSettings.deltaAccelSettings.maxTravel = value;
            }
        }

        public double LSDeltaMinTravel
        {
            get => Global.LSOutputSettings[device].outputSettings.controlSettings.deltaAccelSettings.minTravel;
            set
            {
                Global.LSOutputSettings[device].outputSettings.controlSettings.deltaAccelSettings.minTravel = value;
            }
        }

        public double LSDeltaEasingDuration
        {
            get => Global.LSOutputSettings[device].outputSettings.controlSettings.deltaAccelSettings.easingDuration;
            set
            {
                Global.LSOutputSettings[device].outputSettings.controlSettings.deltaAccelSettings.easingDuration = value;
            }
        }

        public double LSDeltaMinFactor
        {
            get => Global.LSOutputSettings[device].outputSettings.controlSettings.deltaAccelSettings.minfactor;
            set
            {
                Global.LSOutputSettings[device].outputSettings.controlSettings.deltaAccelSettings.minfactor = value;
            }
        }

        public bool RSDeltaAccelEnabled
        {
            get => Global.RSOutputSettings[device].outputSettings.controlSettings.deltaAccelSettings.enabled;
            set
            {
                bool temp = Global.RSOutputSettings[device].outputSettings.controlSettings.deltaAccelSettings.enabled;
                if (temp == value) return;

                Global.RSOutputSettings[device].outputSettings.controlSettings.deltaAccelSettings.enabled = value;
                RSDeltaAccelEnabledChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler RSDeltaAccelEnabledChanged;

        public double RSDeltaMultiplier
        {
            get => Global.RSOutputSettings[device].outputSettings.controlSettings.deltaAccelSettings.multiplier;
            set
            {
                Global.RSOutputSettings[device].outputSettings.controlSettings.deltaAccelSettings.multiplier = value;
            }
        }

        public double RSDeltaMaxTravel
        {
            get => Global.RSOutputSettings[device].outputSettings.controlSettings.deltaAccelSettings.maxTravel;
            set
            {
                Global.RSOutputSettings[device].outputSettings.controlSettings.deltaAccelSettings.maxTravel = value;
            }
        }

        public double RSDeltaMinTravel
        {
            get => Global.RSOutputSettings[device].outputSettings.controlSettings.deltaAccelSettings.minTravel;
            set
            {
                Global.RSOutputSettings[device].outputSettings.controlSettings.deltaAccelSettings.minTravel = value;
            }
        }

        public double RSDeltaEasingDuration
        {
            get => Global.RSOutputSettings[device].outputSettings.controlSettings.deltaAccelSettings.easingDuration;
            set
            {
                Global.RSOutputSettings[device].outputSettings.controlSettings.deltaAccelSettings.easingDuration = value;
            }
        }

        public double RSDeltaMinFactor
        {
            get => Global.RSOutputSettings[device].outputSettings.controlSettings.deltaAccelSettings.minfactor;
            set
            {
                Global.RSOutputSettings[device].outputSettings.controlSettings.deltaAccelSettings.minfactor = value;
            }
        }

        public int LSOutputIndex
        {
            get
            {
                int index = 0;
                switch (Global.LSOutputSettings[device].mode)
                {
                    case StickMode.None:
                        index = 0; break;
                    case StickMode.Controls:
                        index = 1; break;
                    case StickMode.FlickStick:
                        index = 2; break;
                    default: break;
                }
                return index;
            }
            set
            {
                StickMode temp = StickMode.None;
                switch(value)
                {
                    case 0:
                        temp = StickMode.None;
                        break;
                    case 1:
                        temp = StickMode.Controls;
                        break;
                    case 2:
                        temp = StickMode.FlickStick;
                        break;
                    default:
                        break;
                }

                StickMode current = Global.LSOutputSettings[device].mode;
                if (temp == current) return;
                Global.LSOutputSettings[device].mode = temp;
                LSOutputIndexChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler LSOutputIndexChanged;

        public DS4Controls LSFlickCalibrationTrigger
        {
            get => Global.LSOutputSettings[device].outputSettings.flickSettings.calibrationTrigger;
            set => Global.LSOutputSettings[device].outputSettings.flickSettings.calibrationTrigger = value;
        }

        public double LSFlickRWC
        {
            get => Global.LSOutputSettings[device].outputSettings.flickSettings.realWorldCalibration;
            set
            {
                Global.LSOutputSettings[device].outputSettings.flickSettings.realWorldCalibration = value;
            }
        }

        public double LSFlickThreshold
        {
            get => Global.LSOutputSettings[device].outputSettings.flickSettings.flickThreshold;
            set
            {
                Global.LSOutputSettings[device].outputSettings.flickSettings.flickThreshold = value;
            }
        }

        public double LSFlickTime
        {
            get => Global.LSOutputSettings[device].outputSettings.flickSettings.flickTime;
            set
            {
                Global.LSOutputSettings[device].outputSettings.flickSettings.flickTime = value;
            }
        }

        public double LSMinAngleThreshold
        {
            get => Global.LSOutputSettings[device].outputSettings.flickSettings.minAngleThreshold;
            set
            {
                Global.LSOutputSettings[device].outputSettings.flickSettings.minAngleThreshold = value;
            }
        }

        public int RSOutputIndex
        {
            get
            {
                int index = 0;
                switch (Global.RSOutputSettings[device].mode)
                {
                    case StickMode.None:
                        break;
                    case StickMode.Controls:
                        index = 1; break;
                    case StickMode.FlickStick:
                        index = 2; break;
                    default: break;
                }
                return index;
            }
            set
            {
                StickMode temp = StickMode.None;
                switch (value)
                {
                    case 0:
                        temp = StickMode.None;
                        break;
                    case 1:
                        temp = StickMode.Controls;
                        break;
                    case 2:
                        temp = StickMode.FlickStick;
                        break;
                    default:
                        break;
                }

                StickMode current = Global.RSOutputSettings[device].mode;
                if (temp == current) return;
                Global.RSOutputSettings[device].mode = temp;
                RSOutputIndexChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler RSOutputIndexChanged;

        public DS4Controls RSFlickCalibrationTrigger
        {
            get => Global.RSOutputSettings[device].outputSettings.flickSettings.calibrationTrigger;
            set => Global.RSOutputSettings[device].outputSettings.flickSettings.calibrationTrigger = value;
        }

        public double RSFlickRWC
        {
            get => Global.RSOutputSettings[device].outputSettings.flickSettings.realWorldCalibration;
            set
            {
                Global.RSOutputSettings[device].outputSettings.flickSettings.realWorldCalibration = value;
            }
        }

        public double RSFlickThreshold
        {
            get => Global.RSOutputSettings[device].outputSettings.flickSettings.flickThreshold;
            set
            {
                Global.RSOutputSettings[device].outputSettings.flickSettings.flickThreshold = value;
            }
        }

        public double RSFlickTime
        {
            get => Global.RSOutputSettings[device].outputSettings.flickSettings.flickTime;
            set
            {
                Global.RSOutputSettings[device].outputSettings.flickSettings.flickTime = value;
            }
        }

        public double RSMinAngleThreshold
        {
            get => Global.RSOutputSettings[device].outputSettings.flickSettings.minAngleThreshold;
            set
            {
                Global.RSOutputSettings[device].outputSettings.flickSettings.minAngleThreshold = value;
            }
        }

        public int DS3PressureStartPercent
        {
            get => Global.store.ds3PressureSettings[device].StartPercent;
            set
            {
                var range = Global.store.ds3PressureSettings[device];
                range.SetRange(Math.Clamp(value, 0, range.FullPercent - 1), range.FullPercent);
                DS3PressureStartPercentChanged?.Invoke(this, EventArgs.Empty);
                DS3PressureFullMinimumChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler DS3PressureStartPercentChanged;
        public int DS3PressureFullMinimum => DS3PressureStartPercent + 1;
        public event EventHandler DS3PressureFullMinimumChanged;
        public int DS3PressureFullPercent
        {
            get => Global.store.ds3PressureSettings[device].FullPercent;
            set
            {
                var range = Global.store.ds3PressureSettings[device];
                range.SetRange(range.StartPercent, value);
                DS3PressureFullPercentChanged?.Invoke(this, EventArgs.Empty);
                DS3PressureStartMaximumChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler DS3PressureFullPercentChanged;
        public int DS3PressureStartMaximum => DS3PressureFullPercent - 1;
        public event EventHandler DS3PressureStartMaximumChanged;

        public double L2DeadZone
        {
            get => Global.L2ModInfo[device].deadZone / 255.0;
            set
            {
                double temp = Global.L2ModInfo[device].deadZone / 255.0;
                if (temp == value) return;
                Global.L2ModInfo[device].deadZone = (byte)(value * 255.0);
                L2DeadZoneChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler L2DeadZoneChanged;

        public double R2DeadZone
        {
            get => Global.R2ModInfo[device].deadZone / 255.0;
            set
            {
                double temp = Global.R2ModInfo[device].deadZone / 255.0;
                if (temp == value) return;
                Global.R2ModInfo[device].deadZone = (byte)(value * 255.0);
                R2DeadZoneChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler R2DeadZoneChanged;

        public double L2MaxZone
        {
            get => Global.L2ModInfo[device].MaxZone / 100.0;
            set => Global.L2ModInfo[device].MaxZone = (int)(value * 100.0);
        }

        public double R2MaxZone
        {
            get => Global.R2ModInfo[device].MaxZone / 100.0;
            set => Global.R2ModInfo[device].MaxZone = (int)(value * 100.0);
        }

        public double L2AntiDeadZone
        {
            get => Global.L2ModInfo[device].antiDeadZone / 100.0;
            set => Global.L2ModInfo[device].antiDeadZone = (int)(value * 100.0);
        }

        public double R2AntiDeadZone
        {
            get => Global.R2ModInfo[device].antiDeadZone / 100.0;
            set => Global.R2ModInfo[device].antiDeadZone = (int)(value * 100.0);
        }

        public double L2MaxOutput
        {
            get => Global.L2ModInfo[device].MaxOutput / 100.0;
            set => Global.L2ModInfo[device].MaxOutput = value * 100.0;
        }

        public double R2MaxOutput
        {
            get => Global.R2ModInfo[device].MaxOutput / 100.0;
            set => Global.R2ModInfo[device].MaxOutput = value * 100.0;
        }

        public double L2Sens
        {
            get => Global.L2Sens[device];
            set => Global.L2Sens[device] = value;
        }

        public double R2Sens
        {
            get => Global.R2Sens[device];
            set => Global.R2Sens[device] = value;
        }

        public int L2OutputCurveIndex
        {
            get => Global.getL2OutCurveMode(device);
            set
            {
                Global.setL2OutCurveMode(device, value);
                L2CustomCurveSelectedChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public int R2OutputCurveIndex
        {
            get => Global.getR2OutCurveMode(device);
            set
            {
                Global.setR2OutCurveMode(device, value);
                R2CustomCurveSelectedChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public bool L2CustomCurveSelected
        {
            get => Global.getL2OutCurveMode(device) == 6;
        }
        public event EventHandler L2CustomCurveSelectedChanged;

        public bool R2CustomCurveSelected
        {
            get => Global.getR2OutCurveMode(device) == 6;
        }
        public event EventHandler R2CustomCurveSelectedChanged;

        public string L2CustomCurve
        {
            get => Global.l2OutBezierCurveObj[device].CustomDefinition;
            set => Global.l2OutBezierCurveObj[device].InitBezierCurve(value, BezierCurve.AxisType.L2R2, true);
        }

        public string R2CustomCurve
        {
            get => Global.r2OutBezierCurveObj[device].CustomDefinition;
            set => Global.r2OutBezierCurveObj[device].InitBezierCurve(value, BezierCurve.AxisType.L2R2, true);
        }

        private List<TriggerModeChoice> triggerModeChoices = new List<TriggerModeChoice>()
        {
            new TriggerModeChoice(global::DS4Windows.UiText.Get("Normal"), TriggerMode.Normal),
        };

        private List<TwoStageChoice> twoStageModeChoices = new List<TwoStageChoice>()
        {
            new TwoStageChoice(global::DS4Windows.UiText.Get("Disabled"), TwoStageTriggerMode.Disabled),
            new TwoStageChoice(global::DS4Windows.UiText.Get("Normal"), TwoStageTriggerMode.Normal),
            new TwoStageChoice(global::DS4Windows.UiText.Get("Exclusive"), TwoStageTriggerMode.ExclusiveButtons),
            new TwoStageChoice(global::DS4Windows.UiText.Get("Hair Trigger"), TwoStageTriggerMode.HairTrigger),
            new TwoStageChoice(global::DS4Windows.UiText.Get("Hip Fire"), TwoStageTriggerMode.HipFire),
            new TwoStageChoice(global::DS4Windows.UiText.Get("Hip Fire Exclusive"), TwoStageTriggerMode.HipFireExclusiveButtons),
        };
        public List<TwoStageChoice> TwoStageModeChoices { get => twoStageModeChoices; }

        public TwoStageTriggerMode L2TriggerMode
        {
            get => Global.L2OutputSettings[device].twoStageMode;
            set
            {
                TwoStageTriggerMode temp = Global.L2OutputSettings[device].TwoStageMode;
                if (temp == value) return;

                Global.L2OutputSettings[device].TwoStageMode = value;
                L2TriggerModeChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler L2TriggerModeChanged;

        public TwoStageTriggerMode R2TriggerMode
        {
            get => Global.R2OutputSettings[device].TwoStageMode;
            set
            {
                TwoStageTriggerMode temp = Global.R2OutputSettings[device].TwoStageMode;
                if (temp == value) return;

                Global.R2OutputSettings[device].twoStageMode = value;
                R2TriggerModeChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler R2TriggerModeChanged;

        public int L2HipFireTime
        {
            get => Global.L2OutputSettings[device].hipFireMS;
            set => Global.L2OutputSettings[device].hipFireMS = value;
        }

        public int R2HipFireTime
        {
            get => Global.R2OutputSettings[device].hipFireMS;
            set => Global.R2OutputSettings[device].hipFireMS = value;
        }

        public double SXDeadZone
        {
            get => Global.SXDeadzone[device];
            set
            {
                double temp = Global.SXDeadzone[device];
                if (temp == value) return;
                Global.SXDeadzone[device] = value;
                SXDeadZoneChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler SXDeadZoneChanged;

        public double SZDeadZone
        {
            get => Global.SZDeadzone[device];
            set
            {
                double temp = Global.SZDeadzone[device];
                if (temp == value) return;
                Global.SZDeadzone[device] = value;
                SZDeadZoneChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler SZDeadZoneChanged;

        public double SXMaxZone
        {
            get => Global.SXMaxzone[device];
            set => Global.SXMaxzone[device] = value;
        }

        public double SZMaxZone
        {
            get => Global.SZMaxzone[device];
            set => Global.SZMaxzone[device] = value;
        }

        public double SXAntiDeadZone
        {
            get => Global.SXAntiDeadzone[device];
            set => Global.SXAntiDeadzone[device] = value;
        }

        public double SZAntiDeadZone
        {
            get => Global.SZAntiDeadzone[device];
            set => Global.SZAntiDeadzone[device] = value;
        }

        public double SXSens
        {
            get => Global.SXSens[device];
            set => Global.SXSens[device] = value;
        }

        public double SZSens
        {
            get => Global.SZSens[device];
            set => Global.SZSens[device] = value;
        }

        public int SXOutputCurveIndex
        {
            get => Global.getSXOutCurveMode(device);
            set
            {
                Global.setSXOutCurveMode(device, value);
                SXCustomCurveSelectedChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public int SZOutputCurveIndex
        {
            get => Global.getSZOutCurveMode(device);
            set
            {
                Global.setSZOutCurveMode(device, value);
                SZCustomCurveSelectedChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public bool SXCustomCurveSelected
        {
            get => Global.getSXOutCurveMode(device) == 6;
        }
        public event EventHandler SXCustomCurveSelectedChanged;

        public bool SZCustomCurveSelected
        {
            get => Global.getSZOutCurveMode(device) == 6;
        }
        public event EventHandler SZCustomCurveSelectedChanged;

        public string SXCustomCurve
        {
            get => Global.sxOutBezierCurveObj[device].CustomDefinition;
            set => Global.sxOutBezierCurveObj[device].InitBezierCurve(value, BezierCurve.AxisType.SA, true);
        }

        public string SZCustomCurve
        {
            get => Global.szOutBezierCurveObj[device].CustomDefinition;
            set => Global.szOutBezierCurveObj[device].InitBezierCurve(value, BezierCurve.AxisType.SA, true);
        }

        public int TouchpadSwipeDistance
        {
            get => Global.TouchpadSwipeDistance[device];
            set => Global.TouchpadSwipeDistance[device] = BackingStore.NormalizeTouchpadSwipeDistance(value);
        }

        public int TouchpadOutputIndex
        {
            get
            {
                int index = 0;
                switch (Global.TouchOutMode[device])
                {
                    case TouchpadOutMode.Mouse:
                        index = 0; break;
                    case TouchpadOutMode.Controls:
                        index = 1; break;
                    case TouchpadOutMode.MouseJoystick:
                        index = 2; break;
                    case TouchpadOutMode.AbsoluteMouse:
                        index = 3; break;
                    case TouchpadOutMode.Passthru:
                        index = 4; break;
                    default: break;
                }
                return index;
            }
            set
            {
                TouchpadOutMode temp = TouchpadOutMode.Mouse;
                switch (value)
                {
                    case 0: break;
                    case 1:
                        temp = TouchpadOutMode.Controls; break;
                    case 2:
                        temp = TouchpadOutMode.MouseJoystick; break;
                    case 3:
                        temp = TouchpadOutMode.AbsoluteMouse; break;
                    case 4:
                        temp = TouchpadOutMode.Passthru; break;
                    default: break;
                }

                TouchpadOutMode current = Global.TouchOutMode[device];
                if (temp == current) return;
                //TouchpadOutputIndexChanging?.Invoke(this, EventArgs.Empty);
                TouchpadOutputIndexChanging?.Invoke(this, current, temp);
                Global.TouchOutMode[device] = temp;
                TouchpadOutputIndexChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        //public event EventHandler TouchpadOutputIndexChanging;
        public event PropertyChangingHandler<TouchpadOutMode> TouchpadOutputIndexChanging;
        public event EventHandler TouchpadOutputIndexChanged;

        public bool TouchSenExists
        {
            get => Global.TouchSensitivity[device] != 0;
            set
            {
                Global.TouchSensitivity[device] = value ? (byte)100 : (byte)0;
                TouchSenExistsChanged?.Invoke(this, EventArgs.Empty);
                TouchSensChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler TouchSenExistsChanged;

        public int TouchSens
        {
            get => Global.TouchSensitivity[device];
            set
            {
                int temp = Global.TouchSensitivity[device];
                if (temp == value) return;
                Global.TouchSensitivity[device] = (byte)value;
                if (value == 0) TouchSenExistsChanged?.Invoke(this, EventArgs.Empty);
                TouchSensChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler TouchSensChanged;

        public bool TouchScrollExists
        {
            get => Global.ScrollSensitivity[device] != 0;
            set
            {
                Global.ScrollSensitivity[device] = value ? (byte)100 : (byte)0;
                TouchScrollExistsChanged?.Invoke(this, EventArgs.Empty);
                TouchScrollChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler TouchScrollExistsChanged;

        public int TouchScroll
        {
            get => Global.ScrollSensitivity[device];
            set
            {
                int temp = Global.ScrollSensitivity[device];
                if (temp == value) return;
                Global.ScrollSensitivity[device] = value;
                if (value == 0) TouchScrollExistsChanged?.Invoke(this, EventArgs.Empty);
                TouchScrollChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler TouchScrollChanged;

        public bool TouchTapExists
        {
            get => Global.TapSensitivity[device] != 0;
            set
            {
                Global.TapSensitivity[device] = value ? (byte)100 : (byte)0;
                TouchTapExistsChanged?.Invoke(this, EventArgs.Empty);
                TouchTapChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler TouchTapExistsChanged;

        public int TouchTap
        {
            get => Global.TapSensitivity[device];
            set
            {
                int temp = Global.TapSensitivity[device];
                if (temp == value) return;
                Global.TapSensitivity[device] = (byte)value;
                if (value == 0) TouchTapExistsChanged?.Invoke(this, EventArgs.Empty);
                TouchTapChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler TouchTapChanged;

        public bool TouchDoubleTap
        {
            get => Global.DoubleTap[device];
            set
            {
                Global.DoubleTap[device] = value;
            }
        }

        public bool TouchJitter
        {
            get => Global.TouchpadJitterCompensation[device];
            set => Global.TouchpadJitterCompensation[device] = value;
        }

        private int[] touchpadInvertToValue = new int[4] { 0, 2, 1, 3 };
        public int TouchInvertIndex
        {
            get
            {
                int invert = Global.TouchpadInvert[device];
                int index = Array.IndexOf(touchpadInvertToValue, invert);
                return index;
            }
            set
            {
                int invert = touchpadInvertToValue[value];
                Global.TouchpadInvert[device] = invert;
            }
        }

        public bool LowerRightTouchRMB
        {
            get => Global.LowerRCOn[device];
            set
            {
                Global.LowerRCOn[device] = value;
            }
        }

        public bool TouchpadClickPassthru
        {
            get => Global.TouchClickPassthru[device];
            set
            {
                Global.TouchClickPassthru[device] = value;
            }
        }

        public bool StartTouchpadOff
        {
            get => Global.StartTouchpadOff[device];
            set
            {
                Global.StartTouchpadOff[device] = value;
            }
        }

        public double TouchRelMouseRotation
        {
            get => Global.TouchRelMouse[device].rotation * 180.0 / Math.PI;
            set => Global.TouchRelMouse[device].rotation = value * Math.PI / 180.0;
        }

        public double TouchRelMouseMinThreshold
        {
            get => Global.TouchRelMouse[device].minThreshold;
            set
            {
                double temp = Global.TouchRelMouse[device].minThreshold;
                if (temp == value) return;
                Global.TouchRelMouse[device].minThreshold = value;
            }
        }

        public bool TouchTrackball
        {
            get => Global.TrackballMode[device];
            set => Global.TrackballMode[device] = value;
        }

        public double TouchTrackballFriction
        {
            get => Global.TrackballFriction[device];
            set => Global.TrackballFriction[device] = value;
        }

        public int TouchAbsMouseMaxZoneX
        {
            get => Global.TouchAbsMouse[device].maxZoneX;
            set
            {
                int temp = Global.TouchAbsMouse[device].maxZoneX;
                if (temp == value) return;
                Global.TouchAbsMouse[device].maxZoneX = value;
            }
        }

        public int TouchAbsMouseMaxZoneY
        {
            get => Global.TouchAbsMouse[device].maxZoneY;
            set
            {
                int temp = Global.TouchAbsMouse[device].maxZoneY;
                if (temp == value) return;
                Global.TouchAbsMouse[device].maxZoneY = value;
            }
        }

        public bool TouchAbsMouseSnapCenter
        {
            get => Global.TouchAbsMouse[device].snapToCenter;
            set
            {
                bool temp = Global.TouchAbsMouse[device].snapToCenter;
                if (temp == value) return;
                Global.TouchAbsMouse[device].snapToCenter = value;
            }
        }


        public int TouchMouseStickDeadZone
        {
            get => Global.TouchMouseStickInf[device].deadZone;
            set => Global.TouchMouseStickInf[device].deadZone = value;
        }

        public int TouchMouseStickMaxZone
        {
            get => Global.TouchMouseStickInf[device].maxZone;
            set => Global.TouchMouseStickInf[device].maxZone = value;
        }

        public int TouchMouseStickOutputStick
        {
            get => (int)Global.TouchMouseStickInf[device].outputStick;
            set
            {
                Global.TouchMouseStickInf[device].outputStick =
                    (TouchMouseStickInfo.OutputStick)value;
            }
        }

        public int TouchMouseStickOutputAxes
        {
            get => (int)Global.TouchMouseStickInf[device].outputStickDir;
            set
            {
                Global.TouchMouseStickInf[device].outputStickDir =
                    (TouchMouseStickInfo.OutputStickAxes)value;
            }
        }

        public double TouchMouseStickAntiDeadX
        {
            get => Global.TouchMouseStickInf[device].antiDeadX * 100.0;
            set => Global.TouchMouseStickInf[device].antiDeadX = value * 0.01;
        }

        public double TouchMouseStickAntiDeadY
        {
            get => Global.TouchMouseStickInf[device].antiDeadY * 100.0;
            set => Global.TouchMouseStickInf[device].antiDeadY = value * 0.01;
        }

        public int TouchMouseStickVertScale
        {
            get => Global.TouchMouseStickInf[device].vertScale;
            set => Global.TouchMouseStickInf[device].vertScale = value;
        }

        public bool TouchMouseStickMaxOutputEnabled
        {
            get => Global.TouchMouseStickInf[device].maxOutputEnabled;
            set
            {
                bool temp = Global.TouchMouseStickInf[device].maxOutputEnabled;
                if (temp == value) return;
                Global.TouchMouseStickInf[device].maxOutputEnabled = value;
                TouchMouseStickMaxOutputChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler TouchMouseStickMaxOutputChanged;

        public double TouchMouseStickMaxOutput
        {
            get => Global.TouchMouseStickInf[device].maxOutput;
            set => Global.TouchMouseStickInf[device].maxOutput = value;
        }

        public bool TouchMouseStickInvertX
        {
            get => (Global.TouchMouseStickInf[device].inverted & 1) == 1;
            set
            {
                if (value)
                {
                    Global.TouchMouseStickInf[device].inverted |= 1;
                }
                else
                {
                    uint temp = Global.TouchMouseStickInf[device].inverted;
                    Global.TouchMouseStickInf[device].inverted = (uint)(temp & ~1);
                }
            }
        }

        public bool TouchMouseStickInvertY
        {
            get => (Global.TouchMouseStickInf[device].inverted & 2) == 2;
            set
            {
                if (value)
                {
                    Global.TouchMouseStickInf[device].inverted |= 2;
                }
                else
                {
                    uint temp = Global.TouchMouseStickInf[device].inverted;
                    Global.TouchMouseStickInf[device].inverted = (uint)(temp & ~2);
                }
            }
        }

        public bool TouchMouseStickSmooth
        {
            get => Global.TouchMouseStickInf[device].UseSmoothing;
            set => Global.TouchMouseStickInf[device].UseSmoothing = value;
        }

        public double TouchMouseStickOneEuroMinCutoff
        {
            get => Global.TouchMouseStickInf[device].MinCutoff;
            set => Global.TouchMouseStickInf[device].MinCutoff = value;
        }

        public double TouchMouseStickOneEuroBeta
        {
            get => Global.TouchMouseStickInf[device].Beta;
            set => Global.TouchMouseStickInf[device].Beta = value;
        }

        private List<EnumChoiceSelection<StickOutCurve.Curve>> touchMStickOutputCurveOptions =
            new List<EnumChoiceSelection<StickOutCurve.Curve>>
            {
                new EnumChoiceSelection<StickOutCurve.Curve>("Linear", StickOutCurve.Curve.Linear),
                new EnumChoiceSelection<StickOutCurve.Curve>("Easeout Quad", StickOutCurve.Curve.EaseoutQuad),
                new EnumChoiceSelection<StickOutCurve.Curve>("Easeout Cubic", StickOutCurve.Curve.EaseoutCubic),
                new EnumChoiceSelection<StickOutCurve.Curve>("Enhanced Precision", StickOutCurve.Curve.EnhancedPrecision),
                new EnumChoiceSelection<StickOutCurve.Curve>("Quadratic", StickOutCurve.Curve.Quadratic),
                new EnumChoiceSelection<StickOutCurve.Curve>("Cubic", StickOutCurve.Curve.Cubic),
            };

        public List<EnumChoiceSelection<StickOutCurve.Curve>> TouchMouseStickOutputCurveOptions => touchMStickOutputCurveOptions;

        public StickOutCurve.Curve TouchMouseStickOutputCurve
        {
            get => Global.TouchMouseStickInf[device].outputCurve;
            set => Global.TouchMouseStickInf[device].outputCurve = value;
        }

        public bool TouchMouseStickTrackball
        {
            get => Global.TouchMouseStickInf[device].trackballMode;
            set => Global.TouchMouseStickInf[device].trackballMode = value;
        }

        public double TouchMouseStickTrackballFriction
        {
            get => Global.TouchMouseStickInf[device].trackballFriction;
            set
            {
                double temp = Global.TouchMouseStickInf[device].trackballFriction;
                if (temp == value) return;
                Global.TouchMouseStickInf[device].trackballFriction = value;
                TouchMouseStickTrackballFrictionChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler TouchMouseStickTrackballFrictionChanged;

        public double TouchMouseStickRotation
        {
            get => Global.TouchMouseStickInf[device].rotationRad * 180.0 / Math.PI;
            set => Global.TouchMouseStickInf[device].rotationRad = value * Math.PI / 180.0;
        }

        public bool GyroMouseTurns
        {
            get => Global.GyroTriggerTurns[device];
            set
            {
                Global.GyroTriggerTurns[device] = value;
                Switch2AimSetup?.Refresh();
            }
        }

        public int GyroSensitivity
        {
            get => Global.GyroSensitivity[device];
            set => Global.GyroSensitivity[device] = value;
        }

        public int GyroVertScale
        {
            get => Global.GyroSensVerticalScale[device];
            set => Global.GyroSensVerticalScale[device] = value;
        }

        public int GyroMouseEvalCondIndex
        {
            get => Global.getSATriggerCond(device) ? 0 : 1;
            set => Global.SetSaTriggerCond(device, value == 0 ? "and" : "or");
        }

        public int GyroMouseXAxis
        {
            get => Global.GyroMouseHorizontalAxis[device];
            set => Global.GyroMouseHorizontalAxis[device] = value;
        }

        public double GyroMouseMinThreshold
        {
            get => Global.GyroMouseInfo[device].minThreshold;
            set
            {
                double temp = Global.GyroMouseInfo[device].minThreshold;
                if (temp == value) return;
                Global.GyroMouseInfo[device].minThreshold = value;
            }
        }

        public bool GyroMouseInvertX
        {
            get => (Global.GyroInvert[device] & 2) == 2;
            set
            {
                if (value)
                {
                    Global.GyroInvert[device] |= 2;
                }
                else
                {
                    Global.GyroInvert[device] &= ~2;
                }
            }
        }

        public bool GyroMouseInvertY
        {
            get => (Global.GyroInvert[device] & 1) == 1;
            set
            {
                if (value)
                {
                    Global.GyroInvert[device] |= 1;
                }
                else
                {
                    Global.GyroInvert[device] &= ~1;
                }
            }
        }

        public bool GyroMouseSmooth
        {
            get => Global.GyroMouseInfo[device].enableSmoothing;
            set
            {
                GyroMouseInfo tempInfo = Global.GyroMouseInfo[device];
                if (tempInfo.enableSmoothing == value) return;

                Global.GyroMouseInfo[device].enableSmoothing = value;
                GyroMouseSmoothChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler GyroMouseSmoothChanged;

        private int gyroMouseSmoothMethodIndex;
        public int GyroMouseSmoothMethodIndex
        {
            get
            {
                return gyroMouseSmoothMethodIndex;
            }
            set
            {
                if (gyroMouseSmoothMethodIndex == value) return;

                GyroMouseInfo tempInfo = Global.GyroMouseInfo[device];
                switch (value)
                {
                    case 0:
                        tempInfo.ResetSmoothingMethods();
                        tempInfo.smoothingMethod = GyroMouseInfo.SmoothingMethod.OneEuro;
                        break;
                    case 1:
                        tempInfo.ResetSmoothingMethods();
                        tempInfo.smoothingMethod = GyroMouseInfo.SmoothingMethod.WeightedAverage;
                        break;
                    default:
                        break;
                }

                gyroMouseSmoothMethodIndex = value;
                GyroMouseSmoothMethodIndexChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler GyroMouseSmoothMethodIndexChanged;

        public Visibility GyroMouseWeightAvgPanelVisibility
        {
            get
            {
                Visibility result = Visibility.Collapsed;
                switch (Global.GyroMouseInfo[device].smoothingMethod)
                {
                    case GyroMouseInfo.SmoothingMethod.WeightedAverage:
                        result = Visibility.Visible;
                        break;
                    default:
                        break;
                }

                return result;
            }

        }
        public event EventHandler GyroMouseWeightAvgPanelVisibilityChanged;

        public Visibility GyroMouseOneEuroPanelVisibility
        {
            get
            {
                Visibility result = Visibility.Collapsed;
                switch(Global.GyroMouseInfo[device].smoothingMethod)
                {
                    case GyroMouseInfo.SmoothingMethod.OneEuro:
                    case GyroMouseInfo.SmoothingMethod.None:
                        result = Visibility.Visible;
                        break;
                    default:
                        break;
                }

                return result;
            }

        }
        public event EventHandler GyroMouseOneEuroPanelVisibilityChanged;

        public double GyroMouseSmoothWeight
        {
            get => Global.GyroMouseInfo[device].smoothingWeight;
            set => Global.GyroMouseInfo[device].smoothingWeight = value;
        }

        public double GyroMouseOneEuroMinCutoff
        {
            get => Global.GyroMouseInfo[device].MinCutoff;
            set => Global.GyroMouseInfo[device].MinCutoff = value;
        }

        public double GyroMouseOneEuroBeta
        {
            get => Global.GyroMouseInfo[device].Beta;
            set => Global.GyroMouseInfo[device].Beta = value;
        }



        private int gyroMouseStickSmoothMethodIndex;
        public int GyroMouseStickSmoothMethodIndex
        {
            get
            {
                return gyroMouseStickSmoothMethodIndex;
            }
            set
            {
                if (gyroMouseStickSmoothMethodIndex == value) return;

                GyroMouseStickInfo tempInfo = Global.GyroMouseStickInf[device];
                switch (value)
                {
                    case 0:
                        tempInfo.ResetSmoothingMethods();
                        tempInfo.smoothingMethod = GyroMouseStickInfo.SmoothingMethod.OneEuro;
                        break;
                    case 1:
                        tempInfo.ResetSmoothingMethods();
                        tempInfo.smoothingMethod = GyroMouseStickInfo.SmoothingMethod.WeightedAverage;
                        break;
                    default:
                        break;
                }

                gyroMouseStickSmoothMethodIndex = value;
                GyroMouseStickSmoothMethodIndexChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler GyroMouseStickSmoothMethodIndexChanged;

        public Visibility GyroMouseStickWeightAvgPanelVisibility
        {
            get
            {
                Visibility result = Visibility.Collapsed;
                switch (Global.GyroMouseStickInf[device].smoothingMethod)
                {
                    case GyroMouseStickInfo.SmoothingMethod.WeightedAverage:
                        result = Visibility.Visible;
                        break;
                    default:
                        break;
                }

                return result;
            }
        }
        public event EventHandler GyroMouseStickWeightAvgPanelVisibilityChanged;

        public Visibility GyroMouseStickOneEuroPanelVisibility
        {
            get
            {
                Visibility result = Visibility.Collapsed;
                switch (Global.GyroMouseStickInf[device].smoothingMethod)
                {
                    case GyroMouseStickInfo.SmoothingMethod.OneEuro:
                    case GyroMouseStickInfo.SmoothingMethod.None:
                        result = Visibility.Visible;
                        break;
                    default:
                        break;
                }

                return result;
            }
        }
        public event EventHandler GyroMouseStickOneEuroPanelVisibilityChanged;

        public double GyroMouseStickSmoothWeight
        {
            get => Global.GyroMouseStickInf[device].smoothWeight;
            set => Global.GyroMouseStickInf[device].smoothWeight = value;
        }

        public double GyroMouseStickOneEuroMinCutoff
        {
            get => Global.GyroMouseStickInf[device].MinCutoff;
            set => Global.GyroMouseStickInf[device].MinCutoff = value;
        }

        public double GyroMouseStickOneEuroBeta
        {
            get => Global.GyroMouseStickInf[device].Beta;
            set => Global.GyroMouseStickInf[device].Beta = value;
        }


        public int GyroMouseDeadZone
        {
            get => Global.GyroMouseDeadZone[device];
            set
            {
                Global.SetGyroMouseDeadZone(device, value, App.rootHub);

            }
        }

        public bool GyroMouseToggle
        {
            get => Global.GyroMouseToggle[device];
            set
            {
                Global.SetGyroMouseToggle(device, value, App.rootHub);
                Switch2AimSetup?.Refresh();
            }
        }

        public bool GyroMouseJitterCompensation
        {
            get => Global.GyroMouseInfo[device].jitterCompensation;
            set => Global.GyroMouseInfo[device].jitterCompensation = value;
        }

        public bool GyroMouseStickTurns
        {
            get => Global.GyroMouseStickTriggerTurns[device];
            set
            {
                Global.GyroMouseStickTriggerTurns[device] = value;
                Switch2AimSetup?.Refresh();
            }
        }

        public bool GyroMouseStickToggle
        {
            get => Global.GyroMouseStickToggle[device];
            set
            {
                Global.SetGyroMouseStickToggle(device, value, App.rootHub);
                Switch2AimSetup?.Refresh();
            }
        }

        public int GyroMouseStickDeadZone
        {
            get => Global.GyroMouseStickInf[device].deadZone;
            set => Global.GyroMouseStickInf[device].deadZone = value;
        }

        public int GyroMouseStickMaxZone
        {
            get => Global.GyroMouseStickInf[device].maxZone;
            set => Global.GyroMouseStickInf[device].maxZone = value;
        }

        public int GyroMouseStickOutputStick
        {
            get => (int)Global.GyroMouseStickInf[device].outputStick;
            set
            {
                Global.GyroMouseStickInf[device].outputStick =
                    (GyroMouseStickInfo.OutputStick)value;
            }
        }

        public int GyroMouseStickOutputAxes
        {
            get => (int)Global.GyroMouseStickInf[device].outputStickDir;
            set
            {
                Global.GyroMouseStickInf[device].outputStickDir =
                    (GyroMouseStickInfo.OutputStickAxes)value;
            }
        }

        public double GyroMouseStickAntiDeadX
        {
            get => Global.GyroMouseStickInf[device].antiDeadX * 100.0;
            set => Global.GyroMouseStickInf[device].antiDeadX = value * 0.01;
        }

        public double GyroMouseStickAntiDeadY
        {
            get => Global.GyroMouseStickInf[device].antiDeadY * 100.0;
            set => Global.GyroMouseStickInf[device].antiDeadY = value * 0.01;
        }

        public int GyroMouseStickVertScale
        {
            get => Global.GyroMouseStickInf[device].vertScale;
            set => Global.GyroMouseStickInf[device].vertScale = value;
        }

        public bool GyroMouseStickMaxOutputEnabled
        {
            get => Global.GyroMouseStickInf[device].maxOutputEnabled;
            set
            {
                bool temp = Global.GyroMouseStickInf[device].maxOutputEnabled;
                if (temp == value) return;
                Global.GyroMouseStickInf[device].maxOutputEnabled = value;
                GyroMouseStickMaxOutputChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler GyroMouseStickMaxOutputChanged;

        public double GyroMouseStickMaxOutput
        {
            get => Global.GyroMouseStickInf[device].maxOutput;
            set => Global.GyroMouseStickInf[device].maxOutput = value;
        }

        public int GyroMouseStickEvalCondIndex
        {
            get => Global.GetSAMouseStickTriggerCond(device) ? 0 : 1;
            set => Global.SetSaMouseStickTriggerCond(device, value == 0 ? "and" : "or");
        }

        public int GyroMouseStickXAxis
        {
            get => Global.GyroMouseStickHorizontalAxis[device];
            set => Global.GyroMouseStickHorizontalAxis[device] = value;
        }

        public bool GyroMouseStickInvertX
        {
            get => (Global.GyroMouseStickInf[device].inverted & 1) == 1;
            set
            {
                if (value)
                {
                    Global.GyroMouseStickInf[device].inverted |= 1;
                }
                else
                {
                    uint temp = Global.GyroMouseStickInf[device].inverted;
                    Global.GyroMouseStickInf[device].inverted = (uint)(temp & ~1);
                }
            }
        }

        public bool GyroMouseStickInvertY
        {
            get => (Global.GyroMouseStickInf[device].inverted & 2) == 2;
            set
            {
                if (value)
                {
                    Global.GyroMouseStickInf[device].inverted |= 2;
                }
                else
                {
                    uint temp = Global.GyroMouseStickInf[device].inverted;
                    Global.GyroMouseStickInf[device].inverted = (uint)(temp & ~2);
                }
            }
        }

        public bool GyroMouseStickJitterCompensation
        {
            get => Global.GyroMouseStickInf[device].jitterCompensation;
            set => Global.GyroMouseStickInf[device].jitterCompensation = value;
        }

        public bool GyroMouseStickSmooth
        {
            get => Global.GyroMouseStickInf[device].useSmoothing;
            set => Global.GyroMouseStickInf[device].useSmoothing = value;
        }

        public double GyroMousetickSmoothWeight
        {
            get => Global.GyroMouseStickInf[device].smoothWeight;
            set => Global.GyroMouseStickInf[device].smoothWeight = value;
        }

        private string touchDisInvertString = "None";
        public string TouchDisInvertString
        {
            get => touchDisInvertString;
            set
            {
                touchDisInvertString = value;
                TouchDisInvertStringChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler TouchDisInvertStringChanged;


        private string gyroControlsTrigDisplay = "Always On";
        public string GyroControlsTrigDisplay
        {
            get => gyroControlsTrigDisplay;
            set
            {
                gyroControlsTrigDisplay = value;
                GyroControlsTrigDisplayChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler GyroControlsTrigDisplayChanged;

        public bool GyroControlsTurns
        {
            get => Global.GyroControlsInf[device].triggerTurns;
            set => Global.GyroControlsInf[device].triggerTurns = value;
        }

        public int GyroControlsEvalCondIndex
        {
            get => Global.GyroControlsInf[device].triggerCond ? 0 : 1;
            set => Global.GyroControlsInf[device].triggerCond = value == 0 ? true : false;
        }

        public bool GyroControlsToggle
        {
            get => Global.GyroControlsInf[device].triggerToggle;
            set
            {
                Global.SetGyroControlsToggle(device, value, App.rootHub);
            }
        }


        private string gyroMouseTrigDisplay = "Always On";
        public string GyroMouseTrigDisplay
        {
            get => gyroMouseTrigDisplay;
            set
            {
                gyroMouseTrigDisplay = value;
                GyroMouseTrigDisplayChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler GyroMouseTrigDisplayChanged;

        private string gyroMouseStickTrigDisplay = "Always On";
        public string GyroMouseStickTrigDisplay
        {
            get => gyroMouseStickTrigDisplay;
            set
            {
                gyroMouseStickTrigDisplay = value;
                GyroMouseStickTrigDisplayChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public event EventHandler GyroMouseStickTrigDisplayChanged;

        private string gyroSwipeTrigDisplay = "Always On";
        public string GyroSwipeTrigDisplay
        {
            get => gyroSwipeTrigDisplay;
            set
            {
                gyroSwipeTrigDisplay = value;
                GyroSwipeTrigDisplayChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler GyroSwipeTrigDisplayChanged;

        public bool GyroSwipeTurns
        {
            get => Global.GyroSwipeInf[device].triggerTurns;
            set => Global.GyroSwipeInf[device].triggerTurns = value;
        }

        public int GyroSwipeEvalCondIndex
        {
            get => Global.GyroSwipeInf[device].triggerCond ? 0 : 1;
            set => Global.GyroSwipeInf[device].triggerCond =  value == 0 ? true : false;
        }

        public int GyroSwipeXAxis
        {
            get => (int)Global.GyroSwipeInf[device].xAxis;
            set => Global.GyroSwipeInf[device].xAxis = (GyroDirectionalSwipeInfo.XAxisSwipe)value;
        }

        public int GyroSwipeDeadZoneX
        {
            get => Global.GyroSwipeInf[device].deadzoneX;
            set
            {
                Global.GyroSwipeInf[device].deadzoneX = value;
            }
        }

        public int GyroSwipeDeadZoneY
        {
            get => Global.GyroSwipeInf[device].deadzoneY;
            set
            {
                Global.GyroSwipeInf[device].deadzoneY = value;
            }
        }

        public int GyroSwipeDelayTime
        {
            get => Global.GyroSwipeInf[device].delayTime;
            set
            {
                Global.GyroSwipeInf[device].delayTime = value;
            }
        }

        private PresetMenuHelper presetMenuUtil;
        public PresetMenuHelper PresetMenuUtil
        {
            get => presetMenuUtil;
        }

        public int DualSenseRumbleEmulationPerIndex
        {
            get
            {
                switch(Global.DualSenseRumbleEmulationMode[device])
                {
                    case DualSenseDevice.RumbleEmulationMode.Disabled: return 2;
                    case DualSenseDevice.RumbleEmulationMode.Legacy: return 1;
                    case DualSenseDevice.RumbleEmulationMode.Accurate: return 0;
                    default: return 0;
                }
            }
            set
            {
                DualSenseDevice.RumbleEmulationMode temp;
                switch(value)
                {
                    case 2: temp = DualSenseDevice.RumbleEmulationMode.Disabled; break;
                    case 1: temp = DualSenseDevice.RumbleEmulationMode.Legacy; break;
                    case 0: temp = DualSenseDevice.RumbleEmulationMode.Accurate; break;
                    default: temp = DualSenseDevice.RumbleEmulationMode.Accurate; break;
                }
                Global.DualSenseRumbleEmulationMode[device] = temp;
            }
        }

        public int DualSenseHapticPowerLevelPerIndex
        {
            get => Global.DualSenseHapticPowerLevel[device];
            set => Global.DualSenseHapticPowerLevel[device] = (byte)value;
        }

        public bool EnableGenericRumbleStrRescaleForDualSenseDevices
        {
            get => Global.UseGenericRumbleStrRescaleForDualSenses[device];
            set => Global.UseGenericRumbleStrRescaleForDualSenses[device] = value;
        }

        public bool DualSenseEnableSpeakerOutput
        {
            get => Global.DualSenseEnableSpeakerOutput[device];
            set => Global.DualSenseEnableSpeakerOutput[device] = value;
        }

        public bool DualSenseHeadsetOnlyAudio
        {
            get => Global.DualSenseHeadsetOnlyAudio[device];
            set => Global.DualSenseHeadsetOnlyAudio[device] = value;
        }

        public int ControllerAudioRoute
        {
            get => ControllerAudioRoutingPolicy.Selection(Global.DualSenseHeadsetOnlyAudio[device],
                Global.DualSenseFollowHeadphoneJack[device]);
            set
            {
                Global.DualSenseHeadsetOnlyAudio[device] = value == 1;
                Global.DualSenseFollowHeadphoneJack[device] = value == 2;
            }
        }

        private ObservableCollection<AudioEndpointChoice> audioCaptureEndpointChoices, audioSpeakerEndpointChoices;
        public ObservableCollection<AudioEndpointChoice> AudioCaptureEndpointChoices =>
            audioCaptureEndpointChoices ??= new(BuildAudioCaptureEndpointChoices());

        private List<AudioEndpointChoice> BuildAudioCaptureEndpointChoices()
        {
            ViiperOutDevice outputDevice = App.rootHub?
                .GetPlayStationFeatureOutput(device);
            return AudioEndpointChoiceCache.BuildControllerAudioChoices(
                DualSenseAudioCaptureEndpointId,
                outputDevice?.OutputType ??
                    Global.OutContType[device].Normalize(),
                outputDevice?.DirectSpeakerUsbipPort ?? -1);
        }

        public string DualSenseAudioCaptureEndpointId
        {
            get
            {
                string endpointId = Global.DualSenseAudioCaptureEndpointId[device] ?? string.Empty;
                return string.Equals(endpointId,
                    DualSenseAudioPassthrough.AutoDetectGameAudioEndpointId,
                    StringComparison.Ordinal) ? string.Empty : endpointId;
            }
            set
            {
                if (value == null) return; // A list refresh is not a user selection.
                string normalized = value ?? string.Empty;
                // A VIIPER controller endpoint is recreated with a new
                // Windows GUID whenever its virtual USB function is rebuilt.
                // Persist controller-audio intent, not that transient GUID.
                if (AudioEndpointChoiceCache.RenderEndpoints.Any(endpoint =>
                        endpoint.IsControllerAudio && string.Equals(
                            endpoint.EndpointId, normalized,
                            StringComparison.Ordinal)))
                {
                    normalized = string.Empty;
                }

                if (Global.DualSenseAudioCaptureEndpointId[device] == normalized)
                {
                    return;
                }

                Global.DualSenseAudioCaptureEndpointId[device] = normalized;
                AudioHapticsProfileSettings audioHaptics =
                    Global.store.audioHapticsSettings[device];
                if (audioHaptics?.StreamAppAudioToController == true)
                {
                    audioHaptics.StreamAppAudioToController = false;
                    audioHaptics.StreamAppAudioToHeadsetOnly = false;
                    RaiseAudioHapticsSpeakerOverrideStateChanged();
                }
            }
        }

        public bool AudioHapticsSpeakerOverrideActive =>
            Global.store.audioHapticsSettings[device]?.Enabled == true &&
            Global.store.audioHapticsSettings[device]?.Source ==
                AudioHapticsSourceKind.AppSession &&
            Global.store.audioHapticsSettings[device]
                .StreamAppAudioToController;

        public event EventHandler AudioHapticsSpeakerOverrideActiveChanged;

        public void RaiseAudioHapticsSpeakerOverrideStateChanged() =>
            AudioHapticsSpeakerOverrideActiveChanged?.Invoke(this,
                EventArgs.Empty);

        public ObservableCollection<AudioEndpointChoice> AudioSpeakerEndpointChoices =>
            audioSpeakerEndpointChoices ??= new(BuildAudioSpeakerEndpointChoices());

        private List<AudioEndpointChoice> BuildAudioSpeakerEndpointChoices()
        {
            var choices = new List<AudioEndpointChoice>()
            {
                new AudioEndpointChoice(global::DS4Windows.UiText.Get("Auto-detect controller speaker"), string.Empty),
            };

            foreach (AudioEndpointSnapshot endpoint in
                AudioEndpointChoiceCache.RenderEndpoints)
            {
                choices.Add(new AudioEndpointChoice(endpoint.Name,
                    endpoint.EndpointId));
            }

            string savedEndpointId = DualSenseAudioSpeakerEndpointId;
            if (!string.IsNullOrEmpty(savedEndpointId) && !choices.Exists(item => item.EndpointId == savedEndpointId))
            {
                choices.Add(new AudioEndpointChoice(global::DS4Windows.UiText.Get("Saved speaker endpoint (not currently available)"), savedEndpointId));
            }

            return choices;
        }

        public string DualSenseAudioSpeakerEndpointId
        {
            get => Global.DualSenseAudioSpeakerEndpointId[device] ?? string.Empty;
            set { if (value != null) Global.DualSenseAudioSpeakerEndpointId[device] = value; }
        }

        public bool DualSenseEnableMicrophonePassthrough
        {
            get => Global.DualSenseEnableMicrophonePassthrough[device];
            set
            {
                if (Global.DualSenseEnableMicrophonePassthrough[device] == value)
                {
                    return;
                }

                Global.DualSenseEnableMicrophonePassthrough[device] = value;
                RaiseControllerMicrophoneUiStateChanged();
            }
        }

        private void RaiseControllerMicrophoneUiStateChanged()
        {
            CanChangeControllerMicrophoneInputChanged?.Invoke(this,
                EventArgs.Empty);
            ControllerMicrophoneLevelControlsEnabledChanged?.Invoke(this,
                EventArgs.Empty);
            ControllerMicrophoneAvailabilityTextChanged?.Invoke(this,
                EventArgs.Empty);
            ShowControllerMicrophoneAvailabilityMessageChanged?.Invoke(this,
                EventArgs.Empty);
        }

        public List<AudioEndpointChoice> MicrophoneCaptureEndpointChoices
        {
            get
            {
                var choices = new List<AudioEndpointChoice>()
                {
                    new AudioEndpointChoice(global::DS4Windows.UiText.Get("Auto-detect controller microphone"), string.Empty),
                };

                foreach (AudioEndpointSnapshot endpoint in
                    AudioEndpointChoiceCache.CaptureEndpoints)
                {
                    choices.Add(new AudioEndpointChoice(endpoint.Name,
                        endpoint.EndpointId));
                }

                string savedEndpointId = DualSenseMicrophoneCaptureEndpointId;
                if (!string.IsNullOrEmpty(savedEndpointId) && !choices.Exists(item => item.EndpointId == savedEndpointId))
                {
                    choices.Add(new AudioEndpointChoice(global::DS4Windows.UiText.Get("Saved microphone endpoint (not currently available)"), savedEndpointId));
                }

                return choices;
            }
        }

        public string DualSenseMicrophoneCaptureEndpointId
        {
            get => Global.DualSenseMicrophoneCaptureEndpointId[device];
            set => Global.DualSenseMicrophoneCaptureEndpointId[device] = value ?? string.Empty;
        }

        public List<AudioEndpointChoice> MicrophoneOutputEndpointChoices
        {
            get
            {
                var choices = new List<AudioEndpointChoice>()
                {
                    new AudioEndpointChoice(global::DS4Windows.UiText.Get("Select virtual audio device"), string.Empty),
                };

                foreach (AudioEndpointSnapshot endpoint in
                    AudioEndpointChoiceCache.RenderEndpoints)
                {
                    if (!endpoint.IsControllerAudio)
                    {
                        choices.Add(new AudioEndpointChoice(endpoint.Name,
                            endpoint.EndpointId));
                    }
                }

                string savedEndpointId = DualSenseMicrophoneOutputEndpointId;
                if (!string.IsNullOrEmpty(savedEndpointId) && !choices.Exists(item => item.EndpointId == savedEndpointId))
                {
                    choices.Add(new AudioEndpointChoice(global::DS4Windows.UiText.Get("Saved virtual audio device (not currently available)"), savedEndpointId));
                }

                return choices;
            }
        }

        public string DualSenseMicrophoneOutputEndpointId
        {
            get => Global.DualSenseMicrophoneOutputEndpointId[device];
            set => Global.DualSenseMicrophoneOutputEndpointId[device] = value ?? string.Empty;
        }

        public int DualSenseSpeakerVolume
        {
            get => Global.DualSenseSpeakerVolume[device];
            set => Global.DualSenseSpeakerVolume[device] = (byte)Math.Clamp(value, 0, 255);
        }

        public int DualSenseSpeakerCompressionIndex
        {
            get => Global.DualSenseSpeakerCompression[device];
            set
            {
                byte clamped = (byte)Math.Clamp(value,
                    (int)DualSenseSpeakerCompression.Off,
                    (int)DualSenseSpeakerCompression.Strong);
                if (Global.DualSenseSpeakerCompression[device] == clamped)
                {
                    return;
                }

                Global.DualSenseSpeakerCompression[device] = clamped;
                DualSenseSpeakerCompressionIndexChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler DualSenseSpeakerCompressionIndexChanged;

        public int DualSenseSpeakerBassBoost
        {
            get => Global.DualSenseSpeakerBassBoost[device];
            set
            {
                byte clamped = (byte)Math.Clamp(value, 0,
                    DualSenseSpeakerProcessor.MaximumBassBoostDb);
                if (Global.DualSenseSpeakerBassBoost[device] == clamped)
                {
                    return;
                }

                Global.DualSenseSpeakerBassBoost[device] = clamped;
                DualSenseSpeakerBassBoostChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler DualSenseSpeakerBassBoostChanged;

        public int DualSenseHeadphoneVolume
        {
            get => Global.DualSenseHeadphoneVolume[device];
            set => Global.DualSenseHeadphoneVolume[device] = (byte)Math.Clamp(value, 0, 255);
        }

        public int DualSenseMicrophoneVolume
        {
            get => Global.DualSenseMicrophoneVolume[device];
            set => Global.DualSenseMicrophoneVolume[device] = (byte)Math.Clamp(value, 0, 255);
        }

        public int DualSenseMicrophoneNoiseSuppressionIndex
        {
            get => Global.DualSenseMicrophoneNoiseSuppression[device];
            set => Global.DualSenseMicrophoneNoiseSuppression[device] =
                (byte)Math.Clamp(value, 0,
                    (int)DualSenseMicrophoneNoiseSuppression.NvidiaAi);
        }

        public bool NvidiaNoiseSuppressionAvailable =>
            NvidiaAudioNoiseSuppressor.IsRuntimeInstalled;

        public string NvidiaNoiseSuppressionAvailability =>
            NvidiaAudioNoiseSuppressor.RuntimeAvailability;

        public bool InverseRumbleMotors
        {
            get => Global.InverseRumbleMotors[device];
            set => Global.InverseRumbleMotors[device] = value;
        }

        public bool MapXboxImpulseTriggers
        {
            get => System.Threading.Volatile.Read(ref Global.MapXboxImpulseTriggers[device]);
            set
            {
                System.Threading.Volatile.Write(ref Global.MapXboxImpulseTriggers[device], value);
                QueueXboxFeedbackPolicyRefresh();
                MapXboxImpulseTriggersChanged?.Invoke(this, EventArgs.Empty);
                Switch2MapXboxImpulseTriggersToHdRumbleChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler MapXboxImpulseTriggersChanged;

        // Compatibility alias for callers using the original Nintendo option.
        public bool Switch2MapXboxImpulseTriggersToHdRumble
        {
            get => MapXboxImpulseTriggers;
            set => MapXboxImpulseTriggers = value;
        }
        public event EventHandler Switch2MapXboxImpulseTriggersToHdRumbleChanged;

        public bool XboxImpulseToAdaptiveTriggers
        {
            get => System.Threading.Volatile.Read(ref Global.XboxImpulseToAdaptiveTriggers[device]);
            set
            {
                System.Threading.Volatile.Write(ref Global.XboxImpulseToAdaptiveTriggers[device], value);
                QueueXboxFeedbackPolicyRefresh();
                XboxImpulseToAdaptiveTriggersChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler XboxImpulseToAdaptiveTriggersChanged;

        public bool Switch2XboxImpulseDynamicFrequency
        {
            get => Global.Switch2XboxImpulseDynamicFrequency[device];
            set => Global.Switch2XboxImpulseDynamicFrequency[device] = value;
        }

        public int Switch2XboxImpulseFrequency
        {
            get => Global.Switch2XboxImpulseFrequency[device];
            set => Global.Switch2XboxImpulseFrequency[device] =
                Math.Max(Switch2HdRumbleImpulseTuning.MinimumLevel,
                    Math.Min(Switch2HdRumbleImpulseTuning.MaximumLevel,
                        value));
        }

        public int Switch2XboxImpulseStrength
        {
            get => Global.Switch2XboxImpulseStrength[device];
            set => Global.Switch2XboxImpulseStrength[device] =
                Math.Max(Switch2HdRumbleImpulseTuning.MinimumLevel,
                    Math.Min(Switch2HdRumbleImpulseTuning.MaximumLevel,
                        value));
        }

        public bool Switch2XboxBodyRumbleMode
        {
            get => Global.Switch2XboxBodyRumbleMode[device];
            set => Global.Switch2XboxBodyRumbleMode[device] = value;
        }

        public int Switch2XboxBodyRumbleFrequency
        {
            get => Global.Switch2XboxBodyRumbleFrequency[device];
            set => Global.Switch2XboxBodyRumbleFrequency[device] =
                Math.Max(
                    Switch2HdRumbleBodyTuning.MinimumXboxFrequencyLevel,
                    Math.Min(
                        Switch2HdRumbleBodyTuning.MaximumXboxFrequencyLevel,
                        value));
        }

        public int Switch2RumbleDelayMilliseconds
        {
            get => Global.Switch2RumbleDelayMilliseconds[device];
            set => Global.Switch2RumbleDelayMilliseconds[device] =
                Switch2RumbleDelay.Normalize(value);
        }

        public bool Switch2DualSenseAudioHapticsEnabled
        {
            get => Global.Switch2DualSenseAudioHapticsEnabled[device];
            set
            {
                System.Threading.Volatile.Write(ref Global.
                    Switch2DualSenseAudioHapticsEnabled[device], value);
                RefreshSwitch2DualSenseConversionPolicy();
            }
        }

        public bool Switch2DualSenseAdaptiveTriggersEnabled
        {
            get => Global.Switch2DualSenseAdaptiveTriggersEnabled[device];
            set
            {
                System.Threading.Volatile.Write(ref Global.
                    Switch2DualSenseAdaptiveTriggersEnabled[device], value);
                RefreshSwitch2DualSenseConversionPolicy();
            }
        }

        private void RefreshSwitch2DualSenseConversionPolicy()
        {
            ControlService hub = App.rootHub;
            if (hub != null && device >= 0 && device < hub.outputDevices.Length)
            {
                (hub.outputDevices[device] as ViiperOutDevice)?.
                    RefreshSwitch2DualSenseConversionPolicy(device);
            }
        }

        private void QueueXboxFeedbackPolicyRefresh()
        {
            ControlService hub = App.rootHub;
            if (hub != null && device >= 0 && device < hub.outputDevices.Length)
                (hub.outputDevices[device] as ViiperOutDevice)?.QueueXboxFeedbackPolicyRefresh(device);
        }

        public bool Switch2MagnetometerYawAssistEnabled
        {
            get => Global.Switch2MagnetometerYawAssistEnabled[device];
            set => Global.Switch2MagnetometerYawAssistEnabled[device] = value;
        }

        public double Switch2VirtualGyroSoftDeadzone
        {
            get => Global.Switch2VirtualGyroSoftDeadzone[device];
            set => Global.Switch2VirtualGyroSoftDeadzone[device] =
                Switch2MotionSoftDeadzone.Normalize(value);
        }

        public double Switch2GyroMouseStickAssistSensitivity
        {
            get => Global.Switch2GyroMouseStickAssistSensitivity[device];
            set => Global.Switch2GyroMouseStickAssistSensitivity[device] =
                Switch2StickAssistProfileLane.NormalizeSensitivity(value);
        }

        public double Switch2LeftStickMouseSensitivity
        {
            get => Global.Switch2LeftStickMouseSensitivity[device];
            set => Global.Switch2LeftStickMouseSensitivity[device] =
                Switch2MappedStickMouseSensitivity.Normalize(value);
        }

        public double Switch2RightStickMouseSensitivity
        {
            get => Global.Switch2RightStickMouseSensitivity[device];
            set => Global.Switch2RightStickMouseSensitivity[device] =
                Switch2MappedStickMouseSensitivity.Normalize(value);
        }

        public bool Switch2HighRateMousePresentation
        {
            get => Global.Switch2HighRateMousePresentation[device];
            set => Global.Switch2HighRateMousePresentation[device] = value;
        }

        public bool Switch2ConnectionHapticEnabled
        {
            get => Global.Switch2ConnectionHapticEnabled[device];
            set => Global.Switch2ConnectionHapticEnabled[device] = value;
        }

        public int Switch2AutoDisconnectModeIndex
        {
            get
            {
                Switch2AutoDisconnectMode mode = Global.
                    Switch2AutoDisconnectMode[device];
                if (mode == Switch2AutoDisconnectMode.LegacyProfile)
                {
                    return Global.IdleDisconnectTimeout[device] > 0 ? 1 : 0;
                }
                return mode switch
                {
                    Switch2AutoDisconnectMode.Inactive => 1,
                    Switch2AutoDisconnectMode.Absolute => 2,
                    _ => 0,
                };
            }
            set
            {
                if (Global.Switch2AutoDisconnectMode[device] ==
                        Switch2AutoDisconnectMode.LegacyProfile &&
                    Global.Switch2AutoDisconnectTimeoutSeconds[device] == 0 &&
                    Global.IdleDisconnectTimeout[device] > 0)
                {
                    Global.Switch2AutoDisconnectTimeoutSeconds[device] =
                        Global.IdleDisconnectTimeout[device];
                }
                Global.Switch2AutoDisconnectMode[device] = value switch
                {
                    1 => Switch2AutoDisconnectMode.Inactive,
                    2 => Switch2AutoDisconnectMode.Absolute,
                    _ => Switch2AutoDisconnectMode.Off,
                };
            }
        }

        public int Switch2AutoDisconnectDays
        {
            get
            {
                GetSwitch2AutoDisconnectComponents(out long days, out _,
                    out _);
                return (int)Math.Min(int.MaxValue, days);
            }
            set
            {
                GetSwitch2AutoDisconnectComponents(out _, out int hours,
                    out int minutes);
                SetSwitch2AutoDisconnectComponents(Math.Max(0, value),
                    hours, minutes);
            }
        }

        public int Switch2AutoDisconnectHours
        {
            get
            {
                GetSwitch2AutoDisconnectComponents(out _, out int hours,
                    out _);
                return hours;
            }
            set
            {
                GetSwitch2AutoDisconnectComponents(out long days, out _,
                    out int minutes);
                SetSwitch2AutoDisconnectComponents(days,
                    Math.Clamp(value, 0, 23), minutes);
            }
        }

        public int Switch2AutoDisconnectMinutes
        {
            get
            {
                GetSwitch2AutoDisconnectComponents(out _, out _,
                    out int minutes);
                return minutes;
            }
            set
            {
                GetSwitch2AutoDisconnectComponents(out long days,
                    out int hours, out _);
                SetSwitch2AutoDisconnectComponents(days, hours,
                    Math.Clamp(value, 0, 59));
            }
        }

        private long GetSwitch2AutoDisconnectTimeoutSeconds()
        {
            if (Global.Switch2AutoDisconnectMode[device] ==
                Switch2AutoDisconnectMode.LegacyProfile)
            {
                return Math.Max(0, Global.IdleDisconnectTimeout[device]);
            }
            return Switch2AutoDisconnectPolicyResolver.
                NormalizeTimeoutSeconds(
                    Global.Switch2AutoDisconnectTimeoutSeconds[device]);
        }

        private void GetSwitch2AutoDisconnectComponents(out long days,
            out int hours, out int minutes) =>
            Switch2AutoDisconnectPolicyResolver.DecomposeTimeoutSeconds(
                GetSwitch2AutoDisconnectTimeoutSeconds(), out days,
                out hours, out minutes);

        private void SetSwitch2AutoDisconnectComponents(long days,
            int hours, int minutes)
        {
            if (Global.Switch2AutoDisconnectMode[device] ==
                Switch2AutoDisconnectMode.LegacyProfile)
            {
                Global.Switch2AutoDisconnectMode[device] =
                    Global.IdleDisconnectTimeout[device] > 0 ?
                        Switch2AutoDisconnectMode.Inactive :
                        Switch2AutoDisconnectMode.Off;
            }
            Global.Switch2AutoDisconnectTimeoutSeconds[device] =
                Switch2AutoDisconnectPolicyResolver.ComposeTimeoutSeconds(
                    days, hours, minutes);
        }

        public int Switch2CemuhookYawSensitivity
        {
            get => Global.Switch2CemuhookYawSensitivity[device];
            set => Global.Switch2CemuhookYawSensitivity[device] =
                Switch2CemuhookYawPolicy.NormalizeLevel(value);
        }

        public bool Switch2HorizonStabilizationEnabled
        {
            get => Global.Switch2HorizonStabilizationEnabled[device];
            set => Global.Switch2HorizonStabilizationEnabled[device] = value;
        }

        public Switch2DualGyroEditorViewModel Switch2DualGyroEditor { get; }

        public event EventHandler JoyConPresentationChanged;

        public int Switch2JoyConStandaloneHoldModeIndex
        {
            get => Global.Switch2JoyConStandaloneHoldMode[device] ==
                Switch2JoyConHoldMode.Horizontal ? 1 : 0;
            set
            {
                var mode = value == 1 ? Switch2JoyConHoldMode.Horizontal : Switch2JoyConHoldMode.Vertical;
                if (Global.Switch2JoyConStandaloneHoldMode[device] == mode) return;
                Global.Switch2JoyConStandaloneHoldMode[device] = mode;
                JoyConPresentationChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public int Switch2FaceButtonLayoutIndex
        {
            get => Global.Switch2FaceButtonLayout[device] ==
                Switch2FaceButtonLayout.Nintendo ? 1 : 0;
            set
            {
                var layout = value == 1 ? Switch2FaceButtonLayout.Nintendo : Switch2FaceButtonLayout.Xbox;
                if (Global.Switch2FaceButtonLayout[device] == layout) return;
                Global.Switch2FaceButtonLayout[device] = layout;
                JoyConPresentationChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public bool Switch2JoyConIrMouseEnabled
        {
            get => Global.Switch2JoyConIrMouseEnabled[device];
            set => Global.Switch2JoyConIrMouseEnabled[device] = value;
        }

        public int Switch2JoyConIrMouseSourceIndex
        {
            get => Global.Switch2JoyConIrMouseSource[device] switch
            {
                Switch2IrMouseSource.Left => 1,
                Switch2IrMouseSource.Right => 2,
                Switch2IrMouseSource.Both => 3,
                _ => 0,
            };
            set => Global.Switch2JoyConIrMouseSource[device] = value switch
            {
                1 => Switch2IrMouseSource.Left,
                2 => Switch2IrMouseSource.Right,
                3 => Switch2IrMouseSource.Both,
                _ => Switch2IrMouseSource.Auto,
            };
        }

        public int Switch2JoyConIrMouseScrollModeIndex
        {
            get => Global.Switch2JoyConIrMouseScrollMode[device] ==
                Switch2IrMouseScrollMode.FourWay ? 1 : 0;
            set => Global.Switch2JoyConIrMouseScrollMode[device] = value == 1 ?
                Switch2IrMouseScrollMode.FourWay :
                Switch2IrMouseScrollMode.Vertical;
        }

        public int Switch2LeftStickScrollActivationModeIndex
        {
            get => Global.Switch2LeftStickScrollActivationMode[device] ==
                Switch2StickScrollActivationMode.Tap ? 1 : 0;
            set => Global.Switch2LeftStickScrollActivationMode[device] =
                value == 1 ? Switch2StickScrollActivationMode.Tap :
                    Switch2StickScrollActivationMode.Hold;
        }

        public int Switch2RightStickScrollActivationModeIndex
        {
            get => Global.Switch2RightStickScrollActivationMode[device] ==
                Switch2StickScrollActivationMode.Tap ? 1 : 0;
            set => Global.Switch2RightStickScrollActivationMode[device] =
                value == 1 ? Switch2StickScrollActivationMode.Tap :
                    Switch2StickScrollActivationMode.Hold;
        }

        public int Switch2LeftStickUpActivationModeIndex
        {
            get => ToSwitch2StickDirectionActivationModeIndex(
                Global.Switch2LeftStickUpActivationMode[device]);
            set => Global.Switch2LeftStickUpActivationMode[device] =
                FromSwitch2StickDirectionActivationModeIndex(value);
        }

        public int Switch2LeftStickDownActivationModeIndex
        {
            get => ToSwitch2StickDirectionActivationModeIndex(
                Global.Switch2LeftStickDownActivationMode[device]);
            set => Global.Switch2LeftStickDownActivationMode[device] =
                FromSwitch2StickDirectionActivationModeIndex(value);
        }

        public int Switch2LeftStickLeftActivationModeIndex
        {
            get => ToSwitch2StickDirectionActivationModeIndex(
                Global.Switch2LeftStickLeftActivationMode[device]);
            set => Global.Switch2LeftStickLeftActivationMode[device] =
                FromSwitch2StickDirectionActivationModeIndex(value);
        }

        public int Switch2LeftStickRightActivationModeIndex
        {
            get => ToSwitch2StickDirectionActivationModeIndex(
                Global.Switch2LeftStickRightActivationMode[device]);
            set => Global.Switch2LeftStickRightActivationMode[device] =
                FromSwitch2StickDirectionActivationModeIndex(value);
        }

        public int Switch2RightStickUpActivationModeIndex
        {
            get => ToSwitch2StickDirectionActivationModeIndex(
                Global.Switch2RightStickUpActivationMode[device]);
            set => Global.Switch2RightStickUpActivationMode[device] =
                FromSwitch2StickDirectionActivationModeIndex(value);
        }

        public int Switch2RightStickDownActivationModeIndex
        {
            get => ToSwitch2StickDirectionActivationModeIndex(
                Global.Switch2RightStickDownActivationMode[device]);
            set => Global.Switch2RightStickDownActivationMode[device] =
                FromSwitch2StickDirectionActivationModeIndex(value);
        }

        public int Switch2RightStickLeftActivationModeIndex
        {
            get => ToSwitch2StickDirectionActivationModeIndex(
                Global.Switch2RightStickLeftActivationMode[device]);
            set => Global.Switch2RightStickLeftActivationMode[device] =
                FromSwitch2StickDirectionActivationModeIndex(value);
        }

        public int Switch2RightStickRightActivationModeIndex
        {
            get => ToSwitch2StickDirectionActivationModeIndex(
                Global.Switch2RightStickRightActivationMode[device]);
            set => Global.Switch2RightStickRightActivationMode[device] =
                FromSwitch2StickDirectionActivationModeIndex(value);
        }

        public int Switch2JoyConLeftIrMouseActivationThresholdIndex
        {
            get => ToSwitch2IrActivationThresholdIndex(
                Global.Switch2JoyConLeftIrMouseActivationThreshold[device]);
            set => Global.Switch2JoyConLeftIrMouseActivationThreshold[device] =
                FromSwitch2IrActivationThresholdIndex(value);
        }

        public double Switch2JoyConLeftIrMouseSensitivity
        {
            get => Global.Switch2JoyConLeftIrMouseSensitivity[device];
            set => Global.Switch2JoyConLeftIrMouseSensitivity[device] =
                NormalizeSwitch2IrMouseSensitivity(value);
        }

        public int Switch2JoyConRightIrMouseActivationThresholdIndex
        {
            get => ToSwitch2IrActivationThresholdIndex(
                Global.Switch2JoyConRightIrMouseActivationThreshold[device]);
            set => Global.Switch2JoyConRightIrMouseActivationThreshold[device] =
                FromSwitch2IrActivationThresholdIndex(value);
        }

        public double Switch2JoyConRightIrMouseSensitivity
        {
            get => Global.Switch2JoyConRightIrMouseSensitivity[device];
            set => Global.Switch2JoyConRightIrMouseSensitivity[device] =
                NormalizeSwitch2IrMouseSensitivity(value);
        }

        public IReadOnlyList<Switch2IrGyroButtonChoice>
            Switch2JoyConLeftIrGyroDeadzoneButtonChoices { get; private set; }

        public IReadOnlyList<Switch2IrGyroButtonChoice>
            Switch2JoyConLeftIrGyroDampeningButtonChoices { get; private set; }

        public IReadOnlyList<Switch2IrGyroButtonChoice>
            Switch2JoyConRightIrGyroDeadzoneButtonChoices { get; private set; }

        public IReadOnlyList<Switch2IrGyroButtonChoice>
            Switch2JoyConRightIrGyroDampeningButtonChoices { get; private set; }

        public Switch2GyroTriggerTuningEditorViewModel
            Switch2GyroTriggerEditor { get; }

        public Switch2GyroLockEditorViewModel Switch2GyroLockEditor { get; }

        public Switch2ModeShiftEditorViewModel Switch2ModeShiftEditor
        {
            get;
        }

        public double Switch2JoyConLeftIrGyroDeadzoneAmount
        {
            get => GetIrGyroTuning(left: true).DeadzoneAmount;
            set => UpdateIrGyroTuning(left: true, deadzoneAmount: value);
        }

        public int Switch2JoyConLeftIrGyroPauseAfterPressedMilliseconds
        {
            get => GetIrGyroTuning(left: true).
                PauseAfterPressedMilliseconds;
            set => UpdateIrGyroTuning(left: true,
                pauseAfterPressedMilliseconds: value);
        }

        public int Switch2JoyConLeftIrGyroPauseAfterReleasedMilliseconds
        {
            get => GetIrGyroTuning(left: true).
                PauseAfterReleasedMilliseconds;
            set => UpdateIrGyroTuning(left: true,
                pauseAfterReleasedMilliseconds: value);
        }

        public int Switch2JoyConLeftIrGyroDeadzoneEffectAfterReleasedMilliseconds
        {
            get => GetIrGyroTuning(left: true).
                DeadzoneEffectAfterReleasedMilliseconds;
            set => UpdateIrGyroTuning(left: true,
                deadzoneEffectAfterReleasedMilliseconds: value);
        }

        public double Switch2JoyConLeftIrGyroDampeningAmountPercent
        {
            get => GetIrGyroTuning(left: true).DampeningAmountPercent;
            set => UpdateIrGyroTuning(left: true,
                dampeningAmountPercent: value);
        }

        public int Switch2JoyConLeftIrGyroDampeningEffectAfterReleasedMilliseconds
        {
            get => GetIrGyroTuning(left: true).
                DampeningEffectAfterReleasedMilliseconds;
            set => UpdateIrGyroTuning(left: true,
                dampeningEffectAfterReleasedMilliseconds: value);
        }

        public double Switch2JoyConRightIrGyroDeadzoneAmount
        {
            get => GetIrGyroTuning(left: false).DeadzoneAmount;
            set => UpdateIrGyroTuning(left: false, deadzoneAmount: value);
        }

        public int Switch2JoyConRightIrGyroPauseAfterPressedMilliseconds
        {
            get => GetIrGyroTuning(left: false).
                PauseAfterPressedMilliseconds;
            set => UpdateIrGyroTuning(left: false,
                pauseAfterPressedMilliseconds: value);
        }

        public int Switch2JoyConRightIrGyroPauseAfterReleasedMilliseconds
        {
            get => GetIrGyroTuning(left: false).
                PauseAfterReleasedMilliseconds;
            set => UpdateIrGyroTuning(left: false,
                pauseAfterReleasedMilliseconds: value);
        }

        public int Switch2JoyConRightIrGyroDeadzoneEffectAfterReleasedMilliseconds
        {
            get => GetIrGyroTuning(left: false).
                DeadzoneEffectAfterReleasedMilliseconds;
            set => UpdateIrGyroTuning(left: false,
                deadzoneEffectAfterReleasedMilliseconds: value);
        }

        public double Switch2JoyConRightIrGyroDampeningAmountPercent
        {
            get => GetIrGyroTuning(left: false).DampeningAmountPercent;
            set => UpdateIrGyroTuning(left: false,
                dampeningAmountPercent: value);
        }

        public int Switch2JoyConRightIrGyroDampeningEffectAfterReleasedMilliseconds
        {
            get => GetIrGyroTuning(left: false).
                DampeningEffectAfterReleasedMilliseconds;
            set => UpdateIrGyroTuning(left: false,
                dampeningEffectAfterReleasedMilliseconds: value);
        }

        private Switch2IrGyroTuning GetIrGyroTuning(bool left) => left ?
            Global.Switch2JoyConLeftIrGyroTuning[device] :
            Global.Switch2JoyConRightIrGyroTuning[device];

        private void UpdateIrGyroTuning(bool left,
            Switch2JoyConProfileButton? deadzoneButtons = null,
            double? deadzoneAmount = null,
            int? pauseAfterPressedMilliseconds = null,
            int? pauseAfterReleasedMilliseconds = null,
            int? deadzoneEffectAfterReleasedMilliseconds = null,
            Switch2JoyConProfileButton? dampeningButtons = null,
            double? dampeningAmountPercent = null,
            int? dampeningEffectAfterReleasedMilliseconds = null)
        {
            Switch2IrGyroTuning current = GetIrGyroTuning(left);
            Switch2IrGyroTuning next = Switch2IrGyroTuning.Normalize(new(
                deadzoneButtons ?? current.DeadzoneButtons,
                deadzoneAmount ?? current.DeadzoneAmount,
                pauseAfterPressedMilliseconds ??
                    current.PauseAfterPressedMilliseconds,
                pauseAfterReleasedMilliseconds ??
                    current.PauseAfterReleasedMilliseconds,
                deadzoneEffectAfterReleasedMilliseconds ??
                    current.DeadzoneEffectAfterReleasedMilliseconds,
                dampeningButtons ?? current.DampeningButtons,
                dampeningAmountPercent ?? current.DampeningAmountPercent,
                dampeningEffectAfterReleasedMilliseconds ??
                    current.DampeningEffectAfterReleasedMilliseconds));
            if (left)
            {
                Global.Switch2JoyConLeftIrGyroTuning[device] = next;
            }
            else
            {
                Global.Switch2JoyConRightIrGyroTuning[device] = next;
            }
        }

        private void UpdateIrGyroButton(bool left, bool deadzone,
            Switch2JoyConProfileButton button, bool selected)
        {
            Switch2IrGyroTuning current = GetIrGyroTuning(left);
            Switch2JoyConProfileButton mask = deadzone ?
                current.DeadzoneButtons : current.DampeningButtons;
            mask = selected ? mask | button : mask & ~button;
            if (deadzone)
            {
                UpdateIrGyroTuning(left, deadzoneButtons: mask);
            }
            else
            {
                UpdateIrGyroTuning(left, dampeningButtons: mask);
            }
        }

        private IReadOnlyList<Switch2IrGyroButtonChoice>
            CreateIrGyroButtonChoices(bool left, bool deadzone)
        {
            Switch2IrGyroTuning tuning = GetIrGyroTuning(left);
            Switch2JoyConProfileButton selected = deadzone ?
                tuning.DeadzoneButtons : tuning.DampeningButtons;
            var result = new List<Switch2IrGyroButtonChoice>(
                switch2IrGyroButtonChoices.Length);
            foreach ((Switch2JoyConProfileButton button, string label) in
                switch2IrGyroButtonChoices)
            {
                result.Add(new Switch2IrGyroButtonChoice(button, label,
                    (selected & button) != 0,
                    (changedButton, isSelected) => UpdateIrGyroButton(left,
                        deadzone, changedButton, isSelected)));
            }
            return result;
        }

        private static int ToSwitch2IrActivationThresholdIndex(
            Switch2IrActivationThreshold value) => value switch
            {
                Switch2IrActivationThreshold.Strict => 0,
                Switch2IrActivationThreshold.Relaxed => 2,
                _ => 1,
            };

        private static Switch2IrActivationThreshold
            FromSwitch2IrActivationThresholdIndex(int value) => value switch
            {
                0 => Switch2IrActivationThreshold.Strict,
                2 => Switch2IrActivationThreshold.Relaxed,
                _ => Switch2IrActivationThreshold.Balanced,
            };

        private static int ToSwitch2StickDirectionActivationModeIndex(
            Switch2StickDirectionActivationMode value) =>
                value == Switch2StickDirectionActivationMode.Tap ? 1 : 0;

        private static Switch2StickDirectionActivationMode
            FromSwitch2StickDirectionActivationModeIndex(int value) =>
                value == 1 ? Switch2StickDirectionActivationMode.Tap :
                    Switch2StickDirectionActivationMode.Hold;

        private static double NormalizeSwitch2IrMouseSensitivity(
            double value) => double.IsFinite(value) ?
                Math.Clamp(value,
                    Switch2IrMouseProjection.MinimumProfileSensitivity,
                    Switch2IrMouseProjection.MaximumProfileSensitivity) :
                Switch2IrMouseProjection.DefaultSensitivity;

        public Switch2AimSetupViewModel Switch2AimSetup { get; }

        public ProfileSettingsViewModel(int device,
            InputDeviceType? physicalControllerType = null,
            ConnectionType? physicalControllerConnection = null,
            int? physicalControllerVendorId = null,
            int? physicalControllerProductId = null,
            string physicalControllerPath = null)
        {
            this.device = device;
            Switch2AimSetup = new(this, device);
            Switch2DualGyroEditor = new(device, switch2ModeShiftButtonChoices);
            Switch2GyroTriggerEditor = new(
                device, gyroTriggerItems, switch2IrGyroButtonChoices);
            Switch2GyroLockEditor = new(device,
                switch2IrGyroButtonChoices);
            Switch2ModeShiftEditor = new(device,
                switch2ModeShiftButtonChoices);
            Switch2JoyConLeftIrGyroDeadzoneButtonChoices =
                CreateIrGyroButtonChoices(left: true, deadzone: true);
            Switch2JoyConLeftIrGyroDampeningButtonChoices =
                CreateIrGyroButtonChoices(left: true, deadzone: false);
            Switch2JoyConRightIrGyroDeadzoneButtonChoices =
                CreateIrGyroButtonChoices(left: false, deadzone: true);
            Switch2JoyConRightIrGyroDampeningButtonChoices =
                CreateIrGyroButtonChoices(left: false, deadzone: false);
            controllerUiCapabilities =
                physicalControllerType == null ?
                    ControllerUiCapabilities.For(null) :
                    ControllerUiCapabilities.For(physicalControllerType,
                        physicalControllerConnection,
                        physicalControllerVendorId,
                        physicalControllerProductId);
            funcDevNum = device < ControlService.CURRENT_DS4_CONTROLLER_LIMIT ? device : 0;
            tempConType = StoredOutputController;
            Global.outDevTypeTemp[device] = OutContType.ViiperX360;
            tempBtPollRate = Global.BTPollRate[device];
            TempAutomaticBTPollRate = Global.AutomaticBTPollRate[device];

            outputMouseSpeed = CalculateOutputMouseSpeed(ButtonMouseSensitivity);
            mouseOffsetSpeed = RawButtonMouseOffset * outputMouseSpeed;

            /*ImageSourceConverter sourceConverter = new ImageSourceConverter();
            ImageSource temp = sourceConverter.
                ConvertFromString($"{Global.ASSEMBLY_RESOURCE_PREFIX}component/Resources/Editors/Color/HueWheelCropped.png") as ImageSource;
            lightbarImgBrush.ImageSource = temp.Clone();
            */
            Uri tempResourceUri = new Uri($"{Global.ASSEMBLY_RESOURCE_PREFIX}component/Resources/Editors/Color/HueWheelCropped.png");
            BitmapImage tempBitmap = new BitmapImage();
            tempBitmap.BeginInit();
            // Needed for some systems not using the System default color profile
            tempBitmap.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            tempBitmap.UriSource = tempResourceUri;
            tempBitmap.EndInit();
            lightbarImgBrush.ImageSource = tempBitmap.Clone();

            presetMenuUtil = new PresetMenuHelper(device);
            gyroMouseSmoothMethodIndex = FindGyroMouseSmoothMethodIndex();
            gyroMouseStickSmoothMethodIndex = FindGyroMouseStickSmoothMethodIndex();

            SetupEvents();
            discoveryControllerPath = physicalControllerPath;
            discoveryVendorId = physicalControllerVendorId;
            discoveryProductId = physicalControllerProductId;
        }

        internal void StartEditorDiscovery()
        {
            if (editorRetired || discoveryStarted) return;
            discoveryStarted = true;
            _ = ObserveDiscoveryAsync(() => RefreshAudioEndpointChoicesAsync(false));
            _ = ObserveDiscoveryAsync(() => RefreshUsbPollingAsync(discoveryControllerPath,
                discoveryVendorId, discoveryProductId));
        }

        private async System.Threading.Tasks.Task ObserveDiscoveryAsync(Func<System.Threading.Tasks.Task> discover)
        {
            try { await discover(); }
            catch (Exception ex)
            {
                if (!editorRetired && (Global.ProfileEditorTimingLogging || Global.VerboseStartupLogging))
                    AppLogger.LogToGui("Profile editor device discovery: " + ex.Message, false);
            }
        }

        internal void RefreshEditorAudioDevices() => _ = ObserveDiscoveryAsync(() => RefreshAudioEndpointChoicesAsync(true));

        private async System.Threading.Tasks.Task RefreshAudioEndpointChoicesAsync(bool force)
        {
            if (editorRetired) return;
            await AudioEndpointChoiceCache.RefreshAsync(force).ConfigureAwait(false);

            System.Windows.Threading.Dispatcher dispatcher =
                Application.Current?.Dispatcher;
            if (dispatcher == null || dispatcher.HasShutdownStarted)
            {
                return;
            }

            await dispatcher.InvokeAsync(() =>
            {
                if (editorRetired) return;
                NotifyAudioEndpointChoicesChanged();
            });
        }

        internal void NotifyAudioEndpointChoicesChanged()
        {
            if (editorRetired) return;
            // Keep each selected item and the collection itself alive while devices refresh.
            // Replacing ItemsSource clears WPF's selection, especially the empty-ID auto choice.
            RefreshChoices(AudioCaptureEndpointChoices, BuildAudioCaptureEndpointChoices());
            RefreshChoices(AudioSpeakerEndpointChoices, BuildAudioSpeakerEndpointChoices());
            MicrophoneCaptureEndpointChoicesChanged?.Invoke(this, EventArgs.Empty);
            MicrophoneOutputEndpointChoicesChanged?.Invoke(this, EventArgs.Empty);
        }

        private static void RefreshChoices(ObservableCollection<AudioEndpointChoice> current, List<AudioEndpointChoice> updated)
        {
            for (int index = 0; index < updated.Count; index++)
            {
                var choice = current.FirstOrDefault(item => item.EndpointId == updated[index].EndpointId);
                if (choice == null) current.Insert(index, updated[index]);
                else
                {
                    choice.Name = updated[index].Name;
                    int previous = current.IndexOf(choice);
                    if (previous != index) current.Move(previous, index);
                }
            }
            while (current.Count > updated.Count) current.RemoveAt(current.Count - 1);
        }

        public event EventHandler MicrophoneCaptureEndpointChoicesChanged;
        public event EventHandler MicrophoneOutputEndpointChoicesChanged;

        internal static string DescribeGyroTrigger(int token) =>
            token == -1 ? global::DS4Windows.UiText.Get("Always On") :
            (uint)token < gyroTriggerItems.Count &&
                token != Switch2GyroTriggerTuningTable.AlwaysOnTriggerIndex
                ? global::DS4Windows.UiText.Get(gyroTriggerItems[token])
                : global::DS4Windows.UiText.Get("Unsupported trigger");

        public void CreateGyroTriggerMenuItems(ContextMenu menu, RoutedEventHandler itemClickHandler)
        {
            for (int index = 0; index < gyroTriggerItems.Count; index++)
            {
                if (index == Switch2GyroTriggerTuningTable.AlwaysOnTriggerIndex)
                {
                    continue;
                }
                AddItem(index, gyroTriggerItems[index]);
            }
            // The click handlers expect Always On last, but persisted tokens
            // and tuning IDs are independent of display order.
            AddItem(-1, gyroTriggerItems[
                Switch2GyroTriggerTuningTable.AlwaysOnTriggerIndex]);

            void AddItem(int token, string label)
            {
                var item = new MenuItem { Header = label, Tag = token,
                    IsCheckable = true };
                item.Click += itemClickHandler;
                menu.Items.Add(item);
            }
        }

        private int FindGyroMouseSmoothMethodIndex()
        {
            int result = 0;
            GyroMouseInfo tempInfo = Global.GyroMouseInfo[device];
            if (tempInfo.smoothingMethod == GyroMouseInfo.SmoothingMethod.OneEuro ||
                tempInfo.smoothingMethod == GyroMouseInfo.SmoothingMethod.None)
            {
                result = 0;
            }
            else if (tempInfo.smoothingMethod == GyroMouseInfo.SmoothingMethod.WeightedAverage)
            {
                result = 1;
            }

            return result;
        }

        private int FindGyroMouseStickSmoothMethodIndex()
        {
            int result = 0;
            GyroMouseStickInfo tempInfo = Global.GyroMouseStickInf[device];
            switch (tempInfo.smoothingMethod)
            {
                case GyroMouseStickInfo.SmoothingMethod.OneEuro:
                case GyroMouseStickInfo.SmoothingMethod.None:
                    result = 0;
                    break;
                case GyroMouseStickInfo.SmoothingMethod.WeightedAverage:
                    result = 1;
                    break;
                default:
                    break;
            }

            return result;
        }

        private void CalcProfileFlags(object sender, EventArgs e)
        {
            Global.CacheProfileCustomsFlags(device);
        }

        private void SetupEvents()
        {
            MainColorChanged += ProfileSettingsViewModel_MainColorChanged;
            MainColorRChanged += (sender, args) =>
            {
                MainColorRStringChanged?.Invoke(this, EventArgs.Empty);
                MainColorStringChanged?.Invoke(this, EventArgs.Empty);
                LightbarBrushChanged?.Invoke(this, EventArgs.Empty);
            };
            MainColorGChanged += (sender, args) =>
            {
                MainColorGStringChanged?.Invoke(this, EventArgs.Empty);
                MainColorStringChanged?.Invoke(this, EventArgs.Empty);
                LightbarBrushChanged?.Invoke(this, EventArgs.Empty);
            };
            MainColorBChanged += (sender, args) =>
            {
                MainColorBStringChanged?.Invoke(this, EventArgs.Empty);
                MainColorStringChanged?.Invoke(this, EventArgs.Empty);
                LightbarBrushChanged?.Invoke(this, EventArgs.Empty);
            };

            RainbowChanged += (sender, args) =>
            {
                LightbarBrushChanged?.Invoke(this, EventArgs.Empty);
            };

            ButtonMouseSensitivityChanged += (sender, args) =>
            {
                OutputMouseSpeed = CalculateOutputMouseSpeed(ButtonMouseSensitivity);
                MouseOffsetSpeed = RawButtonMouseOffset * OutputMouseSpeed;
            };

            GyroOutModeIndexChanged += CalcProfileFlags;
            GyroOutModeIndexChanging += ProfileSettingsViewModel_GyroOutModeIndexChanging;
            SASteeringWheelEmulationAxisIndexChanged += CalcProfileFlags;
            LSOutputIndexChanged += CalcProfileFlags;
            RSOutputIndexChanged += CalcProfileFlags;
            ButtonMouseOffsetChanged += ProfileSettingsViewModel_ButtonMouseOffsetChanged;
            GyroMouseSmoothMethodIndexChanged += ProfileSettingsViewModel_GyroMouseSmoothMethodIndexChanged;
            GyroMouseStickSmoothMethodIndexChanged += ProfileSettingsViewModel_GyroMouseStickSmoothMethodIndexChanged;

            LSDeltaAccelEnabledChanged += ProfileSettingsViewModel_LSDeltaAccelEnabledChanged;
            RSDeltaAccelEnabledChanged += ProfileSettingsViewModel_RSDeltaAccelEnabledChanged;
            TouchpadOutputIndexChanging += ProfileSettingsViewModel_TouchpadOutputIndexChanging;
            TouchpadOutputIndexChanged += ProfileSettingsViewModel_TouchpadOutputIndexChanged;
            TouchMouseStickTrackballFrictionChanged += ProfileSettingsViewModel_TouchMouseStickTrackballFrictionChanged;
        }

        private void ProfileSettingsViewModel_TouchMouseStickTrackballFrictionChanged(object sender, EventArgs e)
        {
            if (device < ControlService.CURRENT_DS4_CONTROLLER_LIMIT)
            {
                App.rootHub.touchPad[device]?.ResetTouchStickAccel(TouchMouseStickTrackballFriction);
            }
        }

        private void ProfileSettingsViewModel_GyroOutModeIndexChanging(object sender, GyroOutMode oldValue, GyroOutMode newValue)
        {
            if (device < ControlService.CURRENT_DS4_CONTROLLER_LIMIT)
            {
                App.rootHub.touchPad[device]?.Reset();
            }
        }

        private void ProfileSettingsViewModel_TouchpadOutputIndexChanging(object sender, TouchpadOutMode oldValue, TouchpadOutMode newValue)
        {
            if (device < ControlService.CURRENT_DS4_CONTROLLER_LIMIT)
            {
                App.rootHub.touchPad[device]?.Reset();
            }
        }

        private void ProfileSettingsViewModel_TouchpadOutputIndexChanged(object sender, EventArgs e)
        {
            if (device < ControlService.CURRENT_DS4_CONTROLLER_LIMIT)
            {
                App.rootHub.touchPad[device]?.PostSetup();
            }
        }

        private void ProfileSettingsViewModel_LSDeltaAccelEnabledChanged(object sender, EventArgs e)
        {
            if (device < ControlService.CURRENT_DS4_CONTROLLER_LIMIT)
            {
                Mapping.deltaAccelProcessors[device].LSProcessor.Reset();
            }
        }

        private void ProfileSettingsViewModel_RSDeltaAccelEnabledChanged(object sender, EventArgs e)
        {
            if (device < ControlService.CURRENT_DS4_CONTROLLER_LIMIT)
            {
                Mapping.deltaAccelProcessors[device].RSProcessor.Reset();
            }
        }

        private void ProfileSettingsViewModel_GyroMouseStickSmoothMethodIndexChanged(object sender, EventArgs e)
        {
            GyroMouseStickWeightAvgPanelVisibilityChanged?.Invoke(this, EventArgs.Empty);
            GyroMouseStickOneEuroPanelVisibilityChanged?.Invoke(this, EventArgs.Empty);
        }

        private void ProfileSettingsViewModel_GyroMouseSmoothMethodIndexChanged(object sender, EventArgs e)
        {
            GyroMouseWeightAvgPanelVisibilityChanged?.Invoke(this, EventArgs.Empty);
            GyroMouseOneEuroPanelVisibilityChanged?.Invoke(this, EventArgs.Empty);
        }

        private void ProfileSettingsViewModel_ButtonMouseOffsetChanged(object sender,
            EventArgs e)
        {
            MouseOffsetSpeed = RawButtonMouseOffset * OutputMouseSpeed;
        }

        private void ProfileSettingsViewModel_MainColorChanged(object sender, EventArgs e)
        {
            MainColorStringChanged?.Invoke(this, EventArgs.Empty);
            MainColorRChanged?.Invoke(this, EventArgs.Empty);
            MainColorGChanged?.Invoke(this, EventArgs.Empty);
            MainColorBChanged?.Invoke(this, EventArgs.Empty);
            LightbarBrushChanged?.Invoke(this, EventArgs.Empty);
        }

        public void UpdateFlashColor(System.Windows.Media.Color color)
        {
            Global.LightbarSettingsInfo[device].ds4winSettings.m_FlashLed = new DS4Color() { red = color.R, green = color.G, blue = color.B };
            FlashColorChanged?.Invoke(this, EventArgs.Empty);
        }

        public void UpdateMainColor(System.Windows.Media.Color color)
        {
            Global.LightbarSettingsInfo[device].ds4winSettings.m_Led = new DS4Color() { red = color.R, green = color.G, blue = color.B };
            MainColorChanged?.Invoke(this, EventArgs.Empty);
        }

        public void UpdateLowColor(System.Windows.Media.Color color)
        {
            ref DS4Color lowColor = ref Global.LightbarSettingsInfo[device].ds4winSettings.m_LowLed;
            lowColor.red = color.R;
            lowColor.green = color.G;
            lowColor.blue = color.B;

            LowColorChanged?.Invoke(this, EventArgs.Empty);
            LowColorRChanged?.Invoke(this, EventArgs.Empty);
            LowColorGChanged?.Invoke(this, EventArgs.Empty);
            LowColorBChanged?.Invoke(this, EventArgs.Empty);
            LowColorRStringChanged?.Invoke(this, EventArgs.Empty);
            LowColorGStringChanged?.Invoke(this, EventArgs.Empty);
            LowColorBStringChanged?.Invoke(this, EventArgs.Empty);
        }

        public void UpdateForcedColor(System.Windows.Media.Color color)
        {
            if (device < ControlService.CURRENT_DS4_CONTROLLER_LIMIT)
            {
                DS4Color dcolor = new DS4Color() { red = color.R, green = color.G, blue = color.B };
                DS4LightBar.forcedColor[device] = dcolor;
                DS4LightBar.forcedFlash[device] = 0;
                DS4LightBar.forcelight[device] = true;
            }
        }

        public void StartForcedColor(System.Windows.Media.Color color)
        {
            if (device < ControlService.CURRENT_DS4_CONTROLLER_LIMIT)
            {
                DS4Color dcolor = new DS4Color() { red = color.R, green = color.G, blue = color.B };
                DS4LightBar.forcedColor[device] = dcolor;
                DS4LightBar.forcedFlash[device] = 0;
                DS4LightBar.forcelight[device] = true;
            }
        }

        public void EndForcedColor()
        {
            if (device < ControlService.CURRENT_DS4_CONTROLLER_LIMIT)
            {
                DS4LightBar.forcedColor[device] = new DS4Color(0, 0, 0);
                DS4LightBar.forcedFlash[device] = 0;
                DS4LightBar.forcelight[device] = false;
            }
        }

        public void UpdateChargingColor(System.Windows.Media.Color color)
        {
            ref DS4Color chargeColor = ref Global.LightbarSettingsInfo[device].ds4winSettings.m_ChargingLed;
            chargeColor.red = color.R;
            chargeColor.green = color.G;
            chargeColor.blue = color.B;
            ChargingColorChanged?.Invoke(this, EventArgs.Empty);
        }

        public void UpdateLaunchProgram(string path)
        {
            Global.LaunchProgram[device] = path;
            LaunchProgramExistsChanged?.Invoke(this, EventArgs.Empty);
            LaunchProgramChanged?.Invoke(this, EventArgs.Empty);
            LaunchProgramNameChanged?.Invoke(this, EventArgs.Empty);
            LaunchProgramIconChanged?.Invoke(this, EventArgs.Empty);
        }

        public void ResetLauchProgram()
        {
            Global.LaunchProgram[device] = string.Empty;
            LaunchProgramExistsChanged?.Invoke(this, EventArgs.Empty);
            LaunchProgramChanged?.Invoke(this, EventArgs.Empty);
            LaunchProgramNameChanged?.Invoke(this, EventArgs.Empty);
            LaunchProgramIconChanged?.Invoke(this, EventArgs.Empty);
        }

        public void UpdateTouchDisInvert(ContextMenu menu)
        {
            int index = 0;
            List<int> triggerList = new List<int>();
            List<string> triggerName = new List<string>();

            foreach(MenuItem item in menu.Items)
            {
                if (item.IsChecked)
                {
                    triggerList.Add(index);
                    triggerName.Add(item.Header.ToString());
                }

                index++;
            }

            if (triggerList.Count == 0)
            {
                triggerList.Add(-1);
                triggerName.Add("None");
            }

            Global.TouchDisInvertTriggers[device] = triggerList.ToArray();
            TouchDisInvertString = string.Join(", ", triggerName.ToArray());
        }

        public void PopulateTouchDisInver(ContextMenu menu)
        {
            int[] triggers = Global.TouchDisInvertTriggers[device];
            int itemCount = menu.Items.Count;
            List<string> triggerName = new List<string>();
            foreach (int trigid in triggers)
            {
                if (trigid >= 0 && trigid < itemCount - 1)
                {
                    MenuItem current = menu.Items[trigid] as MenuItem;
                    current.IsChecked = true;
                    triggerName.Add(current.Header.ToString());
                }
                else if (trigid == -1)
                {
                    triggerName.Add("None");
                    break;
                }
            }

            if (triggerName.Count == 0)
            {
                triggerName.Add("None");
            }

            TouchDisInvertString = string.Join(", ", triggerName.ToArray());
        }

        // All four gyro modes share one append-only token contract. Menu
        // positions may change; Tag is the serialized token, never the index.
        private static string ReadGyroTriggerMenu(ContextMenu menu,
            bool alwaysOnChecked, out string display)
        {
            var tokens = new List<int>();
            var names = new List<string>();
            MenuItem alwaysOn = null;
            foreach (MenuItem item in menu.Items)
            {
                if (item.Tag is not int token)
                    continue;
                if (token == -1)
                {
                    alwaysOn = item;
                    item.IsChecked = false;
                }
                else if (alwaysOnChecked)
                    item.IsChecked = false;
                else if (item.IsChecked)
                {
                    tokens.Add(token);
                    names.Add(item.Header.ToString());
                }
            }
            if (tokens.Count == 0)
            {
                tokens.Add(-1);
                names.Add("Always On");
                if (alwaysOn != null)
                    alwaysOn.IsChecked = true;
            }
            display = string.Join(", ", names);
            return string.Join(",", tokens);
        }

        private static string PopulateGyroTriggerMenu(ContextMenu menu,
            string savedTokens)
        {
            var selected = new HashSet<int>();
            bool unsupported = false;
            foreach (string token in (savedTokens ?? string.Empty).Split(','))
            {
                if (int.TryParse(token, out int id))
                    selected.Add(id);
                else if (!string.IsNullOrWhiteSpace(savedTokens))
                    unsupported = true;
            }
            var names = new List<string>();
            foreach (MenuItem item in menu.Items)
            {
                item.IsChecked = false;
                if (item.Tag is not int id)
                    continue;
                if (selected.Remove(id))
                {
                    item.IsChecked = true;
                    names.Add(item.Header.ToString());
                }
            }
            // Loading is non-mutating. Unknown/reserved tokens must not be
            // described as Always On when the runtime rejects those tokens.
            if (unsupported || selected.Count != 0)
                names.Add("Unsupported trigger");
            return names.Count == 0 ? global::DS4Windows.UiText.Get("None") : string.Join(", ", names);
        }

        public void UpdateGyroMouseTrig(ContextMenu menu, bool alwaysOnChecked)
        {
            Global.SATriggers[device] = ReadGyroTriggerMenu(menu,
                alwaysOnChecked, out string display);
            GyroMouseTrigDisplay = display;
        }

        public void PopulateGyroMouseTrig(ContextMenu menu)
        {
            GyroMouseTrigDisplay = PopulateGyroTriggerMenu(menu,
                Global.SATriggers[device]);
        }

        public void UpdateGyroMouseStickTrig(ContextMenu menu, bool alwaysOnChecked)
        {
            Global.SAMousestickTriggers[device] = ReadGyroTriggerMenu(menu,
                alwaysOnChecked, out string display);
            GyroMouseStickTrigDisplay = display;
        }

        public void PopulateGyroMouseStickTrig(ContextMenu menu)
        {
            GyroMouseStickTrigDisplay = PopulateGyroTriggerMenu(menu,
                Global.SAMousestickTriggers[device]);
        }

        public void UpdateGyroSwipeTrig(ContextMenu menu, bool alwaysOnChecked)
        {
            Global.GyroSwipeInf[device].triggers = ReadGyroTriggerMenu(menu,
                alwaysOnChecked, out string display);
            GyroSwipeTrigDisplay = display;
        }

        public void PopulateGyroSwipeTrig(ContextMenu menu)
        {
            GyroSwipeTrigDisplay = PopulateGyroTriggerMenu(menu,
                Global.GyroSwipeInf[device].triggers);
        }

        public void UpdateGyroControlsTrig(ContextMenu menu, bool alwaysOnChecked)
        {
            Global.GyroControlsInf[device].triggers = ReadGyroTriggerMenu(menu,
                alwaysOnChecked, out string display);
            GyroControlsTrigDisplay = display;
        }

        public void PopulateGyroControlsTrig(ContextMenu menu)
        {
            GyroControlsTrigDisplay = PopulateGyroTriggerMenu(menu,
                Global.GyroControlsInf[device].triggers);
        }

        private int CalculateOutputMouseSpeed(int mouseSpeed)
        {
            int result = mouseSpeed * Mapping.MOUSESPEEDFACTOR;
            return result;
        }

        public void LaunchCurveEditor(string customDefinition)
        {
            // Custom curve editor web link clicked. Open the bezier curve editor web app usign the default browser app and pass on current custom definition as a query string parameter.
            // The Process.Start command using HTML page doesn't support query parameters, so if there is a custom curve definition then lookup the default browser executable name from a sysreg.
            string defaultBrowserCmd = String.Empty;
            try
            {
                if (!String.IsNullOrEmpty(customDefinition))
                {
                    string progId = String.Empty;
                    using (RegistryKey userChoiceKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\Shell\\Associations\\UrlAssociations\\http\\UserChoice"))
                    {
                        progId = userChoiceKey?.GetValue("Progid")?.ToString();
                    }

                    if (!String.IsNullOrEmpty(progId))
                    {
                        using (RegistryKey browserPathCmdKey = Registry.ClassesRoot.OpenSubKey($"{progId}\\shell\\open\\command"))
                        {
                            defaultBrowserCmd = browserPathCmdKey?.GetValue(null).ToString().ToLower();
                        }

                        if (!String.IsNullOrEmpty(defaultBrowserCmd))
                        {
                            int iStartPos = (defaultBrowserCmd[0] == '"' ? 1 : 0);
                            defaultBrowserCmd = defaultBrowserCmd.Substring(iStartPos, defaultBrowserCmd.LastIndexOf(".exe") + 4 - iStartPos);
                            if (Path.GetFileName(defaultBrowserCmd) == "launchwinapp.exe")
                                defaultBrowserCmd = String.Empty;
                        }

                        // Fallback to IE executable if the default browser HTML shell association is for some reason missing or is not set
                        if (String.IsNullOrEmpty(defaultBrowserCmd))
                            defaultBrowserCmd = "C:\\Program Files\\Internet Explorer\\iexplore.exe";

                        if (!File.Exists(defaultBrowserCmd))
                            defaultBrowserCmd = String.Empty;
                    }
                }

                // Launch custom bezier editor webapp using a default browser executable command or via a default shell command. The default shell exeution doesn't support query parameters.
                if (!String.IsNullOrEmpty(defaultBrowserCmd))
                    System.Diagnostics.Process.Start(defaultBrowserCmd, $"\"file:///{Global.exedirpath}\\BezierCurveEditor\\index.html?curve={customDefinition.Replace(" ", "")}\"");
                else
                {
                    System.Diagnostics.ProcessStartInfo startInfo = new System.Diagnostics.ProcessStartInfo($"{Global.exedirpath}\\BezierCurveEditor\\index.html");
                    startInfo.UseShellExecute = true;
                    using (System.Diagnostics.Process temp = System.Diagnostics.Process.Start(startInfo))
                    {
                    }
                }
            }
            catch (Exception ex)
            {
                AppLogger.LogToGui($"ERROR. Failed to open {Global.exedirpath}\\BezierCurveEditor\\index.html web app. Check that the web file exits or launch it outside of DS4Windows application. {ex.Message}", true);
            }
        }

        public void UpdateLateProperties()
        {
            Switch2AimSetup.Refresh();
            // Reload and preset application retain this VM while DataContext
            // is detached. Refresh cached choices from the newly loaded fields
            // without replaying checkbox setters into the profile.
            Switch2DualGyroEditor.RefreshFromProfile();
            Switch2GyroLockEditor.RefreshFromProfile();
            Switch2GyroTriggerEditor.RefreshFromProfile();
            Switch2ModeShiftEditor.RefreshFromProfile();
            Switch2JoyConLeftIrGyroDeadzoneButtonChoices =
                CreateIrGyroButtonChoices(left: true, deadzone: true);
            Switch2JoyConLeftIrGyroDampeningButtonChoices =
                CreateIrGyroButtonChoices(left: true, deadzone: false);
            Switch2JoyConRightIrGyroDeadzoneButtonChoices =
                CreateIrGyroButtonChoices(left: false, deadzone: true);
            Switch2JoyConRightIrGyroDampeningButtonChoices =
                CreateIrGyroButtonChoices(left: false, deadzone: false);
            tempConType = StoredOutputController;
            Global.outDevTypeTemp[device] = Global.OutContType[device];
            tempBtPollRate = Global.BTPollRate[device];
            TempAutomaticBTPollRate = Global.AutomaticBTPollRate[device];
            outputMouseSpeed = CalculateOutputMouseSpeed(ButtonMouseSensitivity);
            mouseOffsetSpeed = RawButtonMouseOffset * outputMouseSpeed;
            gyroMouseSmoothMethodIndex = FindGyroMouseSmoothMethodIndex();
            gyroMouseStickSmoothMethodIndex = FindGyroMouseStickSmoothMethodIndex();
        }
    }

    public class PresetMenuHelper
    {
        public enum ControlSelection : uint
        {
            None,
            LeftStick,
            RightStick,
            DPad,
            FaceButtons,
        }

        private Dictionary<ControlSelection, string> presetInputLabelDict =
            new Dictionary<ControlSelection, string>()
            {
                [ControlSelection.None] = global::DS4Windows.UiText.Get("None"),
                [ControlSelection.DPad] = "DPad",
                [ControlSelection.LeftStick] = global::DS4Windows.UiText.Get("Left Stick"),
                [ControlSelection.RightStick] = global::DS4Windows.UiText.Get("Right Stick"),
                [ControlSelection.FaceButtons] = global::DS4Windows.UiText.Get("Face Buttons"),
            };

        public Dictionary<ControlSelection, string> PresetInputLabelDict
        {
            get => presetInputLabelDict;
        }

        public string PresetInputLabel
        {
            get => presetInputLabelDict[highlightControl];
        }

        private ControlSelection highlightControl = ControlSelection.None;

        public ControlSelection HighlightControl {
            get => highlightControl;
        }

        private int deviceNum;

        public PresetMenuHelper(int device)
        {
            deviceNum = device;
        }

        public ControlSelection PresetTagIndex(DS4Controls control)
        {
            ControlSelection controlInput = ControlSelection.None;
            switch (control)
            {
                case DS4Controls.DpadUp:
                case DS4Controls.DpadDown:
                case DS4Controls.DpadLeft:
                case DS4Controls.DpadRight:
                    controlInput = ControlSelection.DPad;
                    break;
                case DS4Controls.LXNeg:
                case DS4Controls.LXPos:
                case DS4Controls.LYNeg:
                case DS4Controls.LYPos:
                case DS4Controls.L3:
                    controlInput = ControlSelection.LeftStick;
                    break;
                case DS4Controls.RXNeg:
                case DS4Controls.RXPos:
                case DS4Controls.RYNeg:
                case DS4Controls.RYPos:
                case DS4Controls.R3:
                    controlInput = ControlSelection.RightStick;
                    break;
                case DS4Controls.Cross:
                case DS4Controls.Circle:
                case DS4Controls.Triangle:
                case DS4Controls.Square:
                    controlInput = ControlSelection.FaceButtons;
                    break;
                default:
                    break;
            }


            return controlInput;
        }

        public void SetHighlightControl(DS4Controls control)
        {
            ControlSelection controlInput = PresetTagIndex(control);
            highlightControl = controlInput;
        }

        public List<DS4Controls> ModifySettingWithPreset(int baseTag, int subTag)
        {
            List<object> actionBtns = new List<object>(5);
            List<DS4Controls> inputControls = new List<DS4Controls>(5);
            if (baseTag == 0)
            {
                actionBtns.AddRange(new object[5]
                {
                    null, null, null, null, null,
                });
            }
            else if (baseTag == 1)
            {
                switch(subTag)
                {
                    case 0:
                        actionBtns.AddRange(new object[5]
                        {
                            X360Controls.DpadUp, X360Controls.DpadDown,
                            X360Controls.DpadLeft, X360Controls.DpadRight, X360Controls.Unbound,
                        });
                        break;
                    case 1:
                        actionBtns.AddRange(new object[5]
                        {
                            X360Controls.DpadDown, X360Controls.DpadUp,
                            X360Controls.DpadRight, X360Controls.DpadLeft, X360Controls.Unbound,
                        });
                        break;
                    case 2:
                        actionBtns.AddRange(new object[5]
                        {
                            X360Controls.DpadUp, X360Controls.DpadDown,
                            X360Controls.DpadRight, X360Controls.DpadLeft, X360Controls.Unbound,
                        });
                        break;
                    case 3:
                        actionBtns.AddRange(new object[5]
                        {
                            X360Controls.DpadDown, X360Controls.DpadUp,
                            X360Controls.DpadLeft, X360Controls.DpadRight, X360Controls.Unbound,
                        });
                        break;
                    case 4:
                        actionBtns.AddRange(new object[5]
                        {
                            X360Controls.DpadRight, X360Controls.DpadLeft,
                            X360Controls.DpadUp, X360Controls.DpadDown, X360Controls.Unbound,
                        });
                        break;
                    case 5:
                        actionBtns.AddRange(new object[5]
                        {
                            X360Controls.DpadLeft, X360Controls.DpadRight,
                            X360Controls.DpadDown, X360Controls.DpadUp, X360Controls.Unbound,
                        });
                        break;
                    default:
                        break;
                }
            }
            else if (baseTag == 2)
            {
                switch (subTag)
                {
                    case 0:
                        actionBtns.AddRange(new object[5]
                        {
                            X360Controls.LYNeg, X360Controls.LYPos,
                            X360Controls.LXNeg, X360Controls.LXPos, X360Controls.LS,
                        });
                        break;
                    case 1:
                        actionBtns.AddRange(new object[5]
                        {
                            X360Controls.LYPos, X360Controls.LYNeg,
                            X360Controls.LXPos, X360Controls.LXNeg, X360Controls.LS,
                        });
                        break;
                    case 2:
                        actionBtns.AddRange(new object[5]
                        {
                            X360Controls.LYNeg, X360Controls.LYPos,
                            X360Controls.LXPos, X360Controls.LXNeg, X360Controls.LS,
                        });
                        break;
                    case 3:
                        actionBtns.AddRange(new object[5]
                        {
                            X360Controls.LYPos, X360Controls.LYNeg,
                            X360Controls.LXNeg, X360Controls.LXPos, X360Controls.LS,
                        });
                        break;
                    case 4:
                        actionBtns.AddRange(new object[5]
                        {
                            X360Controls.LXPos, X360Controls.LXNeg,
                            X360Controls.LYNeg, X360Controls.LYPos, X360Controls.LS,
                        });
                        break;
                    case 5:
                        actionBtns.AddRange(new object[5]
                        {
                            X360Controls.LXNeg, X360Controls.LXPos,
                            X360Controls.LYPos, X360Controls.LYNeg, X360Controls.LS,
                        });
                        break;
                    default:
                        break;
                }
            }
            else if (baseTag == 3)
            {
                switch (subTag)
                {
                    case 0:
                        actionBtns.AddRange(new object[5]
                        {
                            X360Controls.RYNeg, X360Controls.RYPos,
                            X360Controls.RXNeg, X360Controls.RXPos, X360Controls.RS,
                        });
                        break;
                    case 1:
                        actionBtns.AddRange(new object[5]
                        {
                            X360Controls.RYPos, X360Controls.RYNeg,
                            X360Controls.RXPos, X360Controls.RXNeg, X360Controls.RS,
                        });
                        break;
                    case 2:
                        actionBtns.AddRange(new object[5]
                        {
                            X360Controls.RYNeg, X360Controls.RYPos,
                            X360Controls.RXPos, X360Controls.RXNeg, X360Controls.RS,
                        });
                        break;
                    case 3:
                        actionBtns.AddRange(new object[5]
                        {
                            X360Controls.RYPos, X360Controls.RYNeg,
                            X360Controls.RXNeg, X360Controls.RXPos, X360Controls.RS,
                        });
                        break;
                    case 4:
                        actionBtns.AddRange(new object[5]
                        {
                            X360Controls.RXPos, X360Controls.RXNeg,
                            X360Controls.RYNeg, X360Controls.RYPos, X360Controls.RS,
                        });
                        break;
                    case 5:
                        actionBtns.AddRange(new object[5]
                        {
                            X360Controls.RXNeg, X360Controls.RXPos,
                            X360Controls.RYPos, X360Controls.RYNeg, X360Controls.RS,
                        });
                        break;
                    default:
                        break;
                }
            }
            else if (baseTag == 4)
            {
                switch(subTag)
                {
                    case 0:
                        // North, South, West, East
                        actionBtns.AddRange(new object[5]
                        {
                            X360Controls.Y, X360Controls.A, X360Controls.X, X360Controls.B, X360Controls.Unbound,
                        });
                        break;
                    case 1:
                        actionBtns.AddRange(new object[5]
                        {
                            X360Controls.B, X360Controls.X, X360Controls.Y, X360Controls.A, X360Controls.Unbound,
                        });
                        break;
                    case 2:
                        actionBtns.AddRange(new object[5]
                        {
                            X360Controls.X, X360Controls.B, X360Controls.A, X360Controls.Y, X360Controls.Unbound,
                        });
                        break;
                    default:
                        break;
                }
            }
            else if (baseTag == 5)
            {
                switch(subTag)
                {
                    case 0:
                        // North, South, West, East
                        actionBtns.AddRange(new object[5]
                        {
                            KeyInterop.VirtualKeyFromKey(Key.W), KeyInterop.VirtualKeyFromKey(Key.S),
                            KeyInterop.VirtualKeyFromKey(Key.A), KeyInterop.VirtualKeyFromKey(Key.D),
                            X360Controls.Unbound,
                        });
                        break;
                    case 1:
                        actionBtns.AddRange(new object[5]
                        {
                            KeyInterop.VirtualKeyFromKey(Key.D), KeyInterop.VirtualKeyFromKey(Key.A),
                            KeyInterop.VirtualKeyFromKey(Key.W), KeyInterop.VirtualKeyFromKey(Key.S),
                            X360Controls.Unbound,
                        });
                        break;
                    case 2:
                        actionBtns.AddRange(new object[5]
                        {
                            KeyInterop.VirtualKeyFromKey(Key.A), KeyInterop.VirtualKeyFromKey(Key.D),
                            KeyInterop.VirtualKeyFromKey(Key.S), KeyInterop.VirtualKeyFromKey(Key.W),
                            X360Controls.Unbound,
                        });
                        break;
                    default:
                        break;
                }
            }
            else if (baseTag == 6)
            {
                switch(subTag)
                {
                    case 0:
                        // North, South, West, East
                        actionBtns.AddRange(new object[5]
                        {
                            KeyInterop.VirtualKeyFromKey(Key.Up), KeyInterop.VirtualKeyFromKey(Key.Down),
                            KeyInterop.VirtualKeyFromKey(Key.Left), KeyInterop.VirtualKeyFromKey(Key.Right),
                            X360Controls.Unbound,
                        });
                        break;
                    case 1:
                        actionBtns.AddRange(new object[5]
                        {
                            KeyInterop.VirtualKeyFromKey(Key.Right), KeyInterop.VirtualKeyFromKey(Key.Left),
                            KeyInterop.VirtualKeyFromKey(Key.Up), KeyInterop.VirtualKeyFromKey(Key.Down),
                            X360Controls.Unbound,
                        });
                        break;
                    case 2:
                        actionBtns.AddRange(new object[5]
                        {
                            KeyInterop.VirtualKeyFromKey(Key.Left), KeyInterop.VirtualKeyFromKey(Key.Right),
                            KeyInterop.VirtualKeyFromKey(Key.Down), KeyInterop.VirtualKeyFromKey(Key.Up),
                            X360Controls.Unbound,
                        });
                        break;
                    default:
                        break;
                }
            }
            else if (baseTag == 7)
            {
                switch (subTag)
                {
                    case 0:
                        actionBtns.AddRange(new object[5]
                        {
                            X360Controls.MouseUp, X360Controls.MouseDown,
                            X360Controls.MouseLeft, X360Controls.MouseRight,
                            X360Controls.Unbound,
                        });
                        break;
                    case 1:
                        actionBtns.AddRange(new object[5]
                        {
                            X360Controls.MouseDown, X360Controls.MouseUp,
                            X360Controls.MouseRight, X360Controls.MouseLeft,
                            X360Controls.Unbound,
                        });
                        break;
                    case 2:
                        actionBtns.AddRange(new object[5]
                        {
                            X360Controls.MouseUp, X360Controls.MouseDown,
                            X360Controls.MouseRight, X360Controls.MouseLeft,
                            X360Controls.Unbound,
                        });
                        break;
                    case 3:
                        actionBtns.AddRange(new object[5]
                        {
                            X360Controls.MouseDown, X360Controls.MouseUp,
                            X360Controls.MouseLeft, X360Controls.MouseRight,
                            X360Controls.Unbound,
                        });
                        break;
                    case 4:
                        actionBtns.AddRange(new object[5]
                        {
                            X360Controls.MouseRight, X360Controls.MouseLeft,
                            X360Controls.MouseUp, X360Controls.MouseDown,
                            X360Controls.Unbound,
                        });
                        break;
                    case 5:
                        actionBtns.AddRange(new object[5]
                        {
                            X360Controls.MouseLeft, X360Controls.MouseRight,
                            X360Controls.MouseDown, X360Controls.MouseUp,
                            X360Controls.Unbound,
                        });
                        break;
                    default:
                        break;
                }
            }
            else if (baseTag == 8)
            {
                actionBtns.AddRange(new object[5]
                {
                    X360Controls.Unbound, X360Controls.Unbound,
                    X360Controls.Unbound, X360Controls.Unbound,
                    X360Controls.Unbound,
                });
            }


            switch (highlightControl)
            {
                case ControlSelection.DPad:
                    inputControls.AddRange(new DS4Controls[4]
                    {
                        DS4Controls.DpadUp, DS4Controls.DpadDown,
                        DS4Controls.DpadLeft, DS4Controls.DpadRight,
                    });
                    break;
                case ControlSelection.LeftStick:
                    inputControls.AddRange(new DS4Controls[5]
                    {
                        DS4Controls.LYNeg, DS4Controls.LYPos,
                        DS4Controls.LXNeg, DS4Controls.LXPos, DS4Controls.L3,
                    });
                    break;
                case ControlSelection.RightStick:
                    inputControls.AddRange(new DS4Controls[5]
                    {
                        DS4Controls.RYNeg, DS4Controls.RYPos,
                        DS4Controls.RXNeg, DS4Controls.RXPos, DS4Controls.R3,
                    });
                    break;
                case ControlSelection.FaceButtons:
                    inputControls.AddRange(new DS4Controls[4]
                    {
                        DS4Controls.Triangle, DS4Controls.Cross,
                        DS4Controls.Square, DS4Controls.Circle,
                    });
                    break;
                case ControlSelection.None:
                default:
                    break;
            }

            int idx = 0;
            foreach(DS4Controls dsControl in inputControls)
            {
                DS4ControlSettings setting = Global.GetDS4CSetting(deviceNum, dsControl);
                setting.Reset();
                if (idx < actionBtns.Count && actionBtns[idx] != null)
                {
                    object outAct = actionBtns[idx];
                    X360Controls defaultControl = Global.defaultButtonMapping[(int)dsControl];
                    if (!(outAct is X360Controls) || defaultControl != (X360Controls)outAct)
                    {
                        setting.UpdateSettings(false, outAct, null, DS4KeyType.None);
                        Global.RefreshActionAlias(setting, false);
                    }
                }

                idx++;
            }

            return inputControls;
        }
    }

    public class TriggerModeChoice
    {
        private string displayName;
        public string DisplayName { get => displayName; set => displayName = value; }

        public TriggerMode mode;
        public TriggerMode Mode { get => mode; set => mode = value; }

        public TriggerModeChoice(string name, TriggerMode mode)
        {
            this.displayName = name;
            this.mode = mode;
        }

        public override string ToString()
        {
            return displayName;
        }
    }

    public class TwoStageChoice
    {
        private string displayName;
        public string DisplayName { get => displayName; set => displayName = value; }


        private TwoStageTriggerMode mode;
        public TwoStageTriggerMode Mode { get => mode; set => mode = value; }

        public TwoStageChoice(string name, TwoStageTriggerMode mode)
        {
            this.displayName = name;
            this.mode = mode;
        }
    }

    public sealed record FlickCalibrationTriggerChoice(DS4Controls Control, string Label);
    public sealed record ButtonPriorityChoice(DS4Controls Control, string Label);

    public class AudioEndpointChoice : System.ComponentModel.INotifyPropertyChanged
    {
        private string name;
        public string Name
        {
            get => name;
            internal set
            {
                if (name == value) return;
                name = value;
                PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Name)));
            }
        }
        public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
        public string EndpointId { get; }

        public AudioEndpointChoice(string name, string endpointId)
        {
            Name = name;
            EndpointId = endpointId;
        }
    }
}
