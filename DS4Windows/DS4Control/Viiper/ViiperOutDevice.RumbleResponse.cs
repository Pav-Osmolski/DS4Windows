using System;
using System.Threading;

namespace DS4Windows;

public sealed partial class ViiperOutDevice
{
    private readonly object responseGate = new();
    private GameRumble response;

    // Only ordinary game motor commands enter this path. The existing
    // SetDevRumble still applies strength and motor inversion exactly once.
    private void SetGameRumble(DS4Device device, byte heavy, byte light,
        int index, bool release = false)
    {
        var settings = Global.RumbleResponse[index];
        lock (responseGate)
        {
            if (response != null && !response.Matches(device, index, settings))
                CancelGameRumble();
            if (release || !settings.Enabled)
            {
                CancelGameRumble();
                Program.rootHub.SetDevRumble(device, heavy, light, index);
                return;
            }

            response ??= new GameRumble(this, device, index, settings);
            response.Update(heavy, light);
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

        internal void Update(byte left, byte right)
        {
            long now = Environment.TickCount64;
            heavy.Set(left, now, settings);
            light.Set(right, now, settings);
            Publish(now);
        }

        private void Publish(long now)
        {
            int limit = device.RumbleAutostopTime;
            byte left = heavy.Read(now, settings.FadeMs, limit);
            byte right = light.Read(now, settings.FadeMs, limit);
            Program.rootHub.SetDevRumble(device, left, right, index);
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

        internal void Stop()
        {
            timer?.Dispose();
            if (command != device.RumbleCommandGeneration ||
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
