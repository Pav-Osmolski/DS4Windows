using System;
using System.Diagnostics;

namespace DS4Windows;

// Issue #164 A/B switches. Freeze once per process (including the inherited
// pacer environment). Never write device options, profiles or adapter state.
internal static class BluetoothDeliveryDiagnostics
{
    internal static readonly bool SuppressDiscovery =
        Environment.GetEnvironmentVariable("DS4W_164_SKIP_DISCOVERY") == "1";
    internal static readonly bool ReserveMedia =
        Environment.GetEnvironmentVariable("DS4W_164_RESERVE_MEDIA") == "1";

    internal static readonly bool StartupReserve =
        Environment.GetEnvironmentVariable("DS4W_164_STARTUP_RESERVE") == "1";

    // At most 1.5 ms of a 10.67 ms block. Only reserve a real, ready V5
    // carrier. A missing or deferred media block must never hold up controls.
    internal static readonly long GuardTicks = Math.Max(1, Stopwatch.Frequency * 3 / 2000);
    internal static bool InGuard(long now, long due) =>
        now > 0 && due > now && due - now <= GuardTicks;

    internal static bool OverrideActive(long window, long at) =>
        window > 0 && at >= window && at - window < Stopwatch.Frequency * HapticsTimingTrace.DurationSeconds;
}
