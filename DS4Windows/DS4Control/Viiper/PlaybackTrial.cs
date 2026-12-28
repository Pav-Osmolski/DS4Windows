using System;
using System.Diagnostics;
using System.Threading;

namespace DS4Windows;

// One consent for one specific controller during the next service start.
// No change to the saved profile, driver, endpoint state or current connection.
internal sealed record PlaybackTrial(int Slot, string Address, OutContType Type, int Pid, long Requested)
{
    internal bool Matches(int slot, string address, OutContType type, long now, bool gameExited) =>
        gameExited && Pid > 0 && slot == Slot && Slot >= 0 && Slot < ControlService.MAX_DS4_CONTROLLER_COUNT &&
        type == Type && Type is OutContType.ViiperDualSense or OutContType.ViiperDualSenseEdge &&
        now >= Requested && Stopwatch.GetElapsedTime(Requested, now) < TimeSpan.FromMinutes(5) &&
        !string.IsNullOrWhiteSpace(address) && DS4Device.isValidSerial(address) &&
        string.Equals(Address, address, StringComparison.OrdinalIgnoreCase);

    internal bool GameExited()
    {
        try
        {
            using var process = Process.GetProcessById(Pid);
            return process.HasExited;
        }
        catch (ArgumentException) { return true; }
        catch (Exception) { return false; }
    }
}
