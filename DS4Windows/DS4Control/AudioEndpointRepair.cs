using System;
using System.Collections.Generic;
using System.Threading;
using NAudio.CoreAudioApi;

namespace DS4Windows;

internal static class AudioEndpointRepair
{
    internal static bool CanWrite(AudioFinding requested, AudioFinding observed, bool current) =>
        current && requested.CanEnable && requested == observed;

    internal static bool ShouldRestore(string before, string now, string enabled) =>
        !string.IsNullOrEmpty(before) && !string.Equals(before, enabled, StringComparison.OrdinalIgnoreCase) &&
        string.Equals(now, enabled, StringComparison.OrdinalIgnoreCase);

    internal static bool Enable(MMDeviceEnumerator enumerator, AudioFinding requested, Func<bool> current)
    {
        var flow = requested.Route.Requirement.Flow;
        string Default(Role role)
        {
            try
            {
                using var device = enumerator.GetDefaultAudioEndpoint(flow, role);
                return device.ID;
            }
            catch { return null; } // Windows may have no default for this flow.
        }

        var defaults = new Dictionary<Role, string>();
        foreach (var role in new[] { Role.Console, Role.Multimedia, Role.Communications })
            defaults[role] = Default(role);
        if (!CanWrite(requested, ControllerAudioDiagnostics.Probe(enumerator, requested.Route), current()))
            return false;

        // Undocumented Windows compatibility API. Only enable the explicitly
        // confirmed device, then verify the result rather than trusting HRESULT.
        WindowsAudioPolicy.EnableEndpoint(requested.Id);
        for (int i = 0; i < 20; i++)
        {
            Thread.Sleep(75);
            using var device = enumerator.GetDevice(requested.Id);
            if (device.State != DeviceState.Active) continue;
            // Windows can asynchronously promote an arriving endpoint. Only
            // undo a promotion to this exact ID; never overwrite a third choice.
            Thread.Sleep(250);
            foreach (var (role, before) in defaults)
            {
                if (!ShouldRestore(before, Default(role), requested.Id)) continue;
                using var previous = enumerator.GetDevice(before);
                if (previous.State == DeviceState.Active && ShouldRestore(before, Default(role), requested.Id))
                    WindowsAudioPolicy.RestoreDefault(before, role);
            }
            return true;
        }
        return false;
    }
}
