using System;
using System.Collections.Generic;
using System.Globalization;
using System.Xml;

namespace DS4Windows;

public enum DualShock3PressureMode { Fixed, Axis, Adjust }

public sealed record DualShock3PressureRule(DS4Controls Target, DualShock3PressureMode Mode,
    DS4Controls Modifier, DS4Controls SecondModifier, DS4Controls Axis, int Percent);

internal readonly record struct DualShock3PressureSource(ulong Buttons, byte L2, byte R2,
    byte LX, byte LY, byte RX, byte RY)
{
    internal static readonly DS4Controls[] ModifierControls =
    [
        DS4Controls.Cross, DS4Controls.Circle, DS4Controls.Square, DS4Controls.Triangle,
        DS4Controls.DpadUp, DS4Controls.DpadRight, DS4Controls.DpadDown, DS4Controls.DpadLeft,
        DS4Controls.L1, DS4Controls.R1, DS4Controls.L2, DS4Controls.R2, DS4Controls.L3, DS4Controls.R3,
        DS4Controls.Share, DS4Controls.Options, DS4Controls.PS, DS4Controls.BLP, DS4Controls.BRP,
        DS4Controls.FnL, DS4Controls.FnR, DS4Controls.SideL, DS4Controls.SideR,
    ];

    internal static readonly DS4Controls[] AxisControls =
    [
        DS4Controls.L2, DS4Controls.R2, DS4Controls.LXNeg, DS4Controls.LXPos, DS4Controls.LYNeg, DS4Controls.LYPos,
        DS4Controls.RXNeg, DS4Controls.RXPos, DS4Controls.RYNeg, DS4Controls.RYPos,
    ];

    internal static DualShock3PressureSource Capture(DS4State state)
    {
        ulong buttons = 0;
        foreach (var button in ModifierControls)
            if (Pressed(state, button))
                buttons |= 1UL << (int)button;
        return new(buttons, state.L2, state.R2, state.LX, state.LY, state.RX, state.RY);
    }

    internal static bool Pressed(DS4State state, DS4Controls control) => control switch
    {
        DS4Controls.Cross => state.Cross,
        DS4Controls.Circle => state.Circle,
        DS4Controls.Square => state.Square,
        DS4Controls.Triangle => state.Triangle,
        DS4Controls.DpadUp => state.DpadUp,
        DS4Controls.DpadRight => state.DpadRight,
        DS4Controls.DpadDown => state.DpadDown,
        DS4Controls.DpadLeft => state.DpadLeft,
        DS4Controls.L1 => state.L1,
        DS4Controls.R1 => state.R1,
        DS4Controls.L2 => state.L2 > 0,
        DS4Controls.R2 => state.R2 > 0,
        DS4Controls.L3 => state.L3,
        DS4Controls.R3 => state.R3,
        DS4Controls.Share => state.Share,
        DS4Controls.Options => state.Options,
        DS4Controls.PS => state.PS,
        DS4Controls.BLP => state.BLP,
        DS4Controls.BRP => state.BRP,
        DS4Controls.FnL => state.FnL,
        DS4Controls.FnR => state.FnR,
        DS4Controls.SideL => state.SideL,
        DS4Controls.SideR => state.SideR,
        _ => false,
    };

    internal bool Meets(DS4Controls first, DS4Controls second) =>
        (first == DS4Controls.None || (Buttons & (1UL << (int)first)) != 0) &&
        (second == DS4Controls.None || (Buttons & (1UL << (int)second)) != 0);

    internal byte ReadAxis(DS4Controls axis) => axis switch
    {
        DS4Controls.L2 => L2,
        DS4Controls.R2 => R2,
        DS4Controls.LXNeg => Negative(LX),
        DS4Controls.LXPos => Positive(LX),
        DS4Controls.LYNeg => Negative(LY),
        DS4Controls.LYPos => Positive(LY),
        DS4Controls.RXNeg => Negative(RX),
        DS4Controls.RXPos => Positive(RX),
        DS4Controls.RYNeg => Negative(RY),
        DS4Controls.RYPos => Positive(RY),
        _ => 0,
    };

    private static byte Negative(byte value) => (byte)(Math.Max(0, 128 - value) * 255 / 128);
    private static byte Positive(byte value) => (byte)(Math.Max(0, value - 128) * 255 / 127);
}

internal sealed class DualShock3PressureEvaluator
{
    private DualShock3PressureRule[] rules = [];
    private readonly int[] adjustments = new int[64];
    private DualShock3PressureSource current, previous;
    private long profileRevision = long.MinValue;

    internal void Begin(DualShock3PressureRule[] next, long revision, DualShock3PressureSource source)
    {
        bool changed = !ReferenceEquals(rules, next) || profileRevision != revision;
        current = source;
        if (changed)
        {
            rules = next;
            profileRevision = revision;
            Array.Clear(adjustments);
            previous = source; // Selecting a profile while holding a modifier is not a new press.
        }
        foreach (var rule in rules)
        {
            if (rule.Mode == DualShock3PressureMode.Adjust &&
                current.Meets(rule.Modifier, rule.SecondModifier) &&
                !previous.Meets(rule.Modifier, rule.SecondModifier))
                adjustments[(int)rule.Target] = Math.Clamp(adjustments[(int)rule.Target] + rule.Percent, -100, 100);
        }
        previous = source;
    }

    internal byte Resolve(DS4Controls target, byte pressure)
    {
        int priority = -1;
        foreach (var rule in rules)
        {
            if (rule.Mode == DualShock3PressureMode.Adjust ||
                (rule.Target != DS4Controls.None && rule.Target != target) ||
                !current.Meets(rule.Modifier, rule.SecondModifier))
                continue;

            int rank = (rule.Modifier == DS4Controls.None ? 0 : 2) +
                (rule.SecondModifier == DS4Controls.None ? 0 : 2) +
                (rule.Target == target ? 1 : 0);
            if (rank < priority) continue;

            priority = rank;
            pressure = rule.Mode == DualShock3PressureMode.Fixed
                ? (byte)((rule.Percent * 255 + 50) / 100)
                : (byte)((current.ReadAxis(rule.Axis) * rule.Percent + 50) / 100);
        }

        int adjustment = Math.Clamp(adjustments[(int)target] + adjustments[0], -100, 100);
        return (byte)Math.Clamp((pressure * 100 + adjustment * 255 + 50) / 100, 0, 255);
    }
}

internal static class DualShock3PressureXml
{
    internal const string ElementName = "DualShock3PressureLayers";
    internal const int MaximumRules = 64;

    internal static bool IsValid(DualShock3PressureRule rule) =>
        (rule.Target == DS4Controls.None || Array.IndexOf(DualShock3OutputReport.PressureControls, rule.Target) >= 0) &&
        ValidModifier(rule.Modifier) && ValidModifier(rule.SecondModifier) &&
        (rule.SecondModifier == DS4Controls.None || rule.SecondModifier != rule.Modifier) &&
        (rule.Mode switch
        {
            DualShock3PressureMode.Fixed => rule.Percent is >= 0 and <= 100,
            DualShock3PressureMode.Axis => rule.Percent is >= 0 and <= 100 &&
                Array.IndexOf(DualShock3PressureSource.AxisControls, rule.Axis) >= 0,
            DualShock3PressureMode.Adjust => rule.Percent is >= -100 and <= 100 &&
                (rule.Modifier != DS4Controls.None || rule.SecondModifier != DS4Controls.None),
            _ => false,
        });

    private static bool ValidModifier(DS4Controls control) =>
        control == DS4Controls.None || Array.IndexOf(DualShock3PressureSource.ModifierControls, control) >= 0;

    internal static DualShock3PressureRule[] Read(XmlNode node)
    {
        if (node == null) return [];
        var rules = new List<DualShock3PressureRule>();
        foreach (XmlNode child in node.ChildNodes)
        {
            if (child is not XmlElement element || child.Name != "Rule") continue;
            if (!Enum.TryParse(element.GetAttribute("Target"), out DS4Controls target) ||
                !Enum.TryParse(element.GetAttribute("Mode"), out DualShock3PressureMode mode) ||
                !Enum.TryParse(element.GetAttribute("Modifier"), out DS4Controls modifier) ||
                !Enum.TryParse(element.GetAttribute("SecondModifier"), out DS4Controls second) ||
                !Enum.TryParse(element.GetAttribute("Axis"), out DS4Controls axis) ||
                !int.TryParse(element.GetAttribute("Percent"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int percent))
                continue;
            var rule = new DualShock3PressureRule(target, mode, modifier, second, axis, percent);
            if (IsValid(rule)) rules.Add(rule);
            if (rules.Count == MaximumRules) break;
        }
        return rules.ToArray();
    }

    internal static XmlElement Write(XmlDocument document, DualShock3PressureRule[] rules)
    {
        var root = document.CreateElement(ElementName);
        foreach (var rule in rules)
        {
            var element = document.CreateElement("Rule");
            element.SetAttribute("Target", rule.Target.ToString());
            element.SetAttribute("Mode", rule.Mode.ToString());
            element.SetAttribute("Modifier", rule.Modifier.ToString());
            element.SetAttribute("SecondModifier", rule.SecondModifier.ToString());
            element.SetAttribute("Axis", rule.Axis.ToString());
            element.SetAttribute("Percent", rule.Percent.ToString(CultureInfo.InvariantCulture));
            root.AppendChild(element);
        }
        return root;
    }
}
