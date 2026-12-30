using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace DS4Windows;

// Session notifications do not create an IAudioClient. The worker alone
// subscribes, releases COM objects and touches the broker. Callbacks never
// wait on endpoint lookups, RPC, the output lock or a file.
internal sealed class PlaybackSessions : IDisposable
{
    internal enum Kind { Initial, Active, Inactive, Expired, Disconnected, Exclusive, Removed, Error, Created }
    internal readonly record struct Change(long At, int Session, int Pid, Kind State,
        IAudioSessionControl Created = null);

    private readonly AudioSessionManager manager;
    private readonly BlockingCollection<Change> pending = new(512);
    private readonly Dictionary<int, (AudioSessionControl Session, Listener Events)> subscriptions = new();
    private int nextId;
    private int overflow;

    internal PlaybackSessions(MMDevice endpoint)
    {
        manager = endpoint.AudioSessionManager;
        try
        {
            manager.OnSessionCreated += Created;
            var sessions = manager.Sessions;
            for (int i = 0; i < sessions.Count; i++) Subscribe(sessions[i]);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private void Created(object sender, IAudioSessionControl control) =>
        Enqueue(new(Stopwatch.GetTimestamp(), 0, 0, Kind.Created, control));

    private void Enqueue(Change change)
    {
        try
        {
            if (!pending.TryAdd(change)) Interlocked.Exchange(ref overflow, 1);
        }
        catch (InvalidOperationException) { } // retired by the owner
    }

    private void Subscribe(AudioSessionControl session)
    {
        try
        {
            if (subscriptions.Count >= 128 || session.State == AudioSessionState.AudioSessionStateExpired)
            {
                session.Dispose();
                return;
            }
            int pid = checked((int)session.GetProcessID);
            int number = ++nextId;
            var listener = new Listener(this, number, pid);
            session.RegisterEventClient(listener);
            subscriptions.Add(number, (session, listener));
            Enqueue(new(Stopwatch.GetTimestamp(), number, pid, Kind.Initial));
        }
        catch
        {
            session.Dispose();
            Enqueue(new(Stopwatch.GetTimestamp(), 0, 0, Kind.Error));
        }
    }

    internal bool TryRead(out Change change, int timeout, CancellationToken cancellation)
    {
        if (Interlocked.Exchange(ref overflow, 0) != 0)
        {
            change = new(Stopwatch.GetTimestamp(), 0, 0, Kind.Error);
            return true;
        }
        if (!pending.TryTake(out change, timeout, cancellation)) return false;
        if (change.State == Kind.Created) Subscribe(new AudioSessionControl(change.Created));
        if (change.State is Kind.Expired or Kind.Disconnected or Kind.Exclusive or Kind.Removed)
            Remove(change.Session);
        return true;
    }

    internal bool HasClient(int pid)
    {
        foreach (var item in subscriptions.Values)
            if (item.Events.Pid == pid) return true;
        return false;
    }

    internal bool IsPlaying(int pid)
    {
        foreach (var item in subscriptions.Values)
        {
            if (item.Events.Pid != pid) continue;
            try { if (item.Session.State == AudioSessionState.AudioSessionStateActive) return true; }
            catch (Exception) { } // The session may be retiring.
        }
        return false;
    }

    // Query only the selected game's sessions. An active but silent session
    // is different both from no session and from a failed meter read.
    internal (int Peak, int Active) Measure(int pid)
    {
        int peak = -1, active = 0;
        foreach (var item in subscriptions.Values)
        {
            if (item.Events.Pid != pid) continue;
            try
            {
                if (item.Session.State != AudioSessionState.AudioSessionStateActive) continue;
                active++;
                float sample = item.Session.AudioMeterInformation.MasterPeakValue;
                if (float.IsFinite(sample))
                    peak = Math.Max(peak, (int)Math.Round(Math.Clamp(sample, 0f, 1f) * 10000));
            }
            catch (Exception) { } // Session can expire during the read.
        }
        return (peak, active);
    }

    private void Remove(int number)
    {
        if (!subscriptions.Remove(number, out var item)) return;
        try { item.Session.UnRegisterEventClient(item.Events); }
        catch (Exception) { } // endpoint can vanish during cleanup
        item.Session.Dispose();
    }

    public void Dispose()
    {
        pending.CompleteAdding();
        manager.OnSessionCreated -= Created;
        foreach (int key in new List<int>(subscriptions.Keys)) Remove(key);
        manager.Dispose();
        pending.Dispose();
    }

    private sealed class Listener(PlaybackSessions owner, int session, int pid) : IAudioSessionEventsHandler
    {
        internal int Pid => pid;
        private void Emit(Kind kind) =>
            owner.Enqueue(new(Stopwatch.GetTimestamp(), session, pid, kind));

        public void OnStateChanged(AudioSessionState state) => Emit(state switch
        {
            AudioSessionState.AudioSessionStateActive => Kind.Active,
            AudioSessionState.AudioSessionStateInactive => Kind.Inactive,
            _ => Kind.Expired
        });

        public void OnSessionDisconnected(AudioSessionDisconnectReason reason) => Emit(reason switch
        {
            AudioSessionDisconnectReason.DisconnectReasonExclusiveModeOverride => Kind.Exclusive,
            AudioSessionDisconnectReason.DisconnectReasonDeviceRemoval => Kind.Removed,
            _ => Kind.Disconnected
        });

        public void OnVolumeChanged(float volume, bool muted) { }
        public void OnDisplayNameChanged(string name) { }
        public void OnIconPathChanged(string path) { }
        public void OnChannelVolumeChanged(uint channels, IntPtr levels, uint channel) { }
        public void OnGroupingParamChanged(ref Guid grouping) { }
    }
}
