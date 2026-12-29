using System;

namespace DS4Windows;

public sealed partial class ViiperOutDevice
{
    // A launch-time comparison must keep the same descriptor across Restart,
    // hotplug and permanent slots. The recovery banner's one-use trial must
    // still expire with its original connection.
    internal bool IsGamepadOnlySession { get; private init; }
    internal bool CanRestartWithSameInterfaces =>
        !IsAudioOnlySidecar && (!IsGamepadOnly || IsGamepadOnlySession);

    internal static ViiperOutDevice CreateDualSenseOutput(OutContType type, bool gamepadOnlySession)
    {
        var model = type switch
        {
            OutContType.ViiperDualSense => ViiperVirtualDeviceType.DualSense,
            OutContType.ViiperDualSenseEdge => ViiperVirtualDeviceType.DualSenseEdge,
            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };
        return new ViiperOutDevice(type, model, gamepadOnly: gamepadOnlySession)
        {
            IsGamepadOnlySession = gamepadOnlySession
        };
    }
}
