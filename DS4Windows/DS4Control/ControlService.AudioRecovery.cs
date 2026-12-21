using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DS4Windows.InputDevices;
using NAudio.CoreAudioApi;

namespace DS4Windows;

public partial class ControlService
{
    private readonly AudioWatch[] audioWatches = new AudioWatch[MAX_DS4_CONTROLLER_COUNT];
    private readonly SemaphoreSlim audioRepair = new(1, 1);
    private int observingAudio;
    internal event Action<int> AudioDevicesChanged;

    private sealed record AudioWatch(DS4Device Source, long Revision, AudioRoute[] Routes)
    {
        internal readonly long Started = Environment.TickCount64;
        internal AudioFinding[] Findings = [];
        internal AudioFinding[] Pending = [];
        internal long NextScan;
    }

    internal AudioFinding[] AudioIssues(int slot) =>
        (uint)slot < audioWatches.Length && Volatile.Read(ref audioWatches[slot]) is { } watch
            ? Volatile.Read(ref watch.Findings) : [];

    private bool VirtualPlaybackDisabled(int slot, ViiperOutDevice output)
    {
        var watch = audioWatches == null ? null : Volatile.Read(ref audioWatches[slot]);
        if (watch == null) return output?.IsVirtualHapticsPlaybackDisabled == true;
        foreach (var issue in Volatile.Read(ref watch.Findings))
            if (issue.Route.Requirement.Role == AudioDeviceRole.VirtualPlayback && issue.CanEnable &&
                ReferenceEquals(issue.Route.Output, output) && issue.Route.Generation == output?.RuntimeFeedbackGeneration)
                return true;
        return false;
    }

    private void SetAudioWatch(int slot, AudioWatch next, AudioWatch expected = null)
    {
        if (audioWatches == null) return;
        var old = Volatile.Read(ref audioWatches[slot]);
        if (old == null && next == null) return;
        if (old != null && next != null && old.Routes.SequenceEqual(next.Routes)) return;
        if (expected == null) Interlocked.Exchange(ref audioWatches[slot], next);
        else if (!ReferenceEquals(Interlocked.CompareExchange(ref audioWatches[slot], next, expected), expected)) return;
        if (old?.Findings.Length > 0) AudioDevicesChanged?.Invoke(slot);
        if (next != null) StartAudioObserver();
    }

    private void WatchControllerAudio(int slot, DS4Device device, AudioWatch expected = null)
    {
        if (audioWatches == null) return;
        var routes = AudioRoutes(slot, device).ToArray();
        SetAudioWatch(slot, routes.Length == 0 ? null :
            new AudioWatch(device, routes[0].Revision, routes), expected);
    }

    private IEnumerable<AudioRoute> AudioRoutes(int slot, DS4Device device)
    {
        var output = GetPlayStationFeatureOutput(slot);
        var type = output == null || output.IsGamepadOnly ? OutContType.None : output.OutputType;
        var settings = Global.store.audioHapticsSettings[slot];
        bool supported = ControllerAudioCapabilityPolicy.SupportsControllerAudio(device);
        bool usb = ControllerMicrophoneRoutePolicy.IsEligibleUsbSource(device);
        bool microphone = (usb || ControllerMicrophoneRoutePolicy.IsEligibleBluetoothSource(device)) &&
            Global.DualSenseEnableMicrophonePassthrough[slot];
        bool speaker = supported && IsControllerSpeakerEnabled(slot);
        bool appOverride = IsAudioHapticsSpeakerOverrideActive(slot);
        string source = Global.DualSenseAudioCaptureEndpointId[slot];
        bool automatic = speaker && !appOverride && DualSenseAudioPassthrough.IsDirectSpeakerRequest(source, false);
        string selected = speaker && !automatic && !appOverride &&
            source != DualSenseAudioPassthrough.DefaultSystemAudioEndpointId &&
            !ProcessLoopbackWaveCapture.IsProcessEndpointId(source) ? source : null;
        long revision = Global.ReadProfileSwitchRevision(slot);
        foreach (var requirement in AudioRequirement.ForRoutes(usb, device is DualSenseDevice,
            speaker, automatic, microphone, AudioHapticsService.SupportsDevice(device) && settings?.Enabled == true,
            settings?.Source == AudioHapticsSourceKind.ControllerAudio, type, output?.IsAudioOnlySidecar == true,
            Global.getEnableOutputDataToDS4(slot), Global.DualSenseAudioSpeakerEndpointId[slot], selected))
            yield return new(slot, device, revision, output, output?.RuntimeFeedbackGeneration ?? 0,
                output?.DirectSpeakerUsbipPort ?? -1, requirement);
    }

    private bool Current(AudioRoute route) =>
        running && ReferenceEquals(DS4Controllers[route.Slot], route.Source) &&
        !route.Source.IsRemoved && !route.Source.IsRemoving &&
        route.Revision == Global.ReadProfileSwitchRevision(route.Slot) &&
        ReferenceEquals(GetPlayStationFeatureOutput(route.Slot), route.Output) &&
        (route.Output == null || (route.Output.RuntimeFeedbackGeneration == route.Generation &&
            route.Output.DirectSpeakerUsbipPort == route.Port &&
            (route.Requirement.Physical || route.Output.IsRuntimeConnected)));

    private void StartAudioObserver()
    {
        if (Interlocked.CompareExchange(ref observingAudio, 1, 0) == 0)
            _ = Task.Run(ObserveControllerAudio);
    }

    // Share the existing Core Audio notification listener. Coalesce bursts
    // across slots, with a slow fallback when the audio service restarts.
    private async Task ObserveControllerAudio()
    {
        try
        {
            WindowsPlaybackProtection.EnsureStarted();
            long observed = -1;
            while (audioWatches.Any(w => w != null))
            {
                await Task.Delay(500).ConfigureAwait(false);
                long version = WindowsPlaybackProtection.AudioDeviceVersion;
                long now = Environment.TickCount64;
                for (int slot = 0; slot < audioWatches.Length; slot++)
                {
                    var watch = Volatile.Read(ref audioWatches[slot]);
                    if (watch == null) continue;
                    if (version == observed && now < watch.NextScan &&
                        watch.Routes[0].Generation == (watch.Routes[0].Output?.RuntimeFeedbackGeneration ?? 0))
                        continue;
                    try
                    {
                        if (!watch.Routes.All(Current))
                        {
                            watch.NextScan = now + 1500;
                            if (running)
                            {
                                if (ReferenceEquals(DS4Controllers[slot], watch.Source) &&
                                    !watch.Source.IsRemoved && !watch.Source.IsRemoving &&
                                    watch.Revision == Global.ReadProfileSwitchRevision(slot))
                                    WatchControllerAudio(slot, watch.Source, watch);
                                else SetAudioWatch(slot, null, watch);
                            }
                            continue;
                        }
                        using var enumerator = new MMDeviceEnumerator();
                        var issues = watch.Routes.Select(r => ControllerAudioDiagnostics.Probe(enumerator, r))
                            .Where(f => f != null).ToArray();
                        if (!ReferenceEquals(Volatile.Read(ref audioWatches[slot]), watch) ||
                            !watch.Routes.All(Current)) continue;
                        // A USB endpoint can arrive between a failed Start and
                        // the first scan. Allow just one catch-up retry.
                        bool retry = Recovered(watch.Pending, issues) ||
                            (watch.NextScan == 0 && issues.Length == 0 &&
                             watch.Routes.Any(r => r.Requirement.Role == AudioDeviceRole.UsbPlayback) &&
                             (audioHapticsService.UsbStartFailed(slot) ||
                              dualSenseAudioPassthrough.UsbSpeakerMissing(slot)));
                        watch.Pending = issues;
                        bool settling = now - watch.Started < 2500;
                        watch.NextScan = now + (settling ? 1000 : issues.Length > 0 ? 5000 : 30000);
                        if (!settling && !watch.Findings.SequenceEqual(issues))
                        {
                            Volatile.Write(ref watch.Findings, issues);
                            AudioDevicesChanged?.Invoke(slot);
                        }
                        if (retry && ReferenceEquals(Volatile.Read(ref audioWatches[slot]), watch) &&
                            TryCaptureProfileActionTarget(slot, watch.Source, out var target))
                            QueueProfileColdOptions(slot, target, watch.Revision, launchProgram: false);
                    }
                    catch (Exception e)
                    {
                        if (watch.Findings.Any(f => f.CanEnable))
                        {
                            Volatile.Write(ref watch.Findings, watch.Findings.Select(f =>
                                f with { Problem = AudioDeviceProblem.Unavailable }).ToArray());
                            AudioDevicesChanged?.Invoke(slot);
                        }
                        watch.NextScan = now + 5000;
                        StartupDiag($"Audio device check for controller {slot + 1}: {e.Message}");
                    }
                }
                observed = version;
            }
        }
        finally
        {
            Volatile.Write(ref observingAudio, 0);
            if (audioWatches.Any(w => w != null)) StartAudioObserver();
        }
    }

    internal static bool Recovered(AudioFinding[] previous, AudioFinding[] current) =>
        previous.Any(before => !current.Any(after => before.Route == after.Route));

    internal async Task<bool> EnableControllerAudio(AudioFinding requested)
    {
        if (!requested.CanEnable || !await audioRepair.WaitAsync(0)) return false;
        try
        {
            return await Task.Run(() =>
            {
                var route = requested.Route;
                bool StillRequested() => Current(route) && AudioIssues(route.Slot).Contains(requested) &&
                    AudioRoutes(route.Slot, route.Source).Contains(route);
                if (!StillRequested()) return false;
                using var enumerator = new MMDeviceEnumerator();
                return AudioEndpointRepair.Enable(enumerator, requested, StillRequested);
            }).ConfigureAwait(false);
        }
        catch (Exception e)
        {
            StartupDiag($"Audio device enable failed: {e.Message}");
            return false;
        }
        finally
        {
            WindowsPlaybackProtection.AudioDevicesChanged();
            audioRepair.Release();
        }
    }
}
