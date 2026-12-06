using System;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Threading.Tasks;

namespace DS4Windows;

// Explicitly opt-in. The kernel trace is saved separately because it can
// include information about other processes, paths and connected devices.
internal sealed class HapticsWindowsTrace
{
    private readonly string name = "DS4Haptics164-" + Guid.NewGuid().ToString("N");
    private readonly string path;
    private HapticsWindowsTrace(string path) => this.path = path;

    private const string Profile = """
        <?xml version="1.0" encoding="utf-8"?>
        <WindowsPerformanceRecorder Version="1.0" Author="DS4Windows">
          <Profiles>
            <SystemCollector Id="SchedulerCollector" Name="DS4Windows Haptics Scheduler Collector">
              <BufferSize Value="128"/>
              <Buffers Value="512"/>
            </SystemCollector>
            <EventCollector Id="BluetoothCollector" Name="DS4Windows Haptics Bluetooth Collector">
              <BufferSize Value="64"/>
              <Buffers Value="64"/>
            </EventCollector>
            <SystemProvider Id="Scheduling">
              <Keywords>
                <Keyword Value="ProcessThread"/>
                <Keyword Value="Loader"/>
                <Keyword Value="CSwitch"/>
                <Keyword Value="ReadyThread"/>
                <Keyword Value="DPC"/>
                <Keyword Value="Interrupt"/>
                <Keyword Value="HardFaults"/>
                <Keyword Value="DiskIO"/>
              </Keywords>
            </SystemProvider>
            <EventProvider Id="Bluetooth" Name="8A1F9517-3A8C-4A9E-A018-4F17A200F277" Level="4"/>
            <EventProvider Id="Hid" Name="6465DA78-E7A0-4F39-B084-8F53C7C30DC6" Level="4"/>
            <EventProvider Id="FramePresentation" Name="CA11C036-0102-4A2D-A6AD-F03CFED5D3C9" Level="4"/>
            <Profile Id="DS4Haptics.Light.Memory" Name="DS4Haptics" Description="DS4Windows issue 164 scheduling, presentation, Bluetooth and HID events" LoggingMode="Memory" DetailLevel="Light">
              <Collectors>
                <SystemCollectorId Value="SchedulerCollector">
                  <SystemProviderId Value="Scheduling"/>
                </SystemCollectorId>
                <EventCollectorId Value="BluetoothCollector">
                  <EventProviders>
                    <EventProviderId Value="Bluetooth"/>
                    <EventProviderId Value="Hid"/>
                    <EventProviderId Value="FramePresentation"/>
                  </EventProviders>
                </EventCollectorId>
              </Collectors>
            </Profile>
          </Profiles>
        </WindowsPerformanceRecorder>
        """;

    internal static async Task<HapticsWindowsTrace> StartAsync(string path)
    {
        using var identity = WindowsIdentity.GetCurrent();
        if (!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))
            throw new InvalidOperationException("Run this test build as administrator for Windows timing, or use the regular capture.");
        var trace = new HapticsWindowsTrace(path);
        string profile = Path.ChangeExtension(path, ".wprp");
        File.WriteAllText(profile, Profile);
        try
        {
            await trace.RunAsync("-start", profile + "!DS4Haptics.light").ConfigureAwait(false);
            return trace;
        }
        catch
        {
            await trace.TryCancelAsync().ConfigureAwait(false);
            throw;
        }
        finally { File.Delete(profile); }
    }

    internal Task MarkAsync(long qpc) => RunAsync("-marker", $"DS4Windows issue 164 start QPC {qpc}");

    internal async Task SaveAsync()
    {
        try { await RunAsync("-stop", path, "DS4Windows issue 164", "-skipPdbGen", "-compress").ConfigureAwait(false); }
        catch
        {
            await TryCancelAsync().ConfigureAwait(false);
            throw;
        }
    }

    internal async Task TryCancelAsync()
    {
        try { await RunAsync("-cancel").ConfigureAwait(false); }
        catch (InvalidOperationException) { }
    }

    private async Task RunAsync(params string[] options)
    {
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "wpr.exe"))
        {
            CreateNoWindow = true,
            UseShellExecute = false
        };
        foreach (string option in options) start.ArgumentList.Add(option);
        start.ArgumentList.Add("-instancename");
        start.ArgumentList.Add(name);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Windows Performance Recorder could not start.");
        await process.WaitForExitAsync().ConfigureAwait(false);
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"Windows Performance Recorder returned 0x{process.ExitCode:X8}.");
    }
}
