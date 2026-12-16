using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using DS4Windows;
using DS4WinWPF.Translations;

namespace DS4WinWPF.DS4Forms;

public partial class ControllerInfoWindow : Window
{
    private readonly DS4Device device;
    private readonly Func<bool> stillCurrent;
    private readonly Func<OutputDevice> outputProvider;
    private readonly DispatcherTimer statusTimer;
    private bool closed;
    private bool refreshing;
    private ControllerInfoSnapshot snapshot;
    private OutputDevice observedOutput;

    public ControllerInfoWindow()
    {
        InitializeComponent();
        Title = heading.Text = UiText.Get("Controller info");
        physicalTab.Header = UiText.Get("Physical controller");
        emulatedTab.Header = UiText.Get("Emulated controller");
        firmwareButton.Content = Strings.ResourceManager.GetString("ControllerFirmwareUpdates");
        refreshButton.Content = UiText.Get("Refresh");
        copyButton.Content = UiText.Get("Copy info");
        closeButton.Content = UiText.Get("Close");
        copyButton.IsEnabled = false;
        Closed += (_, _) => { closed = true; statusTimer?.Stop(); };
    }

    internal ControllerInfoWindow(DS4Device device, Func<bool> stillCurrent, Func<OutputDevice> outputProvider) : this()
    {
        this.device = device ?? throw new ArgumentNullException(nameof(device));
        this.stillCurrent = stillCurrent ?? throw new ArgumentNullException(nameof(stillCurrent));
        this.outputProvider = outputProvider ?? throw new ArgumentNullException(nameof(outputProvider));
        controllerName.Text = device.DisplayName;
        statusTimer = new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, CheckCurrent, Dispatcher);
        Loaded += async (_, _) => await RefreshAsync();
    }

    internal void SetPreviewSnapshot(ControllerInfoSnapshot value)
    {
        snapshot = value;
        DataContext = snapshot;
        copyButton.IsEnabled = value != null;
    }

    private void CheckCurrent(object sender, EventArgs e)
    {
        if (closed || refreshing || stillCurrent == null) return;
        if (!stillCurrent())
        {
            statusTimer.Stop();
            refreshButton.IsEnabled = false;
            statusText.Text = UiText.Get("Controller disconnected. Showing the last snapshot.");
        }
        else if (!ReferenceEquals(observedOutput, outputProvider()))
        {
            observedOutput = outputProvider();
            if (snapshot != null)
                SetPreviewSnapshot(snapshot with { Emulated = ControllerInfo.Unavailable(UiText.Get("Virtual output changed. Refresh to read the current controller.")) });
            statusText.Text = UiText.Get("Virtual output changed. Refresh to read the current controller.");
        }
    }

    private async Task RefreshAsync()
    {
        if (closed || refreshing || device == null || !stillCurrent()) return;
        refreshing = true;
        refreshButton.IsEnabled = copyButton.IsEnabled = false;
        statusText.Text = UiText.Get("Loading controller info...");
        try
        {
            var physical = ControllerInfo.Physical(device);
            OutputDevice output = outputProvider();
            ControllerInfoPane emulated = ControllerInfo.Unavailable(UiText.Get("Virtual output is not active."));
            if (output is ViiperOutDevice viiper && viiper.IsRuntimeConnected)
            {
                try
                {
                    var report = await Task.Run(viiper.ReadControllerInfo);
                    emulated = ControllerInfo.Emulated(report, viiper.OutputType);
                }
                catch (Exception error) when (error is IOException or JsonException or ObjectDisposedException)
                {
                    emulated = ControllerInfo.Unavailable(UiText.Get("Emulated controller details could not be read. Refresh to try again."));
                }
            }
            if (closed) return;
            if (!stillCurrent())
            {
                statusText.Text = UiText.Get("Controller disconnected. Showing the last snapshot.");
                return;
            }
            if (!ReferenceEquals(output, outputProvider()))
                emulated = ControllerInfo.Unavailable(UiText.Get("Virtual output changed. Refresh to read the current controller."));
            observedOutput = outputProvider();
            SetPreviewSnapshot(new(physical, emulated));
            statusText.Text = UiText.Format("Snapshot updated at {0}.", DateTime.Now.ToString("T"));
        }
        finally
        {
            refreshing = false;
            if (!closed)
            {
                refreshButton.IsEnabled = stillCurrent();
                copyButton.IsEnabled = snapshot != null;
            }
        }
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await RefreshAsync();

    private void Firmware_Click(object sender, RoutedEventArgs e)
    {
        string guide = snapshot?.Physical.FirmwareGuide;
        if (!physicalTab.IsSelected || guide == null) return;

        if (guide == ControllerFirmwareGuide.PlayStationAccessories)
        {
            foreach (var folder in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 })
            {
                string programFiles = Environment.GetFolderPath(folder);
                if (string.IsNullOrEmpty(programFiles)) continue;

                string path = Path.Combine(programFiles, "Sony", "PlayStationAccessories", "PlayStationAccessories.exe");
                if (File.Exists(path) && TryOpenFirmwareTarget(path)) return;
            }
        }

        if (!TryOpenFirmwareTarget(guide))
            statusText.Text = Strings.ResourceManager.GetString("ControllerFirmwareOpenFailed");
    }

    private static bool TryOpenFirmwareTarget(string target)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
            return true;
        }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException or System.Security.SecurityException)
        {
            return false;
        }
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        if (snapshot == null) return;
        try { Clipboard.SetText(ControllerInfo.CopyText(snapshot)); statusText.Text = UiText.Get("Controller info copied."); }
        catch (System.Runtime.InteropServices.COMException) { statusText.Text = UiText.Get("The clipboard is busy. Please try again."); }
    }
    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
