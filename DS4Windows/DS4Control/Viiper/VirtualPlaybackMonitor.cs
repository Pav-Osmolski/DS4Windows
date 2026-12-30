using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using DS4Windows.InputDevices;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace DS4Windows;

// Observe by default. Never touch the Windows default, physical
// speakers, endpoint volume or the HID/VIIPER transport threads.
internal sealed class VirtualPlaybackMonitor : IDisposable
{
    internal enum Mode { Off, Observe, Auto }
    internal enum Action { Watching, Confirmed, Holding, Quiet, Timeout, Exclusive, OwnerExited, Failed, Retired, Unavailable, Interrupted, ApplicationBurst = 14 }
    internal static readonly Mode Configured = ResolveMode(Environment.GetEnvironmentVariable("DS4W_164_PLAYBACK_RECOVERY"));

    // No silent playback client unless the experimental launcher explicitly requests it.
    internal static Mode ResolveMode(string value) => value switch
    {
        null or "observe" => Mode.Observe,
        "auto" => Mode.Auto,
        "prime" => Mode.Observe, // Older launchers now get passive observation.
        _ => Mode.Off
    };

    private readonly int port, slot;
    private readonly Mode mode;
    private readonly Func<bool> current;
    private readonly Func<JsonElement> read;
    private readonly CancellationTokenSource stop = new();
    private readonly long started = Stopwatch.GetTimestamp();
    private readonly DualSenseDevice device;
    private BluetoothPlaybackCheck access;
    internal BluetoothPlaybackCheck PlaybackCheck => IsCurrent ? Volatile.Read(ref access) : null;
    private int affected;
    private long foundAt;
    private int firstLookupError;
    internal PlaybackFeedback Feedback { get; } = new();
    internal int AffectedPid => IsCurrent ? Volatile.Read(ref affected) : 0;
    internal Task Completion { get; }
    private static long Now => PlaybackRestartPolicy.Microseconds(Stopwatch.GetTimestamp());
    private bool Live => !stop.IsCancellationRequested && current();

    internal VirtualPlaybackMonitor(int port, int slot, Mode mode, Func<bool> current, Func<JsonElement> read,
        DualSenseDevice device = null)
    {
        this.port = port;
        this.slot = slot;
        this.mode = mode;
        this.current = current;
        this.read = read;
        this.device = device;
        Completion = Task.Factory.StartNew(Watch, CancellationToken.None,
            TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    internal bool IsCurrent => !Completion.IsCompleted && Live;
    public void Dispose()
    {
        // Never join an audio worker from the connection or feedback lock.
        try { stop.Cancel(); }
        catch (ObjectDisposedException) { }
    }

    private void Watch()
    {
        try
        {
            if (mode == Mode.Off || port <= 0 || read == null) return;
            using var devices = new MMDeviceEnumerator();
            while (Live)
            {
                using var endpoint = DualSenseUsbHapticsPassthrough.FindVirtualEndpoint(devices, port);
                if (endpoint != null && Live)
                {
                    if (foundAt == 0) foundAt = Stopwatch.GetTimestamp();
                    try { WatchEndpoint(devices, endpoint); }
                    catch (System.Runtime.InteropServices.COMException error)
                    {
                        // Device arrival can precede the Windows session manager.
                        if (firstLookupError == 0) firstLookupError = error.HResult;
                        Report(Action.Unavailable, detail: error.HResult);
                    }
                }
                bool early = mode == Mode.Observe && Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(4);
                if (stop.Token.WaitHandle.WaitOne(early ? 50 : 1000)) return;
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        catch (Exception error) { Report(Action.Unavailable, detail: error.HResult); }
        finally { stop.Dispose(); }
    }

    private void Report(Action action, int pid = 0, int cycles = 0, int detail = 0)
    {
        HapticsTimingTrace.Active?.Record(Stopwatch.GetTimestamp(),
            HapticsTimingTrace.Stage.PlaybackRecovery, slot, pid, (int)action, cycles, detail, port);
    }

    private void WatchEndpoint(MMDeviceEnumerator devices, MMDevice endpoint)
    {
        using var sessions = new PlaybackSessions(endpoint);
        var clients = new Dictionary<int, PlaybackRestartPolicy>();
        long nextQuery = 0, heldSince = 0, blockedUntil = 0, lastCandidate = 0;
        long nextHealthCheck = 0;
        int owner = 0;
        bool attempted = false;
        SilentPlayback hold = null;
        Process process = null;
        HapticsTimingTrace observed = null;
        PlaybackRouteObserver routes = null;
        PlaybackInterruption incident = null;
        Process affectedGame = null;
        long readyAt = Stopwatch.GetTimestamp();
        using var check = device?.ConnectionType == ConnectionType.BT &&
            BluetoothDeliveryDiagnostics.CheckDuplicate
                ? new BluetoothPlaybackCheck(device, slot, port) : null;
        Volatile.Write(ref access, check);
        int burstPid = 0;

        void Release(Action reason)
        {
            if (hold == null) return;
            Report(reason, owner);
            var previous = hold;
            hold = null;
            process?.Dispose();
            process = null;
            previous.Dispose();
        }

        try
        {
            while (Live)
            {
                var trace = HapticsTimingTrace.Active;
                if (!ReferenceEquals(trace, observed))
                {
                    routes?.Dispose();
                    routes = trace == null ? null : new PlaybackRouteObserver(slot, port, device, started);
                    observed = trace;
                    Report(Action.Watching, detail: (int)mode);
                    if (hold != null) Report(Action.Holding, owner);
                    trace?.Record(Stopwatch.GetTimestamp(), HapticsTimingTrace.Stage.PlaybackOpen, slot,
                        device?.ConnectionType == ConnectionType.USB ? 1 : 0,
                        (int)Stopwatch.GetElapsedTime(started, foundAt).TotalMicroseconds,
                        (int)Stopwatch.GetElapsedTime(foundAt, readyAt).TotalMicroseconds,
                        firstLookupError, port, readyAt);
                }

                if (sessions.TryRead(out var change, 100, stop.Token) && Live)
                {
                    if (change.State == PlaybackSessions.Kind.Created) continue;
                    check?.Observe(change);
                    HapticsTimingTrace.Active?.Record(change.At, HapticsTimingTrace.Stage.PlaybackSession,
                        slot, change.Pid, (int)change.State, change.Session, port);
                    if (change.State == PlaybackSessions.Kind.Removed) return;
                    if (change.Pid != Environment.ProcessId)
                        incident?.State(change.Pid, change.Session, change.State, PlaybackRestartPolicy.Microseconds(change.At));
                    if (change.State is PlaybackSessions.Kind.Exclusive or PlaybackSessions.Kind.Error)
                    {
                        Release(change.State == PlaybackSessions.Kind.Exclusive ? Action.Exclusive : Action.Failed);
                        incident = null;
                        clients.Clear();
                        blockedUntil = Now + PlaybackRestartPolicy.QuietUs;
                    }
                    if (change.Pid > 0 && change.Pid != Environment.ProcessId &&
                        change.State is PlaybackSessions.Kind.Active or PlaybackSessions.Kind.Inactive)
                    {
                        long at = PlaybackRestartPolicy.Microseconds(change.At);
                        if (!clients.TryGetValue(change.Pid, out var policy) && clients.Count < 128)
                            clients.Add(change.Pid, policy = new PlaybackRestartPolicy());
                        policy?.OnState(change.Session, change.State == PlaybackSessions.Kind.Active, at);
                        if (policy != null && policy.Candidate(Now))
                        {
                            lastCandidate = at;
                            burstPid = change.Pid;
                            // Windows can cycle game sessions without reselecting the USB
                            // interface. Keep the VIIPER streak as independent evidence.
                            if (affectedGame == null && at >= blockedUntil &&
                                PlaybackInterruption.TryArm(ref incident, policy, change.Pid, change.Session, at))
                                Report(Action.ApplicationBurst, change.Pid, policy.Cycles);

                            if (!attempted && hold == null && at >= nextQuery && at >= blockedUntil)
                            {
                                // Only query after a burst, on this worker. The bound snapshot
                                // rejects a replaced stream both before and after the request.
                                nextQuery = at + 250_000;
                                JsonElement snapshot;
                                try { snapshot = read(); }
                                catch (Exception) { snapshot = default; }
                                if (Live && policy.Confirmed(snapshot, Now, out int streak))
                                {
                                    attempted = true;
                                    owner = change.Pid;
                                    Report(Action.Confirmed, owner, policy.Cycles, streak);
                                    if (mode == Mode.Auto)
                                    {
                                        try
                                        {
                                            process = Process.GetProcessById(owner);
                                            if (!Live) return;
                                            if (process.HasExited)
                                            {
                                                process.Dispose();
                                                process = null;
                                                Report(Action.OwnerExited, owner);
                                                continue;
                                            }
                                            hold = new SilentPlayback(devices, endpoint.ID, port, () => Live);
                                            heldSince = Now;
                                            Report(Action.Holding, owner, policy.Cycles, streak);
                                        }
                                        catch (Exception error)
                                        {
                                            process?.Dispose();
                                            process = null;
                                            Report(Action.Failed, owner, detail: error.HResult);
                                        }
                                    }
                                }
                            }
                        }
                    }
                }

                long now = Now;
                if (now < nextHealthCheck) continue;
                nextHealthCheck = now + 100_000;
                check?.Tick(sessions, now, trace, now - lastCandidate <= 1_000_000 ? burstPid : 0);
                if (routes != null)
                {
                    try { routes.Poll(devices, sessions, trace, now); }
                    catch (Exception)
                    {
                        routes.Dispose();
                        routes = null;
                        Report(Action.Unavailable);
                    }
                }
                if (affectedGame != null && affectedGame.HasExited)
                {
                    Volatile.Write(ref affected, 0);
                    affectedGame.Dispose();
                    affectedGame = null;
                }
                if (incident?.Expired(now) == true) incident = null;
                if (incident != null && incident.Check(now, HapticsSystemTelemetry.ForegroundPid(), Feedback))
                {
                    Process candidate = null;
                    try
                    {
                        candidate = Process.GetProcessById(incident.Pid);
                        if (candidate.Id != Environment.ProcessId &&
                            (device?.ConnectionType != ConnectionType.USB || PlaybackInterruption.FreshUsb(read(), Now)) &&
                            !candidate.HasExited && Live && Feedback.Interrupted(Now) &&
                            HapticsSystemTelemetry.ForegroundPid() == incident.Pid)
                        {
                            affectedGame = candidate;
                            candidate = null;
                            Volatile.Write(ref affected, incident.Pid);
                            Report(Action.Interrupted, incident.Pid, clients[incident.Pid].Cycles);
                            check?.ConfirmInterruption(incident.Pid, affectedGame.StartTime.ToFileTimeUtc(), now);
                        }
                    }
                    catch (Exception error) { Report(Action.Unavailable, detail: error.HResult); }
                    finally { candidate?.Dispose(); }
                    incident = null;
                }
                if (hold != null)
                {
                    if (!hold.Playing) Release(Action.Failed);
                    else if (process.HasExited) Release(Action.OwnerExited);
                    else if (clients[owner].ShouldRelease(heldSince, now))
                        Release(now - heldSince >= PlaybackRestartPolicy.MaximumHoldUs ? Action.Timeout : Action.Quiet);
                }
                // One attempt per burst, including failures and exclusive overrides.
                if (hold == null && now - lastCandidate >= PlaybackRestartPolicy.QuietUs)
                {
                    attempted = false;
                    // Reclaim history after many different games have exited.
                    if (clients.Count >= 128 && incident == null) clients.Clear();
                }
            }
        }
        finally
        {
            Volatile.Write(ref access, null);
            Volatile.Write(ref affected, 0);
            affectedGame?.Dispose();
            routes?.Dispose();
            Release(Action.Retired);
            process?.Dispose();
        }
    }

    private sealed class SilentPlayback : IDisposable
    {
        private readonly MMDevice endpoint;
        private readonly WasapiOut player;
        private int stopped;
        internal bool Playing => Volatile.Read(ref stopped) == 0 && player.PlaybackState == PlaybackState.Playing;

        internal SilentPlayback(MMDeviceEnumerator devices, string id, int port, Func<bool> current)
        {
            endpoint = devices.GetDevice(id);
            try
            {
                if (endpoint.State != DeviceState.Active || endpoint.DataFlow != DataFlow.Render ||
                    !DualSenseAudioPassthrough.IsDualSenseEndpoint(endpoint) ||
                    !DualSenseAudioPassthrough.TryGetEndpointUsbipPort(endpoint, out int actual) ||
                    actual != port || !current()) throw new InvalidOperationException();
                var mix = endpoint.AudioClient.MixFormat;
                if (mix.Channels != 4 || mix.SampleRate != 48000) throw new InvalidOperationException();
                player = new WasapiOut(endpoint, AudioClientShareMode.Shared, true, 30);
                player.PlaybackStopped += (_, _) => Interlocked.Exchange(ref stopped, 1);
                player.Init(new SilenceProvider(mix));
                if (!current()) throw new OperationCanceledException();
                player.Play();
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public void Dispose()
        {
            try { player?.Dispose(); }
            finally { endpoint.Dispose(); }
        }
    }
}
