using System;
using System.Diagnostics;

namespace DS4Windows;

// Keep the ordinary launch and inherited pacer defaults in sync. Read once per
// process. The diagnostic launchers can still explicitly opt out for comparison.
internal static class BluetoothDeliveryDiagnostics
{
    internal static readonly bool SuppressDiscovery =
        Environment.GetEnvironmentVariable("DS4W_164_SKIP_DISCOVERY") == "1";

    internal static bool EnabledByDefault(string value) => value is null or "1";

    internal static readonly bool ReserveMedia =
        EnabledByDefault(Environment.GetEnvironmentVariable("DS4W_164_RESERVE_MEDIA"));

    internal static readonly bool StartupReserve =
        EnabledByDefault(Environment.GetEnvironmentVariable("DS4W_164_STARTUP_RESERVE"));

    internal static readonly bool CheckDuplicate =
        EnabledByDefault(Environment.GetEnvironmentVariable("DS4W_164_CHECK_DUPLICATE"));

    // At most 1.5 ms of a 10.67 ms block. Only reserve a real, ready V5
    // carrier. A missing or deferred media block must never hold up controls.
    internal static readonly long GuardTicks = Math.Max(1, Stopwatch.Frequency * 3 / 2000);
    internal static bool InGuard(long now, long due) =>
        now > 0 && due > now && due - now <= GuardTicks;

    internal static bool OverrideActive(long window, long at) =>
        window > 0 && at >= window && at - window < Stopwatch.Frequency * HapticsTimingTrace.DurationSeconds;
}
