using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using DS4Windows.InputDevices;

namespace DS4Windows;

// Bound to one physical connection and one VIIPER playback endpoint. Only a
// foreground playback client is eligible. Never poll process handles.
internal sealed class BluetoothPlaybackCheck : IDisposable
{
    internal sealed record Evidence(int Pid, string HidId, BluetoothPadOpenState State, bool Early, bool Retained,
        long ProcessStart);
    internal readonly record struct Interruption(int Pid, long ProcessStart, long At)
    {
        // Allow a single retry past the one-second request throttle. Check
        // freshness again on the worker in case the pool was starved.
        internal bool Fresh(int pid, long now) =>
            pid == Pid && ProcessStart > 0 && At > 0 && now - At is >= 0 and < 1_500_000;
    }
    private Interruption pending;
    private Process observedClient;
    private readonly DualSenseDevice device;
    private readonly int slot, port;
    private Task<Evidence> probe;
    private Evidence result;
    private int previousPid;
    private bool checkedBurst;
    private WeakReference<HapticsTimingTrace> previousTrace;
    private long lastRequest;
    private int lastPlaybackPid;
    private long lastActive;

    internal BluetoothPlaybackCheck(DualSenseDevice device, int slot, int port)
    {
        this.device = device;
        this.slot = slot;
        this.port = port;
    }

    internal static bool Eligible(int pid, bool knownGame, bool capturing,
        Interruption interruption = default, long started = 0, long now = 0) =>
        pid > 0 && pid != Environment.ProcessId && (knownGame || capturing ||
            interruption.Fresh(pid, now) && interruption.ProcessStart == started);

    // Only the monitor's confirmed interruption on this device can admit
    // another client. A burst of short audio sessions alone is insufficient.
    internal void ConfirmInterruption(int pid, long started, long now)
    {
        if (pid > 0 && pid != Environment.ProcessId && started > 0 && Duplicate?.Pid != pid)
            pending = new(pid, started, now);
    }

    // The session owns the notice. Pausing the game can stop audio for
    // minutes without closing its physical HID handle. Only a new positive
    // check at click time can authorise a disconnect.
    internal Evidence Duplicate => Volatile.Read(ref result);

    internal static bool CanDisconnect(Evidence observation, Evidence expected, bool retained, bool ready) =>
        observation is { Retained: true, State: BluetoothPadOpenState.Open, Pid: > 0, ProcessStart: > 0 } &&
        ReferenceEquals(observation, expected) && retained && ready;

    internal void UpdateObservation(Evidence sample)
    {
        var previous = Duplicate;
        if (sample == previous) return; // Preserve the identity of the same incident.
        if (sample.State == BluetoothPadOpenState.Unknown && previous != null &&
            previous.Pid == sample.Pid && previous.ProcessStart == sample.ProcessStart &&
            previous.HidId == sample.HidId) return;
        Volatile.Write(ref result, sample is { State: BluetoothPadOpenState.Open, ProcessStart: > 0, Pid: > 0 }
            ? sample : null);
    }

    // Runs once per manual request on a pool thread. A late negative result
    // must never clear a newer game's notice.
    internal BluetoothPadOpenState Recheck(Evidence expected)
    {
        if (expected == null || !ReferenceEquals(Duplicate, expected)) return BluetoothPadOpenState.Unknown;
        var state = BluetoothPadOpenProbe.Recheck(expected);
        if (state == BluetoothPadOpenState.NotObserved)
            Interlocked.CompareExchange(ref result, null, expected);
        AppLogger.LogToGui($"Controller {slot + 1} Bluetooth reconnect check for playback PID {expected.Pid}: {state}.", false);
        return state;
    }

    internal void Observe(PlaybackSessions.Change change)
    {
        if (pending.Pid == change.Pid &&
            change.State is PlaybackSessions.Kind.Disconnected or PlaybackSessions.Kind.Expired)
            pending = default;
        if (change.Pid > 0 && change.Pid != Environment.ProcessId &&
            change.State == PlaybackSessions.Kind.Active)
        {
            if (pending.Pid != change.Pid) pending = default;
            lastActive = PlaybackRestartPolicy.Microseconds(change.At);
            lastPlaybackPid = change.Pid;
        }
        if (change.State is PlaybackSessions.Kind.Error or PlaybackSessions.Kind.Removed
            or PlaybackSessions.Kind.Exclusive)
        {
            lastPlaybackPid = 0;
            ForgetClient();
        }
    }

    private void ForgetClient()
    {
        pending = default;
        Volatile.Write(ref result, null);
        observedClient?.Dispose();
        observedClient = null;
        previousPid = 0;
        checkedBurst = false;
    }

    public void Dispose() => ForgetClient();

    // Windows can keep inactive audio sessions after an application exits.
    // Watch the identified process only for a positive match. Never transfer
    // an observation to a different process that inherited its PID.
    private bool WatchClient(Evidence observation)
    {
        observedClient?.Dispose();
        observedClient = null;
        if (observation == null) return true;
        try
        {
            observedClient = Process.GetProcessById(observation.Pid);
            observedClient.EnableRaisingEvents = true;
            return observedClient.StartTime.ToFileTimeUtc() == observation.ProcessStart && !observedClient.HasExited;
        }
        catch (Exception) { return false; }
    }

    // Called by the session worker, never by an audio or HID callback.
    internal void Tick(PlaybackSessions sessions, long now, HapticsTimingTrace trace, int burstPid)
    {
        if (previousPid != 0 && !sessions.HasClient(previousPid)) ForgetClient();
        if (observedClient != null)
        {
            try { if (observedClient.HasExited) ForgetClient(); }
            catch (Exception) { ForgetClient(); }
        }
        if (probe != null)
        {
            if (!probe.IsCompleted) return;
            var completed = probe.GetAwaiter().GetResult();
            probe = null;
            if (completed != null && previousPid == completed.Pid)
            {
                UpdateObservation(completed);
                if (!WatchClient(Duplicate))
                {
                    ForgetClient();
                    return;
                }
                AppLogger.LogToGui($"Controller {slot + 1} Bluetooth access check for playback PID {completed.Pid}: " +
                    $"{completed.State}, protected before normal scan={completed.Early}, retained={completed.Retained}.", false);
                Record(completed, trace);
            }
        }
        if (Program.rootHub is not { running: true, inServiceTask: false } ||
            device.CurrentExclusiveStatus != DS4Device.ExclusiveStatus.HidHideAffected) return;
        int pid = HapticsSystemTelemetry.ForegroundPid();
        if (pid <= 0 || pid == Environment.ProcessId || !sessions.HasClient(pid)) return;
        if (!TryBeginCheck(pid, now, trace, burstPid, sessions.IsPlaying, out var interruption)) return;
        bool capturing = trace != null;
        probe = Task.Run(() => Check(pid, capturing, interruption));
    }

    internal bool TryBeginCheck(int pid, long now, HapticsTimingTrace trace, int burstPid,
        Func<int, bool> isPlaying, out Interruption interruption)
    {
        interruption = default;
        bool first = previousPid != pid;
        bool newTrace = trace != null && (previousTrace == null ||
            !previousTrace.TryGetTarget(out var previous) || !ReferenceEquals(trace, previous));
        bool burst = pid == burstPid && !checkedBurst;
        bool confirmed = pending.Fresh(pid, now);
        if ((!first && !newTrace && !burst && !confirmed) || now - lastRequest < 1_000_000) return false;
        // Unlike known games and manual captures, a name-independent check
        // requires current playback, even after a recent Active event.
        if (confirmed)
        {
            if (!isPlaying(pid)) return false;
            interruption = pending;
            pending = default;
        }
        else if (!(lastPlaybackPid == pid && now - lastActive is >= 0 and < 1_000_000)
                 && !isPlaying(pid)) return false;
        if (first) ForgetClient();
        lastRequest = now;
        previousPid = pid;
        previousTrace = trace == null ? null : new(trace);
        checkedBurst |= pid == burstPid;
        return true;
    }

    private void Record(Evidence value, HapticsTimingTrace trace) =>
        trace?.Record(Stopwatch.GetTimestamp(), HapticsTimingTrace.Stage.BluetoothPadAccess, slot,
            value.Pid, (int)value.State, value.Early ? 1 : 0, value.Retained ? 1 : 0, port);

    private Evidence Check(int pid, bool capturing, Interruption interruption)
    {
        try
        {
            var service = Program.rootHub;
            if (service == null || !ReferenceEquals(service.DS4Controllers[slot], device) ||
                device.IsRemoved || device.IsRemoving || device.HidDevice == null) return null;
            using var client = Process.GetProcessById(pid);
            long started = client.StartTime.ToFileTimeUtc();
            if (device.ConnectionType != ConnectionType.BT || !DS4Devices.isExclusiveMode ||
                !Global.hidHideInstalled || device.HidHideSetupFailed ||
                device.CurrentExclusiveStatus != DS4Device.ExclusiveStatus.HidHideAffected ||
                !Eligible(pid, HapticsSystemTelemetry.IsKnownGame(client.ProcessName), capturing,
                    interruption, started, PlaybackRestartPolicy.Microseconds(Stopwatch.GetTimestamp()))) return null;
            bool early = service.WasEarlyHidHideProtected(device);
            bool retained = service.CanRetainHidHideOnReconnect(device);
            var id = Global.GetInstanceIdFromDevicePath(device.HidDevice.DevicePath);
            var state = BluetoothPadOpenProbe.Observe(pid, id, started);
            if (client.HasExited || !ReferenceEquals(service.DS4Controllers[slot], device) ||
                device.IsRemoved || device.IsRemoving) return null;
            return new Evidence(pid, id, state, early, retained, started);
        }
        catch (Exception)
        {
            // Protected processes, device removal and game exit are inconclusive.
            return null;
        }
    }
}
