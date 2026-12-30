using System;
using System.Threading;

namespace DS4Windows;

// The framed DS4 stream keeps only the newest LED and motor state. Keep at
// most one recent onset per motor alongside it when the profile requests a
// minimum or fade. Never queue historical reports or refresh the age on zero.
internal readonly record struct PendingDs4Rumble(
    DS4Device Device, RumbleResponseSettings Settings, long Binding,
    byte Heavy, byte Light, long HeavyAt, long LightAt)
{
    internal PendingDs4Rumble Preserve(in PendingDs4Rumble previous)
    {
        if (Device == null || !previous.Matches(Device, Settings, Binding))
            return this;
        return this with
        {
            Heavy = Heavy == 0 ? previous.Heavy : Heavy,
            HeavyAt = Heavy == 0 ? previous.HeavyAt : HeavyAt,
            Light = Light == 0 ? previous.Light : Light,
            LightAt = Light == 0 ? previous.LightAt : LightAt
        };
    }

    internal bool Matches(DS4Device device, RumbleResponseSettings settings, long binding) =>
        ReferenceEquals(Device, device) && ReferenceEquals(Settings, settings) &&
        Binding == binding;
}

public sealed partial class ViiperOutDevice
{
    private readonly object responseGate = new();
    private volatile GameRumble response;

    internal PendingDs4Rumble CapturePendingDs4Rumble(byte[] data, int length, int slot)
    {
        if (viiperType != ViiperVirtualDeviceType.DualShock4 || audioOnlySidecar ||
            length != 7 || data == null || data.Length < length ||
            slot < 0 || slot >= Global.MAX_DS4_CONTROLLER_COUNT ||
            !Global.EnableOutputDataToDS4[slot])
            return default;

        var settings = Global.RumbleResponse[slot];
        if (settings is not ({ MinimumMs: > 0 } or { FadeMs: > 0 }))
            return default;
        long binding = Interlocked.Read(ref physicalControllerBindingRevision);
        var controllers = Program.rootHub?.DS4Controllers;
        if (controllers == null || slot >= controllers.Length ||
            controllers[slot] is not { } device)
            return default;

        long now = Environment.TickCount64;
        return new(device, settings, binding, data[1], data[0], now, now);
    }

    private void SubmitGameRumble(DS4Device device, byte heavy, byte light, int index)
    {
        Program.rootHub.SetDevRumble(device, heavy, light, index);
        if ((heavy | light) != 0 && Global.VerboseStartupLogging)
            Volatile.Read(ref feedbackPathDiagnostics)?.ObserveMotorSubmission();
    }

    // Only ordinary game motor commands enter this path. The existing
    // SetDevRumble still applies strength and motor inversion exactly once.
    private void SetGameRumble(DS4Device device, byte heavy, byte light,
        int index, bool release = false, PendingDs4Rumble pending = default)
    {
        var settings = Global.RumbleResponse[index] ?? RumbleResponseSettings.Off;
        // Keep the original direct game path independent of the timer lock.
        // A previous timed profile still needs retiring before the hand-off.
        if (!settings.Enabled && response == null)
        {
            SubmitGameRumble(device, heavy, light, index);
            return;
        }

        lock (responseGate)
        {
            if (response != null && (release || !response.Matches(device, index, settings)))
            {
                // A replacement command for the same pad supersedes both
                // motors. Do not inject an extra zero ahead of the new hit.
                response.Stop(replacedBy: device);
                response = null;
            }
            if (release || !settings.Enabled)
            {
                SubmitGameRumble(device, heavy, light, index);
                return;
            }

            response ??= new GameRumble(this, device, index, settings);
            response.Update(heavy, light, pending);
        }
    }

    private void CancelGameRumble(int index = -1)
    {
        lock (responseGate)
        {
            if (response == null || (index >= 0 && response.Index != index))
                return;
            response.Stop();
            response = null;
        }
    }

    private sealed class GameRumble(ViiperOutDevice owner, DS4Device device,
        int index, RumbleResponseSettings settings)
    {
        internal int Index => index;
        private readonly long stream = owner.RuntimeFeedbackGeneration;
        private long command;
        private RumbleMotor heavy, light;
        private Timer timer;

        internal bool Matches(DS4Device target, int slot, RumbleResponseSettings current) =>
            ReferenceEquals(device, target) && index == slot &&
            ReferenceEquals(settings, current) && stream == owner.RuntimeFeedbackGeneration &&
            command == device.RumbleCommandGeneration;

        internal void Update(byte left, byte right, in PendingDs4Rumble pending)
        {
            long now = Environment.TickCount64;
            if (pending.Device != null && pending.Matches(device, settings,
                    Interlocked.Read(ref owner.physicalControllerBindingRevision)))
            {
                if (left == 0 && pending.Heavy != 0 &&
                    now - pending.HeavyAt <= FeedbackOrderedControlMaximumAgeMilliseconds)
                    heavy.Set(pending.Heavy, pending.HeavyAt, settings);
                if (right == 0 && pending.Light != 0 &&
                    now - pending.LightAt <= FeedbackOrderedControlMaximumAgeMilliseconds)
                    light.Set(pending.Light, pending.LightAt, settings);
            }
            heavy.Set(left, now, settings);
            light.Set(right, now, settings);
            Publish(now);
        }

        private void Publish(long now)
        {
            int limit = device.RumbleAutostopTime;
            byte left = heavy.Read(now, settings.FadeMs, limit);
            byte right = light.Read(now, settings.FadeMs, limit);
            owner.SubmitGameRumble(device, left, right, index);
            command = device.RumbleCommandGeneration;
            if (heavy.Releasing || light.Releasing)
            {
                timer ??= new Timer(Tick);
                timer.Change(8, Timeout.Infinite);
            }
        }

        private void Tick(object state)
        {
            lock (owner.responseGate)
            {
                if (owner.response != this || (!heavy.Releasing && !light.Releasing))
                    return;

                if (!Volatile.Read(ref owner.connected) ||
                    Volatile.Read(ref owner.lastInputDeviceIndex) != index ||
                    !Global.EnableOutputDataToDS4[index] ||
                    !Matches(Program.rootHub?.DS4Controllers[index], index, Global.RumbleResponse[index]))
                {
                    owner.CancelGameRumble();
                    return;
                }
                try
                {
                    Publish(Environment.TickCount64);
                }
                catch (Exception ex)
                {
                    // The physical controller can disappear during a scheduled write.
                    timer.Dispose();
                    owner.response = null;
                    AppLogger.LogToGui($"Rumble release failed: {ex.Message}", true);
                }
            }
        }

        internal void Stop(DS4Device replacedBy = null)
        {
            timer?.Dispose();
            if (ReferenceEquals(device, replacedBy) || command != device.RumbleCommandGeneration ||
                !ReferenceEquals(Program.rootHub?.DS4Controllers[index], device))
                return;
            try
            {
                device.setRumble(0, 0);
            }
            catch (Exception ex)
            {
                AppLogger.LogToGui($"Rumble stop failed: {ex.Message}", true);
            }
        }
    }
}
