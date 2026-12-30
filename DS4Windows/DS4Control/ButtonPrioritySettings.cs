using System;
using System.Collections.Generic;

namespace DS4Windows;

// One immutable snapshot per slot. Publishing a different instance, even when
// reloading the same pair, lets the input path forget the previous winner.
public sealed record ButtonPrioritySettings(bool Enabled = false,
    DS4Controls First = DS4Controls.Cross, DS4Controls Second = DS4Controls.Circle)
{
    private static readonly DS4Controls[] Buttons =
    [
        DS4Controls.Cross, DS4Controls.Circle, DS4Controls.Square, DS4Controls.Triangle,
        DS4Controls.DpadUp, DS4Controls.DpadRight, DS4Controls.DpadDown, DS4Controls.DpadLeft,
        DS4Controls.L1, DS4Controls.L2, DS4Controls.L3, DS4Controls.R1, DS4Controls.R2, DS4Controls.R3,
        DS4Controls.Share, DS4Controls.Options, DS4Controls.PS, DS4Controls.Mute,
        DS4Controls.FnL, DS4Controls.FnR, DS4Controls.BLP, DS4Controls.BRP,
        DS4Controls.Capture, DS4Controls.SideL, DS4Controls.SideR,
    ];

    public static IReadOnlyList<DS4Controls> SupportedControls { get; } = Array.AsReadOnly(Buttons);

    public static bool IsSupported(DS4Controls button) => Array.IndexOf(Buttons, button) >= 0;

    public bool IsValid => First != Second && IsSupported(First) && IsSupported(Second);
    public bool IsActive => Enabled && IsValid;
}
