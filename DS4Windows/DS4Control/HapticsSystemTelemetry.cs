using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace DS4Windows;

internal sealed class HapticsSystemTelemetry : IDisposable
{
    private readonly IntPtr query;
    private readonly IntPtr[] counters = new IntPtr[4];
    private readonly Dictionary<int, (long Qpc, TimeSpan Cpu)> previous = new();
    private static readonly string[] CounterPaths =
    [
        @"\Processor(_Total)\% Processor Time", @"\Processor(_Total)\% DPC Time",
        @"\Processor(_Total)\% Interrupt Time", @"\Memory\Pages Input/sec"
    ];

    internal HapticsSystemTelemetry()
    {
        if (PdhOpenQuery(null, IntPtr.Zero, out query) != 0) return;
        for (int i = 0; i < counters.Length; i++)
            if (PdhAddEnglishCounter(query, CounterPaths[i], IntPtr.Zero, out counters[i]) != 0)
                counters[i] = IntPtr.Zero;
        PdhCollectQueryData(query);
    }

    internal async Task CaptureAsync(HapticsTimingTrace trace, int slot, CancellationToken token)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(500));
        while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false))
        {
            long timestamp = Stopwatch.GetTimestamp();
            if (!ReferenceEquals(HapticsTimingTrace.Active, trace))
                return;
            var memory = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
            if (GlobalMemoryStatusEx(ref memory))
                trace.Record(timestamp, HapticsTimingTrace.Stage.SystemPressure, slot, (int)memory.Load,
                    MiB(memory.AvailablePhysical), MiB(memory.TotalPageFile - memory.AvailablePageFile),
                    MiB(memory.TotalPageFile));
            if (query != IntPtr.Zero && PdhCollectQueryData(query) == 0)
                trace.Record(timestamp, HapticsTimingTrace.Stage.SystemCpu, slot,
                    Sample(0, 100), Sample(1, 100), Sample(2, 100), Sample(3, 1));

            uint windowThread = GetWindowThreadProcessId(GetForegroundWindow(), out uint foreground);
            if (foreground > 0 && foreground != (uint)Environment.ProcessId)
            {
                try
                {
                    using Process game = Process.GetProcessById((int)foreground);
                    if (IsKnownGame(game.ProcessName)) SampleProcess(game, true, timestamp, slot, trace, windowThread);
                }
                catch (Exception error) when (error is InvalidOperationException or ArgumentException or System.ComponentModel.Win32Exception) { }
            }
            foreach (Process broker in Process.GetProcessesByName("viiper"))
            {
                using (broker)
                    SampleProcess(broker, false, timestamp, slot, trace);
            }
        }
    }

    internal static int ForegroundPid()
    {
        GetWindowThreadProcessId(GetForegroundWindow(), out uint foreground);
        return (int)foreground;
    }

    internal static bool IsKnownGame(string name) =>
        name.Equals("PBZ", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("Deathloop", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("ProjectPBZ", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("PhantomBladeZero", StringComparison.OrdinalIgnoreCase) ||
        name.StartsWith("Returnal", StringComparison.OrdinalIgnoreCase);

    private void SampleProcess(Process process, bool game, long timestamp, int slot, HapticsTimingTrace trace,
        uint windowThread = 0)
    {
        try
        {
            TimeSpan cpu = process.TotalProcessorTime;
            int cores = -1;
            if (previous.TryGetValue(process.Id, out var old) && timestamp > old.Qpc && cpu >= old.Cpu)
                cores = (int)Math.Round((cpu - old.Cpu).TotalSeconds * 100 * Stopwatch.Frequency / (timestamp - old.Qpc));
            previous[process.Id] = (timestamp, cpu);
            trace.Record(timestamp, game ? HapticsTimingTrace.Stage.GameCpu : HapticsTimingTrace.Stage.BrokerCpu,
                slot, cores, MiB((ulong)process.WorkingSet64), MiB((ulong)process.PrivateMemorySize64),
                process.Threads.Count, process.Id);
            if (game && GetProcessMemoryInfo(process.Handle, out ProcessMemoryCounters counters,
                    (uint)Marshal.SizeOf<ProcessMemoryCounters>()))
            {
                bool ioAvailable = GetProcessIoCounters(process.Handle, out var io);
                trace.Record(timestamp, HapticsTimingTrace.Stage.GamePages, slot, unchecked((int)counters.Faults),
                    ioAvailable ? MiB(io.ReadBytes) : -1, ioAvailable ? MiB(io.WriteBytes) : -1,
                    sequence: process.Id);
            }
            // Reuse the same process snapshot. The window owner need not be
            // the render thread. A wait sample alone cannot prove a hang.
            if (game && windowThread != 0)
            {
                foreach (ProcessThread thread in process.Threads)
                {
                    if ((uint)thread.Id != windowThread) continue;
                    var state = thread.ThreadState;
                    int wait = state == System.Diagnostics.ThreadState.Wait ? (int)thread.WaitReason : -1;
                    trace.Record(timestamp, HapticsTimingTrace.Stage.GameWindowThread, slot,
                        thread.Id, (int)state, wait, sequence: process.Id);
                    break;
                }
            }
        }
        catch (Exception error) when (error is InvalidOperationException or ArgumentException or System.ComponentModel.Win32Exception) { }
    }

    internal static string DescribeBluetoothDrivers()
    {
        try
        {
            using var search = new ManagementObjectSearcher(
                "SELECT DeviceID,DeviceName,DriverVersion,DriverDate FROM Win32_PnPSignedDriver WHERE DeviceClass='BLUETOOTH'");
            using var results = search.Get();
            var lines = new List<string>();
            foreach (ManagementObject driver in results)
            {
                using (driver)
                {
                    // Collect local USB radios (including onboard radios attached
                    // over USB). Exclude paired devices and their identifiers.
                    if (driver["DeviceID"] is not string id || !id.StartsWith(@"USB\VID_", StringComparison.OrdinalIgnoreCase))
                        continue;
                    string date = driver["DriverDate"]?.ToString();
                    lines.Add($"{driver["DeviceName"]} | {driver["DriverVersion"]} | {date?[..Math.Min(8, date.Length)]}");
                }
            }
            return lines.Count == 0 ? "No USB-connected radios reported by WMI." : string.Join(Environment.NewLine, lines.Distinct());
        }
        catch (Exception error) when (error is ManagementException or UnauthorizedAccessException or COMException)
        { return "Radio metadata unavailable."; }
    }

    public void Dispose()
    {
        if (query != IntPtr.Zero) PdhCloseQuery(query);
    }

    private int Sample(int index, int scale) =>
        counters[index] != IntPtr.Zero && PdhGetFormattedCounterValue(counters[index], 0x200, IntPtr.Zero, out var data) == 0 &&
        data.Status <= 1 && double.IsFinite(data.Value) && data.Value >= 0
            ? (int)Math.Min(int.MaxValue, Math.Round(data.Value * scale)) : -1;

    private static int MiB(ulong bytes) => (int)Math.Min((ulong)int.MaxValue, bytes >> 20);

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length, Load;
        public ulong TotalPhysical, AvailablePhysical, TotalPageFile, AvailablePageFile,
            TotalVirtual, AvailableVirtual, AvailableExtendedVirtual;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessMemoryCounters
    {
        public uint Size, Faults;
        public UIntPtr PeakWorkingSet, WorkingSet, QuotaPeakPaged, QuotaPaged, QuotaPeakNonPaged, QuotaNonPaged, Pagefile, PeakPagefile;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IoCounters
    {
        public ulong ReadOps, WriteOps, OtherOps, ReadBytes, WriteBytes, OtherBytes;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Counter { public uint Status; public double Value; }

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhOpenQuery(string dataSource, IntPtr userData, out IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr userData, out IntPtr counter);
    [DllImport("pdh.dll")]
    private static extern uint PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll")]
    private static extern uint PdhCloseQuery(IntPtr query);
    [DllImport("pdh.dll")]
    private static extern uint PdhGetFormattedCounterValue(IntPtr counter, uint format, IntPtr type, out Counter result);
    [DllImport("kernel32.dll")]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
    [DllImport("kernel32.dll", EntryPoint = "K32GetProcessMemoryInfo")]
    private static extern bool GetProcessMemoryInfo(IntPtr process, out ProcessMemoryCounters counters, uint size);
    [DllImport("kernel32.dll")]
    private static extern bool GetProcessIoCounters(IntPtr process, out IoCounters counters);
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
}
