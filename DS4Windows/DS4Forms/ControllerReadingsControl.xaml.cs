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
using System.Windows.Navigation;
using System.Windows.Shapes;
using NonFormTimer = System.Timers.Timer;
using DS4Windows;

namespace DS4WinWPF.DS4Forms
{
    /// <summary>
    /// Interaction logic for ControllerReadingsControl.xaml
    /// </summary>
    public partial class ControllerReadingsControl : UserControl
    {
        private enum LatencyWarnMode : uint
        {
            None,
            Caution,
            Warn,
        }

        private int deviceNum;
        private int profileDeviceNum;
        private event EventHandler DeviceNumChanged;
        private NonFormTimer readingTimer;
        private volatile bool useTimer;
        private int readingInProgress;
        private readonly object readingTimerGate = new();
        private readonly ControllerReportIntervalDisplay reportIntervalDisplay = new();
        private double lsDeadX;
        private double lsDeadY;
        private double rsDeadX;
        private double rsDeadY;

        private double sixAxisXDead;
        private double sixAxisZDead;
        private double l2Dead;
        private double r2Dead;

        private sbyte lsDriftX;
        private sbyte lsDriftY;
        private sbyte rsDriftX;
        private sbyte rsDriftY;

        public double LsDeadX
        {
            get => lsDeadX;
            set
            {
                lsDeadX = value;
                LsDeadXChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler LsDeadXChanged;

        public double LsDeadY
        {
            get => lsDeadY;
            set
            {
                lsDeadY = value;
                LsDeadYChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler LsDeadYChanged;

        public double RsDeadX
        {
            get => rsDeadX;
            set
            {
                rsDeadX = value;
                RsDeadXChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler RsDeadXChanged;

        public double RsDeadY
        {
            get => rsDeadY;
            set
            {
                rsDeadY = value;
                RsDeadYChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler RsDeadYChanged;

        public double SixAxisXDead
        {
            get => sixAxisXDead;
            set
            {
                sixAxisXDead = value;
                SixAxisDeadXChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler SixAxisDeadXChanged;

        public double SixAxisZDead
        {
            get => sixAxisZDead;
            set
            {
                sixAxisZDead = value;
                SixAxisDeadZChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler SixAxisDeadZChanged;

        public double L2Dead
        {
            get => l2Dead;
            set
            {
                l2Dead = value;
                L2DeadChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler L2DeadChanged;

        public double R2Dead
        {
            get => r2Dead;
            set
            {
                r2Dead = value;
                R2DeadChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler R2DeadChanged;

        public sbyte LsDriftX
        {
            get => lsDriftX;
            set
            {
                lsDriftX = value;
                LsDriftXChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler LsDriftXChanged;

        public sbyte LsDriftY
        {
            get => lsDriftY;
            set
            {
                lsDriftY = value;
                LsDriftYChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler LsDriftYChanged;

        public sbyte RsDriftX
        {
            get => rsDriftX;
            set
            {
                rsDriftX = value;
                RsDriftXChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler RsDriftXChanged;

        public sbyte RsDriftY
        {
            get => rsDriftY;
            set
            {
                rsDriftY = value;
                RsDriftYChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        public event EventHandler RsDriftYChanged;

        private LatencyWarnMode warnMode;
        private LatencyWarnMode prevWarnMode;
        private readonly DS4StateOwnedSnapshot baseSnapshot = new();
        private readonly DS4StateOwnedSnapshot interSnapshot = new();
        private DS4State baseState => baseSnapshot.State;
        private DS4State interState => interSnapshot.State;
        internal enum AxisCategory { LeftStick, RightStick, Triggers, Motion, Pressure }
        private AxisCategory selectedCategory;
        private bool dockedInAxisConfig;
        private readonly List<(DS4Controls Button, TextBlock Input, TextBlock Output)> pressureRows = new();
        private const int CANVAS_WIDTH = 130;
        private const int CANVAS_MIDPOINT = CANVAS_WIDTH / 2;

        public ControllerReadingsControl()
        {
            InitializeComponent();
            inputContNum.Content = $"#{deviceNum + 1}";

            readingTimer = new NonFormTimer();
            readingTimer.Interval = 1000 / 60.0;

            LsDeadXChanged += ChangeLsDeadControls;
            LsDeadYChanged += ChangeLsDeadControls;
            LsDeadXChanged += ChangeLsDriftControls;
            LsDeadYChanged += ChangeLsDriftControls;

            RsDeadXChanged += ChangeRsDeadControls;
            RsDeadYChanged += ChangeRsDeadControls;
            RsDeadXChanged += ChangeRsDriftControls;
            RsDeadYChanged += ChangeRsDriftControls;

            LsDriftXChanged += ChangeLsDriftControls;
            LsDriftYChanged += ChangeLsDriftControls;
            RsDriftXChanged += ChangeRsDriftControls;
            RsDriftYChanged += ChangeRsDriftControls;

            SixAxisDeadXChanged += ChangeSixAxisDeadControls;
            SixAxisDeadZChanged += ChangeSixAxisDeadControls;

            DeviceNumChanged += ControllerReadingsControl_DeviceNumChanged;
        }

        internal void SetDockedInAxisConfig(bool docked)
        {
            if (dockedInAxisConfig == docked) return;
            dockedInAxisConfig = docked;
            UpdateStatusCardWidth();
            ApplyCategory();
        }

        internal void SelectAxisCategory(AxisCategory category)
        {
            if (selectedCategory == category) return;
            selectedCategory = category;
            if (dockedInAxisConfig) ApplyCategory();
        }

        private void ApplyCategory()
        {
            Visibility Show(AxisCategory? category) =>
                !dockedInAxisConfig || category == selectedCategory ? Visibility.Visible : Visibility.Collapsed;
            controllerStatusCard.Visibility = touchCard.Visibility = Show(null);
            leftStickCard.Visibility = Show(AxisCategory.LeftStick);
            rightStickCard.Visibility = Show(AxisCategory.RightStick);
            triggerCard.Visibility = Show(AxisCategory.Triggers);
            motionCard.Visibility = sensorCard.Visibility = Show(AxisCategory.Motion);
            pressureCard.Visibility = dockedInAxisConfig ? Show(AxisCategory.Pressure) : Visibility.Collapsed;
            readingsScroll.ScrollToTop();
        }

        internal void UpdatePressure(DS3ButtonPressure pressure, DS3ButtonPressureSettings range)
        {
            pressureUnavailable.Visibility = pressure.IsAvailable ? Visibility.Collapsed : Visibility.Visible;
            pressureValues.Visibility = pressure.IsAvailable ? Visibility.Visible : Visibility.Collapsed;
            if (!pressure.IsAvailable) return;
            if (pressureRows.Count == 0)
            {
                AddRow(DS4Controls.Cross, UiText.Get("Cross"));
                AddRow(DS4Controls.Circle, UiText.Get("Circle"));
                AddRow(DS4Controls.Square, UiText.Get("Square"));
                AddRow(DS4Controls.Triangle, UiText.Get("Triangle"));
                AddRow(DS4Controls.L1, "L1");
                AddRow(DS4Controls.R1, "R1");
                AddRow(DS4Controls.DpadUp, "↑");
                AddRow(DS4Controls.DpadRight, "→");
                AddRow(DS4Controls.DpadDown, "↓");
                AddRow(DS4Controls.DpadLeft, "←");
            }
            foreach (var row in pressureRows)
            {
                pressure.TryGetValue(row.Button, out byte value);
                row.Input.Text = value.ToString();
                row.Output.Text = range.Map(value).ToString();
            }

            void AddRow(DS4Controls button, string text)
            {
                var input = new TextBlock { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
                var output = new TextBlock { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
                pressureValues.Children.Add(new TextBlock { Text = text, Margin = new Thickness(0, 4, 0, 4) });
                pressureValues.Children.Add(input);
                pressureValues.Children.Add(output);
                pressureRows.Add((button, input, output));
            }
        }

        private void ReadingsCards_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (e.WidthChanged) UpdateStatusCardWidth();
        }

        private void UpdateStatusCardWidth() =>
            controllerStatusCard.Width = GetStatusCardWidth(
                leftStickCard, rightStickCard, readingsCards.ActualWidth, dockedInAxisConfig);

        internal static double GetStatusCardWidth(
            Border left, Border right, double viewportWidth, bool docked)
        {
            // Match the wrap panel's fit calculation, including both card margins.
            double leftWidth = left.Width + left.Margin.Left + left.Margin.Right;
            double rightWidth = right.Width + right.Margin.Left + right.Margin.Right;
            return !docked && viewportWidth >= leftWidth + rightWidth
                ? leftWidth + right.Margin.Left + right.Width
                : left.Width;
        }

        private void ControllerReadingsControl_DeviceNumChanged(object sender, EventArgs e)
        {
            inputContNum.Content = deviceNum >= 0 ? $"#{deviceNum + 1}" : "—";
        }

        private void ChangeSixAxisDeadControls(object sender, EventArgs e)
        {
            sixAxisDeadEllipse.Width = sixAxisXDead * CANVAS_WIDTH;
            sixAxisDeadEllipse.Height = sixAxisZDead * CANVAS_WIDTH;
            Canvas.SetLeft(sixAxisDeadEllipse, CANVAS_MIDPOINT - (sixAxisXDead * CANVAS_WIDTH / 2.0));
            Canvas.SetTop(sixAxisDeadEllipse, CANVAS_MIDPOINT - (sixAxisZDead * CANVAS_WIDTH / 2.0));
        }

        private void ChangeRsDriftControls(object sender, EventArgs e)
        {
            rsDriftEllipse.Width = rsDeadX * CANVAS_WIDTH;
            rsDriftEllipse.Height = rsDeadY * CANVAS_WIDTH;
            Canvas.SetLeft(rsDriftEllipse, (1 + (RsDriftX / 127.0) - rsDeadX) * CANVAS_MIDPOINT);
            Canvas.SetTop(rsDriftEllipse, (1 + (RsDriftY / 127.0) - rsDeadY) * CANVAS_MIDPOINT);
        }

        private void ChangeLsDriftControls(object sender, EventArgs e)
        {
            lsDriftEllipse.Width = lsDeadX * CANVAS_WIDTH;
            lsDriftEllipse.Height = lsDeadY * CANVAS_WIDTH;
            Canvas.SetLeft(lsDriftEllipse, (1 + (LsDriftX / 127.0) - lsDeadX) * CANVAS_MIDPOINT);
            Canvas.SetTop(lsDriftEllipse, (1 + (LsDriftY / 127.0) - lsDeadY) * CANVAS_MIDPOINT);
        }

        private void ChangeRsDeadControls(object sender, EventArgs e)
        {
            rsDeadEllipse.Width = rsDeadX * CANVAS_WIDTH;
            rsDeadEllipse.Height = rsDeadY * CANVAS_WIDTH;
            Canvas.SetLeft(rsDeadEllipse, CANVAS_MIDPOINT - (rsDeadX * CANVAS_WIDTH / 2.0));
            Canvas.SetTop(rsDeadEllipse, CANVAS_MIDPOINT - (rsDeadY * CANVAS_WIDTH / 2.0));
        }

        private void ChangeLsDeadControls(object sender, EventArgs e)
        {
            lsDeadEllipse.Width = lsDeadX * CANVAS_WIDTH;
            lsDeadEllipse.Height = lsDeadY * CANVAS_WIDTH;
            Canvas.SetLeft(lsDeadEllipse, CANVAS_MIDPOINT - (lsDeadX * CANVAS_WIDTH / 2.0));
            Canvas.SetTop(lsDeadEllipse, CANVAS_MIDPOINT - (lsDeadY * CANVAS_WIDTH / 2.0));
        }

        public void UseDevice(int index, int profileDevIdx)
        {
            reportIntervalDisplay.Reset();
            deviceNum = index;
            profileDeviceNum = profileDevIdx;
            DeviceNumChanged?.Invoke(this, EventArgs.Empty);
        }

        public void EnableControl(bool state)
        {
            IsEnabled = state;
            lock (readingTimerGate)
            {
                if (useTimer == state)
                    return;
                useTimer = state;
                reportIntervalDisplay.Reset();
                if (state)
                {
                    readingTimer.Elapsed += ControllerReadingTimer_Elapsed;
                    readingTimer.Start();
                }
                else
                {
                    readingTimer.Elapsed -= ControllerReadingTimer_Elapsed;
                    readingTimer.Stop();
                }
            }
        }

        private void ControllerReadingTimer_Elapsed(object sender, System.Timers.ElapsedEventArgs e)
        {
            if (System.Threading.Interlocked.CompareExchange(ref readingInProgress, 1, 0) != 0)
                return;
            lock (readingTimerGate)
                readingTimer.Stop();
            try
            {
                if (useTimer)
                    UpdateReadings();
            }
            finally
            {
                System.Threading.Volatile.Write(ref readingInProgress, 0);
                lock (readingTimerGate)
                {
                    if (useTimer)
                        readingTimer.Start();
                }
            }
        }

        private void UpdateReadings()
        {
            int inputIndex = deviceNum;
            int profileIndex = profileDeviceNum;
            DS4Device ds = (uint)inputIndex < (uint)Program.rootHub.DS4Controllers.Length
                ? Program.rootHub.DS4Controllers[inputIndex] : null;
            if (ds != null)
            {
                DS4State tmpbaseState = Program.rootHub.getDS4State(inputIndex);
                DS4State tmpinterState = Program.rootHub.getDS4StateTemp(inputIndex);
                long cntCalibrating =
                    ds.ContinuousGyroCalibrationElapsedMilliseconds;

                if (!ds.TryCopyControllerReadings(tmpbaseState, tmpinterState,
                        baseSnapshot, interSnapshot))
                    return;

                // Preview mapping and WPF work use owned motion copies, after
                // releasing publication ownership, never the input buffers.
                if (inputIndex != profileIndex)
                    Mapping.SetCurveAndDeadzone(profileIndex, baseState, interState, ds);

                Dispatcher.Invoke(() =>
                {
                    if (!useTimer || inputIndex != deviceNum || profileIndex != profileDeviceNum ||
                        !ReferenceEquals(ds, Program.rootHub.DS4Controllers[inputIndex]))
                        return;
                    if (pressureCard.Visibility == Visibility.Visible)
                        UpdatePressure(baseState.DS3Pressure, Global.store.ds3PressureSettings[profileIndex]);
                    if (leftStickCard.Visibility == Visibility.Visible)
                    {
                        Plot(lsValRec, lsMapValRec, baseState.LX, baseState.LY, interState.LX, interState.LY);
                        lxInValLb.Content = baseState.LX;
                        lxOutValLb.Content = interState.LX;
                        lyInValLb.Content = baseState.LY;
                        lyOutValLb.Content = interState.LY;
                    }
                    if (rightStickCard.Visibility == Visibility.Visible)
                    {
                        Plot(rsValRec, rsMapValRec, baseState.RX, baseState.RY, interState.RX, interState.RY);
                        rxInValLb.Content = baseState.RX;
                        rxOutValLb.Content = interState.RX;
                        ryInValLb.Content = baseState.RY;
                        ryOutValLb.Content = interState.RY;
                    }
                    if (triggerCard.Visibility == Visibility.Visible)
                        UpdateTriggers(baseState, interState);
                    if (motionCard.Visibility == Visibility.Visible)
                    {
                        UpdateMotion(baseState.Motion, interState.Motion);
                        gyroCalEllipse.Visibility = cntCalibrating > 0 && ((cntCalibrating / 250) % 2 == 1)
                            ? Visibility.Visible : Visibility.Hidden;
                    }
                    if (dockedInAxisConfig) return;

                    touchXValLb.Content = baseState.TrackPadTouch0.X;
                    touchYValLb.Content = baseState.TrackPadTouch0.Y;

                    double latency = ds.Latency;
                    int warnInterval = ds.getWarnInterval();
                    if (reportIntervalDisplay.TryUpdate(ds, System.Diagnostics.Stopwatch.GetTimestamp(), out string intervalText))
                        inputDelayLb.Content = intervalText;

                    if (latency > warnInterval)
                    {
                        warnMode = LatencyWarnMode.Warn;
                        inpuDelayBackBrush.Color = Colors.Red;
                        inputDelayLb.Foreground = Brushes.White;
                    }
                    else if (latency > (warnInterval * 0.5))
                    {
                        warnMode = LatencyWarnMode.Caution;
                        inpuDelayBackBrush.Color = Colors.Yellow;
                        inputDelayLb.Foreground = Brushes.Black;
                    }
                    else
                    {
                        warnMode = LatencyWarnMode.None;
                        inpuDelayBackBrush.Color = Colors.Transparent;
                        inputDelayLb.Foreground = (Brush)FindResource("ForegroundColor");
                    }

                    prevWarnMode = warnMode;

                    batteryLvlLb.Content = $"{Translations.Strings.Battery}: {baseState.Battery}%";
                });
            }

        }

        private static void Plot(Rectangle input, Rectangle output, int x, int y, int mappedX, int mappedY, int range = 255)
        {
            void Position(Rectangle marker, int px, int py)
            {
                Canvas.SetLeft(marker, Math.Clamp(px, 0, range) * (double)CANVAS_WIDTH / range - marker.Width / 2);
                Canvas.SetTop(marker, Math.Clamp(py, 0, range) * (double)CANVAS_WIDTH / range - marker.Height / 2);
            }

            Position(input, x, y);
            Position(output, mappedX, mappedY);
            // Keep both colours visible at identical coordinates without enlarging either marker.
            double edge = x == mappedX && y == mappedY ? 1 : 0;
            if (input.StrokeThickness != edge) input.StrokeThickness = edge;
        }

        internal void UpdateMotion(SixAxis input, SixAxis mapped)
        {
            Plot(sixAxisValRec, sixAxisMapValRec, input.accelX + 128, input.accelZ + 128,
                mapped.outputAccelX + 128, mapped.outputAccelZ + 128, 256);
            sixAxisXInValLb.Content = input.accelX;
            sixAxisXOutValLb.Content = mapped.outputAccelX;
            sixAxisZInValLb.Content = input.accelZ;
            sixAxisZOutValLb.Content = mapped.outputAccelZ;
            gyroYawSlider.Value = input.gyroYawFull;
            gyroPitchSlider.Value = input.gyroPitchFull;
            gyroRollSlider.Value = input.gyroRollFull;
            Position(accelXInput, input.accelX);
            Position(accelYInput, input.accelY);
            Position(accelZInput, input.accelZ);
            Position(accelXOutput, mapped.outputAccelX);
            Position(accelZOutput, mapped.outputAccelZ);

            static void Position(FrameworkElement marker, int value)
            {
                // Leave room at both ends for the entire output ring.
                double travel = ((Canvas)marker.Parent).Width - 14;
                Canvas.SetLeft(marker, 7 + (Math.Clamp(value, -128, 128) + 128) * travel / 256 - marker.Width / 2);
            }
        }

        internal void UpdateTriggers(DS4State inState, DS4State mapState)
        {
            Brush LabelColor(byte value) => value switch
            {
                0 => Brushes.Red,
                255 => Brushes.Green,
                _ => Foreground
            };
            l2ValLb.Foreground = LabelColor(mapState.L2);
            r2ValLb.Foreground = LabelColor(mapState.R2);
            l2Input.Value = inState.L2;
            l2Output.Value = mapState.L2;
            r2Input.Value = inState.R2;
            r2Output.Value = mapState.R2;

            l2InValLb.Content = inState.L2;
            l2OutValLb.Content = mapState.L2;
            r2InValLb.Content = inState.R2;
            r2OutValLb.Content = mapState.R2;
        }
    }
}
