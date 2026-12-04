using System;
using System.Collections.Generic;
using DS4Windows;

namespace DS4WinWPF.DS4Forms.ViewModels;

public sealed class OutputControllerChoice
{
    internal static IReadOnlyList<OutputControllerChoice> All { get; } = Array.AsReadOnly(new[]
    {
        new OutputControllerChoice(OutContType.ViiperX360),
        new OutputControllerChoice(OutContType.ViiperXboxOne),
        new OutputControllerChoice(OutContType.ViiperDS3, "PlayStation 3 controller with pressure-sensitive buttons."),
        new OutputControllerChoice(OutContType.ViiperDS4),
        new OutputControllerChoice(OutContType.ViiperDualSense),
        new OutputControllerChoice(OutContType.ViiperDualSenseEdge),
        new OutputControllerChoice(OutContType.ViiperSwitch2Pro),
        new OutputControllerChoice(OutContType.ViiperGameCube, "Emulates Nintendo’s wireless GameCube Controller for Switch 2."),
        new OutputControllerChoice(OutContType.ViiperGenericJoystick, "Input-only DirectInput and WinMM joystick."),
    });

    private OutputControllerChoice(OutContType type, string toolTip = null)
    {
        Type = type;
        ToolTip = toolTip;
    }

    public string Name => Type.ToDisplayName();
    public OutContType Type { get; }
    public string ToolTip { get; }
    public bool IsEnabled => true;
}
