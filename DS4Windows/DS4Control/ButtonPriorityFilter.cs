using System;

namespace DS4Windows;

/// <summary>
/// One latch per input slot. Only the physical report is filtered, so a later
/// binding or macro can still intentionally produce both outputs.
/// </summary>
internal sealed class ButtonPriorityFilter
{
    // First 8-bit trigger sample at or above 10% travel.
    private const byte TriggerThreshold = 26;
    private readonly DS4State filtered = new();
    private object session;
    private ButtonPrioritySettings settings;
    private long revision;
    private DS4StickFilterSet.SourceBoundary boundary;
    private ulong pairEpoch;
    private DS4Controls winner;

    internal DS4State Apply(DS4State input, object inputSession, ButtonPrioritySettings options, long profileRevision)
    {
        if (inputSession == null || options is not { IsActive: true })
        {
            session = null;
            winner = DS4Controls.None;
            return input;
        }

        // A slot can survive a reconnect, a Joy-Con regroup, or a reload of the
        // very same profile. Treat buttons held across any of these as a new tie.
        var source = DS4StickFilterSet.SourceBoundary.From(input);
        ulong epoch = input.NintendoInputStatus.PairEpoch;
        if (!ReferenceEquals(session, inputSession) || !ReferenceEquals(settings, options) ||
            revision != profileRevision || boundary != source || pairEpoch != epoch)
        {
            winner = DS4Controls.None;
            session = inputSession;
            settings = options;
            revision = profileRevision;
            boundary = source;
            pairEpoch = epoch;
        }

        bool first = Pressed(input, options.First);
        bool second = Pressed(input, options.Second);
        if (!first && !second)
        {
            winner = DS4Controls.None;
            return input;
        }

        // Only an already-held second button beats the first on a simultaneous report.
        winner = first && (!second || winner != options.Second) ? options.First : options.Second;
        DS4Controls loser = winner == options.First ? options.Second : options.First;

        // The input can be the device's raw state. Never edit it, even for
        // partial travel below the threshold or DS3 analog pressure channels.
        input.CopyTo(filtered);
        Button(filtered, loser) = false;
        if (loser == DS4Controls.L2) filtered.L2 = filtered.L2Raw = 0;
        if (loser == DS4Controls.R2) filtered.R2 = filtered.R2Raw = 0;
        if (filtered.DS3Pressure.IsAvailable)
            filtered.DS3Pressure = filtered.DS3Pressure.WithValue(loser, 0);
        return filtered;
    }

    private static bool Pressed(DS4State input, DS4Controls control) => control switch
    {
        DS4Controls.L2 => input.L2 >= TriggerThreshold,
        DS4Controls.R2 => input.R2 >= TriggerThreshold,
        _ => Button(input, control),
    };

    private static ref bool Button(DS4State state, DS4Controls control)
    {
        switch (control)
        {
            case DS4Controls.Cross: return ref state.Cross;
            case DS4Controls.Circle: return ref state.Circle;
            case DS4Controls.Square: return ref state.Square;
            case DS4Controls.Triangle: return ref state.Triangle;
            case DS4Controls.DpadUp: return ref state.DpadUp;
            case DS4Controls.DpadRight: return ref state.DpadRight;
            case DS4Controls.DpadDown: return ref state.DpadDown;
            case DS4Controls.DpadLeft: return ref state.DpadLeft;
            case DS4Controls.L1: return ref state.L1;
            case DS4Controls.L2: return ref state.L2Btn;
            case DS4Controls.L3: return ref state.L3;
            case DS4Controls.R1: return ref state.R1;
            case DS4Controls.R2: return ref state.R2Btn;
            case DS4Controls.R3: return ref state.R3;
            case DS4Controls.Share: return ref state.Share;
            case DS4Controls.Options: return ref state.Options;
            case DS4Controls.PS: return ref state.PS;
            case DS4Controls.Mute: return ref state.Mute;
            case DS4Controls.FnL: return ref state.FnL;
            case DS4Controls.FnR: return ref state.FnR;
            case DS4Controls.BLP: return ref state.BLP;
            case DS4Controls.BRP: return ref state.BRP;
            case DS4Controls.Capture: return ref state.Capture;
            case DS4Controls.SideL: return ref state.SideL;
            case DS4Controls.SideR: return ref state.SideR;
            default: throw new ArgumentOutOfRangeException(nameof(control));
        }
    }
}
