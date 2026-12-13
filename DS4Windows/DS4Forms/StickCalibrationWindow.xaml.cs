using System;
using System.Windows;
using System.Windows.Threading;
using DS4Windows;
using DS4WinWPF.DS4Forms.ViewModels;

namespace DS4WinWPF.DS4Forms;

public partial class StickCalibrationWindow : Window
{
    private readonly Stick stick;
    private readonly StickCalibrationInput input;
    private readonly ProfileSettingsViewModel profile;
    private readonly DispatcherTimer timer;

    public StickCalibrationWindow(Stick stick, int controllerIndex, DS4Device controller, ProfileSettingsViewModel profile)
    {
        this.stick = stick;
        this.profile = profile;
        input = new StickCalibrationInput(new MappingLiveInputSource(), controllerIndex, controller);
        InitializeComponent();
        timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        timer.Tick += (_, _) => RefreshInput(out _);
        Loaded += (_, _) =>
        {
            RefreshInput(out _);
            timer.Start();
        };
        Closed += (_, _) => timer.Stop();
    }

    private void CloseButton_OnClick(object sender, RoutedEventArgs e) => Close();

    private MappingLiveInputStatus RefreshInput(out (sbyte X, sbyte Y) offset)
    {
        var status = input.Read(stick, Environment.TickCount64, out offset);
        saveButton.IsEnabled = status == MappingLiveInputStatus.Live;
        string message = status switch
        {
            MappingLiveInputStatus.Live => string.Empty,
            MappingLiveInputStatus.Replaced => UiText.Get("Connect a controller, then reopen this editor."),
            MappingLiveInputStatus.Disconnected => UiText.Get("Controller disconnected. Reconnect and reopen the editor."),
            _ => UiText.Get("Waiting for fresh controller input…"),
        };
        if (inputStatus.Text != message)
            inputStatus.Text = message;
        return status;
    }

    private void SaveButton_OnClick(object sender, RoutedEventArgs e)
    {
        if (RefreshInput(out var offset) != MappingLiveInputStatus.Live)
            return;

        if (stick == Stick.Left)
        {
            profile.LeftStickDriftXAxis = offset.X;
            profile.LeftStickDriftYAxis = offset.Y;
        }
        else
        {
            profile.RightStickDriftXAxis = offset.X;
            profile.RightStickDriftYAxis = offset.Y;
        }
        timer.Stop();
        MessageBox.Show(this, UiText.Format("Detected drift:\nX axis: {0}, Y axis: {1}", offset.X, offset.Y),
            "DS4Windows", MessageBoxButton.OK, MessageBoxImage.Information);
        Close();
    }
}

internal sealed class StickCalibrationInput
{
    private readonly MappingLiveInputSnapshot input;
    private (uint Packet, DateTime Timestamp)? openingReport;
    private bool receivedNewReport;

    internal StickCalibrationInput(IMappingLiveInputSource source, int controllerIndex, DS4Device controller)
    {
        input = new MappingLiveInputSnapshot(source);
        input.UseDevice(controllerIndex, controller);
    }

    internal MappingLiveInputStatus Read(Stick stick, long now, out (sbyte X, sbyte Y) offset)
    {
        offset = default;
        var status = input.Read(now);
        if (status != MappingLiveInputStatus.Live)
            return status;

        var report = (input.Raw.PacketCounter, input.Raw.ReportTimeStamp);
        // A populated snapshot can outlive the last report. Require the
        // bound controller to advance after the calibration dialog opens.
        openingReport ??= report;
        receivedNewReport |= report != openingReport.Value;
        if (!receivedNewReport)
            return MappingLiveInputStatus.Waiting;

        var (x, y) = stick == Stick.Left ? (input.Raw.LX, input.Raw.LY) : (input.Raw.RX, input.Raw.RY);
        offset = ((sbyte)(x - 128), (sbyte)(y - 128));
        return MappingLiveInputStatus.Live;
    }
}

public enum Stick
{
    Left,
    Right
}
