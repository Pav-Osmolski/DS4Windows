using System;
using System.Diagnostics;

namespace DS4Windows;

// The app and its isolated audio writer must use the same delivery policy.
internal static class BluetoothDeliveryDiagnostics
{
    internal static readonly bool ReserveMedia = true;
    internal static readonly bool StartupReserve = true;
    internal static readonly bool CheckDuplicate = true;

    // At most 1.5 ms of a 10.67 ms block. Only reserve a real, ready V5
    // carrier. A missing or deferred media block must never hold up controls.
    internal static readonly long GuardTicks = Math.Max(1, Stopwatch.Frequency * 3 / 2000);
    internal static bool InGuard(long now, long due) =>
        now > 0 && due > now && due - now <= GuardTicks;

    internal static bool OverrideActive(long window, long at) =>
        window > 0 && at >= window && at - window < Stopwatch.Frequency * HapticsTimingTrace.DurationSeconds;
}
