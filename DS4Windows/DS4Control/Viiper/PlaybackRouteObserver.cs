using System;
using System.Diagnostics;
using System.Threading;
using DS4Windows.InputDevices;
using NAudio.CoreAudioApi;

namespace DS4Windows;

// Runs only during timing captures, on the session observer worker. No
// WASAPI playback/capture client, audio samples, device names or paths.
internal sealed class PlaybackRouteObserver(int slot, int port, DualSenseDevice device, long started) : IDisposable
{
    private sealed class Route(MMDevice endpoint) : IDisposable
    {
        internal readonly PlaybackSessions Sessions = new(endpoint);
        internal string Id => endpoint.ID;
        public void Dispose()
        {
            try { Sessions.Dispose(); }
            finally { endpoint.Dispose(); }
        }
    }

    private Route main, usb;
    private long nextCheck;
    private int pid, checkedPid;
    private bool Wired => device?.ConnectionType == ConnectionType.USB;

    private static void Close(ref Route route)
    {
        var old = route;
        route = null;
        try { old?.Dispose(); }
        catch (Exception) { } // A disappearing endpoint cannot break the virtual monitor.
    }

    public void Dispose()
    {
        Close(ref main);
        Close(ref usb);
    }

    private void Refresh(MMDeviceEnumerator devices, bool physical, HapticsTimingTrace trace)
    {
        ref Route target = ref (physical ? ref usb : ref main);
        MMDevice candidate = null;
        int source = 0;
        try
        {
            if (physical)
            {
                candidate = DualSenseUsbHapticsPassthrough.FindPhysicalEndpoint(devices, device, string.Empty);
                source = 3;
            }
            else
            {
                string id = Global.DualSenseAudioCaptureEndpointId[slot];
                // Only an explicitly selected Windows render device overrides
                // the multimedia default. Game/process sources are not endpoints.
                bool selected = id?.StartsWith("{0.0.0.", StringComparison.Ordinal) == true;
                candidate = selected ? devices.GetDevice(id) :
                    devices.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                source = selected ? 2 : 1;
            }
            if (candidate == null || candidate.State != DeviceState.Active ||
                candidate.DataFlow != DataFlow.Render ||
                (!physical && DualSenseAudioPassthrough.IsDualSenseEndpoint(candidate)))
            {
                Close(ref target);
                return;
            }
            if (target?.Id == candidate.ID) return;
            Close(ref target);
            target = new Route(candidate);
            candidate = null;
        }
        catch (Exception) { Close(ref target); }
        finally
        {
            candidate?.Dispose();
            trace.Record(Stopwatch.GetTimestamp(), HapticsTimingTrace.Stage.PlaybackRoute, slot,
                target == null ? 0 : source, port, (int)Stopwatch.GetElapsedTime(started).TotalMilliseconds,
                physical ? 2 : 0);
        }
    }

    internal void Poll(MMDeviceEnumerator devices, PlaybackSessions pad, HapticsTimingTrace trace, long now)
    {
        int foreground = HapticsSystemTelemetry.ForegroundPid();
        if (foreground != checkedPid || now >= nextCheck)
        {
            checkedPid = foreground;
            try
            {
                using var app = Process.GetProcessById(foreground);
                if (HapticsSystemTelemetry.IsKnownGame(app.ProcessName)) pid = foreground;
                else if (pid == foreground) pid = 0;
            }
            catch (Exception) { if (pid == foreground) pid = 0; }
        }
        if (now >= nextCheck)
        {
            nextCheck = now + 2_000_000;
            Refresh(devices, false, trace);
            if (Wired) Refresh(devices, true, trace);
        }
        Drain(ref main, HapticsTimingTrace.Stage.MainPlaybackSession, trace);
        Drain(ref usb, HapticsTimingTrace.Stage.PhysicalPlaybackSession, trace);
        if (pid <= 0) return;
        Meter(pad, 1, trace);
        Meter(main?.Sessions, 0, trace);
        if (Wired) Meter(usb?.Sessions, 2, trace);
    }

    private void Meter(PlaybackSessions sessions, int lane, HapticsTimingTrace trace)
    {
        var (peak, active) = sessions?.Measure(pid) ?? (-1, -1);
        trace.Record(Stopwatch.GetTimestamp(), HapticsTimingTrace.Stage.PlaybackMeter, slot,
            pid, lane, peak, active, port);
    }

    private void Drain(ref Route route, HapticsTimingTrace.Stage stage, HapticsTimingTrace trace)
    {
        try
        {
            for (int i = 0; route != null && i < 128 &&
                 route.Sessions.TryRead(out var change, 0, CancellationToken.None); i++)
            {
                if (change.Pid == pid && pid > 0)
                    trace.Record(change.At, stage, slot, pid, (int)change.State, change.Session, port);
                if (change.State is PlaybackSessions.Kind.Removed or PlaybackSessions.Kind.Error)
                    Close(ref route);
            }
        }
        catch (Exception) { Close(ref route); }
    }
}
