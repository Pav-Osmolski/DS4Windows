using System;
using System.Threading;
using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.System.Power;
using Windows.Win32.System.Threading;

namespace DS4Windows;

internal sealed class ControllerInputPowerRequest(Func<IDisposable> acquire = null)
{
    internal const long IdleGraceMilliseconds = 5_000;
    private const int StickActivityThreshold = 24;
    private const int TriggerActivityThreshold = 8;
    private const string PowerRequestReason = "DS4Windows controller activity";

    private sealed class Session
    {
        internal long LastActivity = -1;
        internal long NextAcquireAttempt;
        internal IDisposable Request;
    }

    private readonly object gate = new();
    private Session session;

    internal void Start()
    {
        lock (gate)
            Volatile.Write(ref session, session ?? new Session());
    }

    internal void Stop()
    {
        lock (gate)
            Interlocked.Exchange(ref session, null)?.Request?.Dispose();
    }

    internal void ObserveInput(DS4State state, long now)
    {
        Session active = Volatile.Read(ref session);
        if (active == null || !HasActivity(state))
            return;

        long last = Volatile.Read(ref active.LastActivity);
        while (now > last)
        {
            long previous = Interlocked.CompareExchange(ref active.LastActivity, now, last);
            if (previous == last)
                return;
            last = previous;
        }
    }

    internal void Update(long now)
    {
        lock (gate)
        {
            Session active = session;
            if (active == null)
                return;

            long last = Volatile.Read(ref active.LastActivity);
            if (last >= 0 && now - last < IdleGraceMilliseconds)
            {
                if (active.Request == null && now >= active.NextAcquireAttempt)
                {
                    active.NextAcquireAttempt = now + 1_000;
                    active.Request = acquire == null ? WindowsPowerRequest.Create() : acquire();
                }
            }
            else if (active.Request != null)
            {
                active.Request.Dispose();
                active.Request = null;
            }
        }
    }

    internal static bool HasActivity(DS4State state) =>
        state.Square || state.Triangle || state.Circle || state.Cross ||
        state.DpadUp || state.DpadDown || state.DpadLeft || state.DpadRight ||
        state.L1 || state.R1 || state.L3 || state.R3 ||
        state.Share || state.Options || state.PS || state.Mute ||
        state.Capture || state.SideL || state.SideR || state.FnL || state.FnR ||
        state.BLP || state.BRP || state.Touch1 || state.Touch2 || state.TouchButton ||
        state.L2Btn || state.R2Btn ||
        state.L2 >= TriggerActivityThreshold || state.R2 >= TriggerActivityThreshold ||
        Math.Abs(state.LX - 128) >= StickActivityThreshold ||
        Math.Abs(state.LY - 128) >= StickActivityThreshold ||
        Math.Abs(state.RX - 128) >= StickActivityThreshold ||
        Math.Abs(state.RY - 128) >= StickActivityThreshold;

    private sealed class WindowsPowerRequest(SafeFileHandle handle) : IDisposable
    {
        internal static unsafe IDisposable Create()
        {
            SafeFileHandle request;
            fixed (char* reason = PowerRequestReason)
            {
                var context = new REASON_CONTEXT
                {
                    Version = PInvoke.POWER_REQUEST_CONTEXT_VERSION,
                    Flags = POWER_REQUEST_CONTEXT_FLAGS.POWER_REQUEST_CONTEXT_SIMPLE_STRING,
                };
                context.Reason.SimpleReasonString = reason;
                request = PInvoke.PowerCreateRequest(context);
            }

            if (request.IsInvalid ||
                !PInvoke.PowerSetRequest(request, POWER_REQUEST_TYPE.PowerRequestDisplayRequired))
            {
                request.Dispose();
                return null;
            }

            if (!PInvoke.PowerSetRequest(request, POWER_REQUEST_TYPE.PowerRequestSystemRequired))
            {
                PInvoke.PowerClearRequest(request, POWER_REQUEST_TYPE.PowerRequestDisplayRequired);
                request.Dispose();
                return null;
            }

            return new WindowsPowerRequest(request);
        }

        public void Dispose()
        {
            PInvoke.PowerClearRequest(handle, POWER_REQUEST_TYPE.PowerRequestSystemRequired);
            PInvoke.PowerClearRequest(handle, POWER_REQUEST_TYPE.PowerRequestDisplayRequired);
            handle.Dispose();
        }
    }
}
