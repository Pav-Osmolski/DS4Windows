using System;
using System.Collections.Generic;

namespace DS4Windows;

internal sealed class OscMappedButtonState
{
    private const int MaxPendingReports = 32;
    private readonly Queue<(ulong Buttons, TouchpadClickSides DirectClicks)> pending = new();
    private DS4Device owner;
    private long profileRevision;
    private ulong desired;
    private ulong presented;
    private TouchpadClickSides desiredDirectClicks;
    private TouchpadClickSides presentedDirectClicks;

    internal void Set(DS4Device source, long revision, DS4Controls control, bool pressed)
    {
        lock (pending)
        {
            MatchOwner(source, revision);
            ulong flag = Flag(control);
            ulong next = pressed ? desired | flag : desired & ~flag;
            if (next == desired) return;

            desired = next;
            QueueDesiredState();
        }
    }

    internal void SetDirectTouchpadClick(DS4Device source, long revision,
        TouchpadClickSides side, bool pressed)
    {
        lock (pending)
        {
            MatchOwner(source, revision);
            TouchpadClickSides next = pressed ? desiredDirectClicks | side : desiredDirectClicks & ~side;
            if (next == desiredDirectClicks) return;

            desiredDirectClicks = next;
            QueueDesiredState();
        }
    }

    private void QueueDesiredState()
    {
        if (pending.Count == MaxPendingReports) pending.Clear();
        pending.Enqueue((desired, desiredDirectClicks));
    }

    internal ulong Read(DS4Device source, long revision) => Read(source, revision, out _);

    internal ulong Read(DS4Device source, long revision, out TouchpadClickSides directClicks)
    {
        lock (pending)
        {
            MatchOwner(source, revision);
            if (pending.TryDequeue(out var next)) (presented, presentedDirectClicks) = next;
            directClicks = presentedDirectClicks;
            return presented;
        }
    }

    internal void Clear(DS4Device source = null)
    {
        lock (pending)
        {
            if (source == null || ReferenceEquals(source, owner)) MatchOwner(null, 0);
        }
    }

    private void MatchOwner(DS4Device source, long revision)
    {
        if (ReferenceEquals(owner, source) && profileRevision == revision) return;
        owner = source;
        profileRevision = revision;
        pending.Clear();
        desired = presented = 0;
        desiredDirectClicks = presentedDirectClicks = TouchpadClickSides.None;
    }

    internal static bool TryReadCommand(string name, object argument,
        out DS4Controls control, out bool pressed)
    {
        control = name switch
        {
            "cross" => DS4Controls.Cross,
            "circle" => DS4Controls.Circle,
            "square" => DS4Controls.Square,
            "triangle" => DS4Controls.Triangle,
            "l1" => DS4Controls.L1,
            "l2" => DS4Controls.L2,
            "l3" => DS4Controls.L3,
            "r1" => DS4Controls.R1,
            "r2" => DS4Controls.R2,
            "r3" => DS4Controls.R3,
            "dpadup" or "dup" => DS4Controls.DpadUp,
            "dpaddown" or "ddown" => DS4Controls.DpadDown,
            "dpadleft" or "dleft" => DS4Controls.DpadLeft,
            "dpadright" or "dright" => DS4Controls.DpadRight,
            "options" => DS4Controls.Options,
            "share" => DS4Controls.Share,
            "ps" => DS4Controls.PS,
            "touchleft" => DS4Controls.TouchLeft,
            "touchright" => DS4Controls.TouchRight,
            _ => DS4Controls.None,
        };
        int value = argument switch
        {
            int number => number,
            float number when number is 0 or 1 => (int)number,
            bool flag => flag ? 1 : 0,
            _ => -1,
        };
        pressed = value == 1;
        return control != DS4Controls.None && value is 0 or 1;
    }

    private static ulong Flag(DS4Controls control) => 1UL << (int)control;

    internal static TouchpadClickSides GetMappedTouchpadClicks(ulong buttons) =>
        ((buttons & Flag(DS4Controls.TouchLeft)) != 0 ? TouchpadClickSides.Left : TouchpadClickSides.None) |
        ((buttons & Flag(DS4Controls.TouchRight)) != 0 ? TouchpadClickSides.Right : TouchpadClickSides.None);

    internal static void Apply(DS4State state, ulong buttons)
    {
        if (state.DS3Pressure.IsAvailable)
        {
            foreach (var control in DualShock3OutputReport.PressureControls)
            {
                if ((buttons & Flag(control)) != 0 && !DualShock3PressureSource.Pressed(state, control))
                    state.DS3Pressure = state.DS3Pressure.WithValue(control, byte.MaxValue);
            }
        }

        state.Cross |= Has(DS4Controls.Cross);
        state.Circle |= Has(DS4Controls.Circle);
        state.Square |= Has(DS4Controls.Square);
        state.Triangle |= Has(DS4Controls.Triangle);
        state.DpadUp |= Has(DS4Controls.DpadUp);
        state.DpadDown |= Has(DS4Controls.DpadDown);
        state.DpadLeft |= Has(DS4Controls.DpadLeft);
        state.DpadRight |= Has(DS4Controls.DpadRight);
        state.L1 |= Has(DS4Controls.L1);
        state.L3 |= Has(DS4Controls.L3);
        state.R1 |= Has(DS4Controls.R1);
        state.R3 |= Has(DS4Controls.R3);
        state.Options |= Has(DS4Controls.Options);
        state.Share |= Has(DS4Controls.Share);
        state.PS |= Has(DS4Controls.PS);
        if (Has(DS4Controls.L2))
        {
            state.L2 = state.L2Raw = byte.MaxValue;
            state.L2Btn = true;
        }
        if (Has(DS4Controls.R2))
        {
            state.R2 = state.R2Raw = byte.MaxValue;
            state.R2Btn = true;
        }

        bool Has(DS4Controls control) => (buttons & Flag(control)) != 0;
    }
}
