using System;
using System.Threading;
using System.Threading.Tasks;
using DS4Windows.InputDevices;

namespace DS4Windows;

internal enum PlaybackReconnectResult { Accepted, Changed, NotObserved, Unverified, Failed }

public partial class ControlService
{
    internal bool CanReconnectForPlayback(int slot, DS4Device source, ViiperOutDevice pad,
        BluetoothPlaybackCheck.Evidence expected)
    {
        if ((uint)slot >= CURRENT_DS4_CONTROLLER_LIMIT || inServiceTask ||
            source is not DualSenseDevice { PrimaryDevice: true, ConnectionType: ConnectionType.BT } ||
            pad is not { IsRuntimeConnected: true } || !ReferenceEquals(DS4Controllers[slot], source) ||
            !ReferenceEquals(outputDevices[slot], pad)) return false;
        return BluetoothPlaybackCheck.CanDisconnect(pad.PlaybackCheck?.Duplicate, expected,
            CanRetainHidHideOnReconnect(source), source.Synced && !source.Charging && !source.IsDisconnecting);
    }

    internal Task<PlaybackReconnectResult> RequestPlaybackReconnectAsync(int slot, DS4Device source,
        ViiperOutDevice pad, BluetoothPlaybackCheck.Evidence expected)
    {
        var check = pad.PlaybackCheck;
        var hid = source?.HidDevice;
        if (check == null || hid == null)
            return Task.FromResult(PlaybackReconnectResult.Changed);

        return VerifyAndDisconnectAsync(
            () => ReferenceEquals(source.HidDevice, hid) && ReferenceEquals(pad.PlaybackCheck, check) &&
                  CanReconnectForPlayback(slot, source, pad, expected),
            () => string.Equals(Global.GetInstanceIdFromDevicePath(hid.DevicePath), expected.HidId, StringComparison.OrdinalIgnoreCase)
                ? check.Recheck(expected) : BluetoothPadOpenState.Unknown,
            source.queueEvent, () => source.DisconnectBT(callRemoval: true));
    }

    // Only the user's click starts a probe. Keep it off the UI and HID threads.
    // A stalled input queue must not disconnect the controller long after the click.
    internal static async Task<PlaybackReconnectResult> VerifyAndDisconnectAsync(Func<bool> current,
        Func<BluetoothPadOpenState> recheck, Action<Action> enqueue, Func<bool> disconnect)
    {
        try
        {
            if (!current()) return PlaybackReconnectResult.Changed;
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            var state = await Task.Run(recheck, timeout.Token).WaitAsync(timeout.Token).ConfigureAwait(false);
            if (state == BluetoothPadOpenState.NotObserved) return PlaybackReconnectResult.NotObserved;
            if (state != BluetoothPadOpenState.Open) return PlaybackReconnectResult.Unverified;
            if (!current()) return PlaybackReconnectResult.Changed;

            var result = new TaskCompletionSource<PlaybackReconnectResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            int claimed = 0;
            using var registration = timeout.Token.Register(() =>
            {
                if (Interlocked.Exchange(ref claimed, 1) == 0) result.TrySetResult(PlaybackReconnectResult.Unverified);
            });
            enqueue(() =>
            {
                if (Interlocked.Exchange(ref claimed, 1) != 0) return;
                try
                {
                    result.TrySetResult(!current() ? PlaybackReconnectResult.Changed :
                        disconnect() ? PlaybackReconnectResult.Accepted : PlaybackReconnectResult.Failed);
                }
                catch (Exception) { result.TrySetResult(PlaybackReconnectResult.Failed); }
            });
            return await result.Task.ConfigureAwait(false);
        }
        catch (Exception) { return PlaybackReconnectResult.Unverified; }
    }
}
