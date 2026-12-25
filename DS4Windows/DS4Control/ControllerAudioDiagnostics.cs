using System;
using System.Collections.Generic;
using System.Linq;
using NAudio.CoreAudioApi;

namespace DS4Windows;

internal enum AudioDeviceRole { UsbPlayback, VirtualPlayback, UsbMicrophone, VirtualMicrophone }
internal enum AudioDeviceProblem { Disabled, Disconnected, Missing, Format, Ambiguous, Unavailable }

internal sealed record AudioRequirement(AudioDeviceRole Role, bool FourChannels = false, string SelectedId = null)
{
    internal bool Physical => Role is AudioDeviceRole.UsbPlayback or AudioDeviceRole.UsbMicrophone;
    internal DataFlow Flow => Role is AudioDeviceRole.UsbMicrophone or AudioDeviceRole.VirtualMicrophone
        ? DataFlow.Capture : DataFlow.Render;

    // Evaluate the actual audio output, including a HID-free companion. A
    // saved Sony profile on another controller does not grant it USB audio.
    internal static IEnumerable<AudioRequirement> ForRoutes(bool usb, bool dualSense, bool speaker,
        bool automaticSpeakerSource, bool microphone, bool audioHaptics, bool controllerSource,
        OutContType audioOutput, bool sidecar, bool outputData, string speakerId, string explicitSource = null)
    {
        bool virtualAudio = PlayStationFeatureOutputPolicy.IsPlayStationAudioOutput(audioOutput);
        bool native = !sidecar && audioOutput.Normalize() is
            OutContType.ViiperDualSense or OutContType.ViiperDualSenseEdge;
        bool usbHaptics = dualSense && usb && (audioHaptics || (native && outputData));
        if (usbHaptics || (usb && dualSense && speaker))
            yield return new(AudioDeviceRole.UsbPlayback, usbHaptics, speakerId);
        if (native || (virtualAudio && ((audioHaptics && controllerSource) ||
            (speaker && automaticSpeakerSource))))
            yield return new(AudioDeviceRole.VirtualPlayback, native);
        else if (virtualAudio && speaker && !string.IsNullOrEmpty(explicitSource))
            yield return new(AudioDeviceRole.VirtualPlayback, false, explicitSource);
        if (microphone && virtualAudio)
        {
            if (usb) yield return new(AudioDeviceRole.UsbMicrophone);
            yield return new(AudioDeviceRole.VirtualMicrophone);
        }
    }
}

internal sealed record AudioRoute(int Slot, DS4Device Source, long Revision,
    ViiperOutDevice Output, long Generation, int Port, AudioRequirement Requirement);

internal sealed record AudioFinding(AudioRoute Route, AudioDeviceProblem Problem,
    string Id = null, string Name = null)
{
    internal bool CanEnable => Problem == AudioDeviceProblem.Disabled && !string.IsNullOrEmpty(Id);
}

internal static class ControllerAudioDiagnostics
{
    internal sealed record Candidate(string Id, string Name, DeviceState State, bool? Compatible = true);

    internal static AudioFinding Evaluate(AudioRoute route, IEnumerable<Candidate> candidates)
    {
        var matches = candidates.ToArray();
        // A selected desktop mixer or another controller must never produce
        // a repair offer for this port. Only the exact owned source qualifies.
        if (route.Requirement.Role == AudioDeviceRole.VirtualPlayback &&
            !string.IsNullOrEmpty(route.Requirement.SelectedId))
        {
            matches = matches.Where(c => string.Equals(c.Id, route.Requirement.SelectedId,
                StringComparison.OrdinalIgnoreCase)).ToArray();
            if (matches.Length == 0) return null;
        }
        var live = matches.Where(c => c.State is DeviceState.Active or DeviceState.Disabled).ToArray();
        if (live.Length == 0)
            return new(route, matches.Any(c => c.State == DeviceState.Unplugged)
                ? AudioDeviceProblem.Disconnected : AudioDeviceProblem.Missing);
        if (live.Length > 1)
        {
            // Never guess from a label, enumeration order or the first disabled record.
            var selected = live.Where(c => string.Equals(c.Id, route.Requirement.SelectedId,
                StringComparison.OrdinalIgnoreCase)).ToArray();
            if (selected.Length != 1) return new(route, AudioDeviceProblem.Ambiguous);
            live = selected;
        }
        var match = live[0];
        if (match.State == DeviceState.Disabled)
            return new(route, AudioDeviceProblem.Disabled, match.Id, match.Name);
        if (route.Requirement.FourChannels && match.Compatible != true)
            return new(route, match.Compatible == false ? AudioDeviceProblem.Format :
                AudioDeviceProblem.Unavailable, match.Id, match.Name);
        return null;
    }

    internal static AudioFinding Probe(MMDeviceEnumerator enumerator, AudioRoute route)
    {
        var requirement = route.Requirement;
        Guid container = Guid.Empty;
        if (requirement.Physical)
        {
            string instance = Global.GetInstanceIdFromDevicePath(route.Source.HidDevice.DevicePath);
            if (!ConfigurationManagerHidHideDeviceNodeTree.Instance.TryGetNode(instance, out var node) ||
                node.ContainerId == Guid.Empty || node.ContainerId == HidHideDeviceIdentity.SystemContainerId)
                return new(route, AudioDeviceProblem.Unavailable);
            container = node.ContainerId;
        }
        else if (route.Port <= 0) return new(route, AudioDeviceProblem.Unavailable);

        var matches = new List<Candidate>();
        foreach (var endpoint in enumerator.EnumerateAudioEndPoints(requirement.Flow, DeviceState.All))
        {
            using (endpoint)
            {
                try
                {
                    var state = endpoint.State;
                    if (state == DeviceState.NotPresent) continue;
                    bool remote = DualSenseAudioPassthrough.TryGetEndpointUsbipPort(endpoint, out int port);
                    if (requirement.Physical
                        ? remote || !DualSenseUsbHapticsPassthrough.EndpointMatchesContainer(endpoint, container)
                        : !remote || port != route.Port) continue;
                    bool? compatible = true;
                    if (state == DeviceState.Active && requirement.FourChannels)
                    {
                        try
                        {
                            using var client = endpoint.AudioClient;
                            compatible = AudioHapticsService.SlotRuntime.SupportsUsbHapticsFormat(client.MixFormat);
                        }
                        catch { compatible = null; }
                    }
                    matches.Add(new(endpoint.ID, endpoint.FriendlyName, state, compatible));
                }
                catch { /* A stale property store cannot establish ownership. */ }
            }
        }
        return Evaluate(route, matches);
    }
}
