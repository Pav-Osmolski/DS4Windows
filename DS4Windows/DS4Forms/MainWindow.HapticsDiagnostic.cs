using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using DS4Windows;
using DS4Windows.InputDevices;

namespace DS4WinWPF.DS4Forms;

public partial class MainWindow
{
    private HapticsDiagnosticRun diagnosticRun;
    private string diagnosticFolder;
    private string diagnosticRunPath;
    private int diagnosticCount;
    private HapticsWindowsTrace windowsHapticsTrace;
    private Task<string> windowsTraceSave;

    private bool StartHapticsDiagnostic(bool pulse)
    {
        var hub = App.rootHub;
        if (hub?.running != true)
        {
            logActionStatus.Text = "Start DS4Windows and connect a DualSense first.";
            return false;
        }
        var controllers = hub.DS4Controllers
            .Select((device, slot) => (device, slot))
            .Where(entry => entry.device is DualSenseDevice)
            .ToArray();
        if (controllers.Length != 1)
        {
            logActionStatus.Text = "Connect one DualSense for the haptics capture.";
            return false;
        }

        var (device, slot) = controllers[0];
        if (hub.outputDevices[slot] is not ViiperOutDevice output ||
            output.OutputType is not (OutContType.ViiperDualSense or OutContType.ViiperDualSenseEdge))
        {
            logActionStatus.Text = "Set Emulated controller to DualSense for the capture.";
            return false;
        }
        diagnosticFolder ??= Path.Combine(App.LogDirectory, $"Haptics-164-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(diagnosticFolder);
        diagnosticRunPath = Path.Combine(diagnosticFolder,
            $"run-{++diagnosticCount:D2}-{device.getConnectionType()}-{(pulse ? "pulse" : "game")}.csv");
        diagnosticRun = new(slot, (DualSenseDevice)device, output.DirectSpeakerUsbipPort);
        hapticsTraceMenuItem.Header = "Save haptics capture";
        hapticsPulseMenuItem.IsEnabled = false;
        hapticsWindowsMenuItem.IsEnabled = false;
        windowsTraceSave = null;
        return true;
    }

    private async void HapticsWindowsBtn_Click(object sender, RoutedEventArgs e)
    {
        if (diagnosticRun != null) return;
        if (MessageBox.Show(this,
            "Windows timing is optional. The separate ETL may include activity from other apps and connected devices. Review it before sharing privately.",
            "Windows timing capture", MessageBoxButton.OKCancel, MessageBoxImage.Information) != MessageBoxResult.OK)
            return;
        try
        {
            if (!StartHapticsDiagnostic(false)) return;
            var started = diagnosticRun;
            hapticsTraceMenuItem.IsEnabled = false;
            logActionStatus.Text = "Starting Windows timing. Keep this window open until capture begins.";
            windowsHapticsTrace = await HapticsWindowsTrace.StartAsync(Path.ChangeExtension(diagnosticRunPath, ".etl"));
            try { await windowsHapticsTrace.MarkAsync(System.Diagnostics.Stopwatch.GetTimestamp()); }
            catch (InvalidOperationException) { /* The CSV also stores the absolute QPC origin. */ }
            logActionStatus.Text = "Windows timing and haptics are capturing. Return to the game, then save the run here.";
            hapticsTraceMenuItem.IsEnabled = true;
            await Task.Delay(TimeSpan.FromSeconds(HapticsTimingTrace.DurationSeconds));
            if (ReferenceEquals(started, diagnosticRun))
            {
                string status = await StopWindowsHapticsTraceAsync();
                if (ReferenceEquals(started, diagnosticRun))
                    logActionStatus.Text = "Choose Save haptics capture. " + status;
            }
        }
        catch (Exception error)
        {
            hapticsTraceMenuItem.IsEnabled = true;
            logActionStatus.Text = $"Windows timing could not start. {error.Message} You can save the regular capture.";
        }
    }

    private Task<string> StopWindowsHapticsTraceAsync()
    {
        if (windowsTraceSave != null) return windowsTraceSave;
        var trace = windowsHapticsTrace;
        windowsHapticsTrace = null;
        return windowsTraceSave = trace == null ? Task.FromResult("") : SaveWindowsAsync(trace);
    }

    private static async Task<string> SaveWindowsAsync(HapticsWindowsTrace trace)
    {
        try
        {
            await trace.SaveAsync();
            return "Windows timing was saved as a separate ETL in the capture folder.";
        }
        catch (Exception error) { return $"Windows timing could not be saved. {error.Message}"; }
    }

    private async void HapticsTraceBtn_Click(object sender, RoutedEventArgs e)
    {
        if (diagnosticRun != null)
        {
            await SaveHapticsDiagnosticAsync();
            return;
        }
        try
        {
            if (!StartHapticsDiagnostic(false)) return;
            var started = diagnosticRun;
            logActionStatus.Text = "Capturing for up to 60 seconds. Return to the game, then save the capture here.";
            await Task.Delay(TimeSpan.FromSeconds(HapticsTimingTrace.DurationSeconds));
            if (ReferenceEquals(diagnosticRun, started))
                logActionStatus.Text = "Capture ended. Choose Save haptics capture.";
        }
        catch (Exception error) { logActionStatus.Text = $"Could not start capture. {error.Message}"; }
    }

    private async void HapticsPulseBtn_Click(object sender, RoutedEventArgs e)
    {
        if (diagnosticRun != null) return;
        try
        {
            if (!StartHapticsDiagnostic(true)) return;
            var started = diagnosticRun;
            hapticsTraceMenuItem.IsEnabled = false;
            logActionStatus.Text = "Playing three short pulses through the virtual DualSense. Leave the controller on the table.";
            await Task.Delay(1200);
            await started.PlayProbeAsync();
            await SaveHapticsDiagnosticAsync();
        }
        catch (Exception error)
        {
            hapticsTraceMenuItem.IsEnabled = true;
            logActionStatus.Text = $"Pulse playback could not finish. You can save the capture. {error.Message}";
        }
    }

    private async Task SaveHapticsDiagnosticAsync()
    {
        hapticsTraceMenuItem.IsEnabled = false;
        try
        {
            var windowsSave = StopWindowsHapticsTraceAsync();
            await diagnosticRun.SaveAsync(diagnosticRunPath);
            string windowsStatus = await windowsSave;
            diagnosticRun = null;
            hapticsTraceMenuItem.Header = "Start haptics capture";
            hapticsPulseMenuItem.IsEnabled = true;
            hapticsWindowsMenuItem.IsEnabled = true;
            hapticsExportMenuItem.IsEnabled = true;
            logActionStatus.Text = "Capture saved. When all comparisons are done, choose Export diagnostic ZIP. " + windowsStatus;
        }
        catch (Exception error) { logActionStatus.Text = $"Could not save capture. Retry Save haptics capture. {error.Message}"; }
        finally { hapticsTraceMenuItem.IsEnabled = true; }
    }

    private async void HapticsExportBtn_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            hapticsExportMenuItem.IsEnabled = false;
            string path = await Task.Run(() => HapticsDiagnosticRun.Export(diagnosticFolder));
            logActionStatus.Text = $"Saved {Path.GetFileName(path)}. Use Open log folder to find it.";
        }
        catch (Exception error) { logActionStatus.Text = $"Could not export diagnostics. {error.Message}"; }
        finally { hapticsExportMenuItem.IsEnabled = true; }
    }
}
