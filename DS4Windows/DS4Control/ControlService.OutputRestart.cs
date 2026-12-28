using System.Threading;
using static DS4Windows.Global;

namespace DS4Windows;

public partial class ControlService
{
    // Never start a new physical session, change hiding rules or restart
    // the service here. The same physical owner must survive the transaction.
    private bool CanKeepInput(int slot, DS4Device source, OutContType type) =>
        running && !inServiceTask && (uint)slot < CURRENT_DS4_CONTROLLER_LIMIT &&
        ReferenceEquals(DS4Controllers[slot], source) &&
        source is { PrimaryDevice: true, IsRemoved: false, IsRemoving: false,
            HidHideSetupFailed: false, CurrentExclusiveStatus: DS4Device.ExclusiveStatus.HidHideAffected } &&
        DS4Devices.isExclusiveMode && Global.hidHideInstalled &&
        hidHideManagedDevices.HasLiveBinding(source) && !useDInputOnly[slot] && !getDInputOnly(slot) &&
        Volatile.Read(ref gameBarCompatibilityRoutingActive[slot]) == 0 &&
        ResolveOutput(slot, Global.OutContType[slot]) == type;

    internal ViiperOutDevice RestartTarget(int slot, DS4Device source)
    {
        if ((uint)slot >= CURRENT_DS4_CONTROLLER_LIMIT ||
            outputDevices[slot] is not ViiperOutDevice { IsRuntimeConnected: true,
                IsGamepadOnly: false, IsAudioOnlySidecar: false } output ||
            !CanKeepInput(slot, source, output.OutputType)) return null;
        // A joined input can publish the same output in two slots.
        for (int i = 0; i < outputDevices.Length; i++)
            if (i != slot && ReferenceEquals(outputDevices[i], output)) return null;
        return output;
    }

    internal bool RestartOutput(int slot, DS4Device source, ViiperOutDevice expected)
    {
        if (expected == null || (uint)slot >= CURRENT_DS4_CONTROLLER_LIMIT) return false;
        lock (serviceLifecycleLock)
        {
            if (!ProfileMutationGate.TryEnter(slot, out var gate)) return false;
            using var profile = gate;
            if (!ReferenceEquals(RestartTarget(slot, source), expected)) return false;

            bool Current() => CanKeepInput(slot, source, expected.OutputType);
            LogDebug($"Controller {slot + 1} restarting virtual {expected.OutputType.ToDisplayName()} with the physical HidHide session retained.");
            try
            {
                if (!outputslotMan.TryRestartBoundOutput(expected, slot, outputDevices, Current)) return false;
                if (!Current() || outputDevices[slot] is not ViiperOutDevice { IsRuntimeConnected: true } fresh ||
                    ReferenceEquals(expected, fresh) || !outputslotMan.IsExactBoundOutput(fresh, slot)) return false;
                // USB playback, microphone and feature routing must resolve the
                // replacement without a profile reload or an input disconnect.
                CheckProfileColdOptions(slot, source);
                return Current() && ReferenceEquals(outputDevices[slot], fresh) && fresh.IsRuntimeConnected;
            }
            finally
            {
                if (ReferenceEquals(DS4Controllers[slot], source) && outputDevices[slot] == null)
                {
                    activeOutDevType[slot] = OutContType.None;
                    useDInputOnly[slot] = true;
                    var attempt = new ControllerVirtualOutputAttempt(source, expected.OutputType);
                    attempt.MarkFailed();
                    Volatile.Write(ref virtualOutputAttempts[slot], attempt);
                }
            }
        }
    }
}
