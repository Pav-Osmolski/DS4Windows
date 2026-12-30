using System;
using System.IO;
using System.Collections.Generic;
using System.Windows.Controls;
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

    private readonly List<HapticsResult> diagnosticResults = new();
    private byte? selectedDepth;
    private bool benchmarking;
    private bool stopBenchmark;

    private void HapticsDepth_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem selected) return;
        selectedDepth = selected.Tag is string tag && byte.TryParse(tag, out byte depth) &&
            DualSenseBluetoothPlayout.Valid(depth) ? depth : null;
        foreach (MenuItem item in hapticsDepthMenuItem.Items)
            item.IsChecked = item == selected;
    }

    private bool StartHapticsDiagnostic(bool pulse, byte? benchmarkDepth = null)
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
        if (pulse && output.IsGamepadOnly)
        {
            logActionStatus.Text = "Pulse tests require virtual audio. Choose Start haptics capture to record gameplay timing.";
            return false;
        }
        diagnosticFolder ??= Path.Combine(App.LogDirectory, $"Haptics-164-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(diagnosticFolder);
        bool bt = device.getConnectionType() == ConnectionType.BT;
        bool experiment = !benchmarking && hapticsFastMenuItem.IsChecked && bt;
        byte? forced = bt ? benchmarkDepth ?? selectedDepth : null;
        bool recovery = !benchmarking && hapticsRecoveryMenuItem.IsChecked && bt &&
            Global.SkipDelayedControllerMedia;
        diagnosticRun = new(slot, (DualSenseDevice)device, output.DirectSpeakerUsbipPort, experiment, pulse, forced, recovery, output,
            observeReturn: !pulse && !benchmarking, discovery: hub.GetSwitch2BluetoothDiscoveryStatus().State.ToString());
        string mode = diagnosticRun.Trace.ExperimentEnabled ? "fast" : "standard";
        if (recovery) mode += "-recovery";
        if (bt) mode += "-depth" + DualSenseBluetoothPlayout.Format(forced ?? Global.BluetoothPlaybackDepth);
        if (output.IsGamepadOnly) mode += "-gamepad-only";
        diagnosticRunPath = Path.Combine(diagnosticFolder,
            $"run-{++diagnosticCount:D2}-{device.getConnectionType()}-{(pulse ? "pulse" : "game")}-{mode}.csv");
        hapticsDepthMenuItem.IsEnabled = false;
        hapticsBenchMenuItem.IsEnabled = benchmarking;
        hapticsFastMenuItem.IsEnabled = false;
        hapticsRecoveryMenuItem.IsEnabled = false;
        hapticsExportMenuItem.IsEnabled = false;
        hapticsTraceMenuItem.Header = UiText.Get("Save haptics capture");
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
            logActionStatus.Text = started.Trace.ObservingReturn
                ? "Windows timing is running. The selected depth lasts 60 seconds. Keep playing for 8 more seconds, then save."
                : "Windows timing and haptics are capturing. Return to the game, then save the run here.";
            hapticsTraceMenuItem.IsEnabled = true;
            await Task.Delay(TimeSpan.FromSeconds(started.Trace.CaptureSeconds));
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
            logActionStatus.Text = started.Trace.ObservingReturn
                ? "Capturing 60 seconds at the selected depth, then 8 seconds using Settings. Return to the game, then save here."
                : (started.Trace.ExperimentEnabled ? "Experimental Bluetooth" : "Standard") +
                  " capture for up to 60 seconds. Return to the game, then save the capture here.";
            await Task.Delay(TimeSpan.FromSeconds(started.Trace.CaptureSeconds));
            if (ReferenceEquals(diagnosticRun, started))
                logActionStatus.Text = "Capture ended. Choose Save haptics capture.";
        }
        catch (Exception error) { logActionStatus.Text = $"Could not start capture. {error.Message}"; }
    }

    private async void HapticsBench_Click(object sender, RoutedEventArgs e)
    {
        if (benchmarking)
        {
            stopBenchmark = true;
            logActionStatus.Text = "Stopping after this pulse set.";
            return;
        }
        await BenchmarkAsync();
    }

    private async Task BenchmarkAsync()
    {
        if (diagnosticRun != null || benchmarking) return;
        var devices = App.rootHub?.DS4Controllers.OfType<DualSenseDevice>().ToArray();
        if (devices?.Length != 1)
        {
            logActionStatus.Text = "Connect one DualSense or DualSense Edge.";
            return;
        }
        var device = devices[0];
        var transport = device.getConnectionType();
        bool bt = transport == ConnectionType.BT;
        var sweep = HapticsPlayout.Sweep(bt);
        benchmarking = true;
        stopBenchmark = false;
        hapticsBenchMenuItem.Header = "Stop after current pulse set";
        try
        {
            for (int index = 0; index < sweep.Length; index++)
            {
                if (stopBenchmark || !App.rootHub.DS4Controllers.Contains(device) ||
                    transport != device.getConnectionType())
                {
                    logActionStatus.Text = "Benchmark interrupted. Completed captures are available to export.";
                    return;
                }
                if (!StartHapticsDiagnostic(true, sweep[index])) return;
                var run = diagnosticRun;
                hapticsTraceMenuItem.IsEnabled = false;
                string label = bt ? $"Bluetooth depth {sweep[index]}" : "USB baseline";
                logActionStatus.Text = $"{label} ({index+1}/{sweep.Length}). Leave the controller on the table.";
                await Task.Delay(1200);
                if (!App.rootHub.DS4Controllers.Contains(device) || transport != device.getConnectionType())
                    throw new InvalidOperationException("Controller disconnected.");
                string failure = await run.PlayProbeAsync();
                await SaveHapticsDiagnosticAsync(failure);
                if (diagnosticRun != null || failure != null) return;
                if (run.Result.StopSweep || stopBenchmark || !App.rootHub.DS4Controllers.Contains(device))
                {
                    logActionStatus.Text = $"Benchmark stopped at {label}. {run.Result.Summary}. Export diagnostic ZIP for details.";
                    return;
                }
            }
            logActionStatus.Text = "Benchmark complete. Choose Export diagnostic ZIP and open comparison.csv.";
        }
        catch (Exception error)
        {
            if (diagnosticRun != null) await SaveHapticsDiagnosticAsync(HapticsDiagnosticRun.Failure("Benchmark", error));
            else logActionStatus.Text = $"Benchmark stopped. {error.Message}";
        }
        finally
        {
            benchmarking = false;
            hapticsBenchMenuItem.Header = "Benchmark grip latency";
            hapticsBenchMenuItem.IsEnabled = diagnosticRun == null;
            hapticsTraceMenuItem.IsEnabled = true;
        }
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
            string failure = await started.PlayProbeAsync();
            await SaveHapticsDiagnosticAsync(failure);
        }
        catch (Exception error)
        {
            hapticsTraceMenuItem.IsEnabled = true;
            if (diagnosticRun != null)
                await SaveHapticsDiagnosticAsync(HapticsDiagnosticRun.Failure("Probe", error));
            else logActionStatus.Text = $"Cannot start pulse capture. {error.Message}";
        }
    }

    private async Task SaveHapticsDiagnosticAsync(string failure = null)
    {
        hapticsTraceMenuItem.IsEnabled = false;
        try
        {
            var windowsSave = StopWindowsHapticsTraceAsync();
            await diagnosticRun.SaveAsync(diagnosticRunPath);
            var result = diagnosticRun.Result;
            diagnosticResults.Add(result);
            string windowsStatus = await windowsSave;
            diagnosticRun = null;
            hapticsTraceMenuItem.Header = UiText.Get("Start haptics capture");
            hapticsDepthMenuItem.IsEnabled = true;
            hapticsBenchMenuItem.IsEnabled = true;
            hapticsFastMenuItem.IsEnabled = true;
            hapticsRecoveryMenuItem.IsEnabled = true;
            hapticsPulseMenuItem.IsEnabled = true;
            hapticsWindowsMenuItem.IsEnabled = true;
            hapticsExportMenuItem.IsEnabled = true;
            HapticsPlayout.WriteReport(diagnosticFolder, diagnosticResults);
            logActionStatus.Text = failure == null
                ? $"Capture saved. {result.Summary}. Choose Export diagnostic ZIP. " + windowsStatus
                : $"Pulse playback could not finish. {failure}. Diagnostic data saved. Choose Export diagnostic ZIP.";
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
